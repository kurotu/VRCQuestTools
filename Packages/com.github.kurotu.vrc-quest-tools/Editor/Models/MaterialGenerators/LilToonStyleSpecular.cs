// <copyright file="LilToonStyleSpecular.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Specular of lilToon, or of Poiyomi's lilToon-style reflections, and its conversion to the parameters of Toon Standard.
    /// </summary>
    /// <remarks>
    /// <para>lilToon has two kinds of highlights. The toon highlight (default) is a disc whose size depends on smoothness and
    /// border only. It ignores reflectance. The realistic highlight uses reflectance as f0.</para>
    /// <para>Toon Standard with sharpness 1 draws a disc where D * V * F exceeds 0.5. So a larger f0 makes the disc larger, not
    /// brighter, and there is no disc at all when f0 is too small for the gloss.</para>
    /// </remarks>
    internal struct LilToonStyleSpecular
    {
        // Visibility term (V) of Toon Standard around the highlight. It is almost constant for smooth surfaces.
        private const float Visibility = 0.3f;

        // Reflectance also adds environment reflection, which lilToon does not have by default. These limit the reflectance to what
        // the size of the highlight is worth. The values are fitted to renders of lilToon with smoothness from 0.5 to 0.95.
        private const float MinReflectanceLimit = 0.25f;
        private const float ReflectanceLimitPerDegree = 0.03f;

        /// <summary>
        /// Gets or sets the smoothness multiplier.
        /// </summary>
        internal float Smoothness { get; set; }

        /// <summary>
        /// Gets or sets the reflectance (f0) as a linear value.
        /// </summary>
        internal float LinearReflectance { get; set; }

        /// <summary>
        /// Gets or sets the brightness (0-1) of the reflection color which is not baked into the gloss map.
        /// </summary>
        internal float ColorWeight { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the highlight of lights is enabled.
        /// </summary>
        internal bool ApplySpecular { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the environment reflection is enabled.
        /// </summary>
        internal bool ApplyReflection { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the highlight is toon.
        /// </summary>
        internal bool SpecularToon { get; set; }

        /// <summary>
        /// Gets or sets the border of the toon highlight.
        /// </summary>
        internal float SpecularBorder { get; set; }

        /// <summary>
        /// Gets or sets the blur of the toon highlight.
        /// </summary>
        internal float SpecularBlur { get; set; }

        /// <summary>
        /// Gets a value indicating whether the toon highlight is visible.
        /// </summary>
        internal bool UseToonHighlight => ApplySpecular && SpecularToon;

        /// <summary>
        /// Gets the reflectance of Toon Standard.
        /// </summary>
        /// <returns>Reflectance.</returns>
        internal float GetReflectance()
        {
            // The toon highlight ignores the reflectance of lilToon.
            var usePhysical = ApplyReflection || (ApplySpecular && !SpecularToon);
            var physical = usePhysical ? GetReflectanceFromF0(LinearReflectance * ColorWeight) : 0.0f;
            return Mathf.Max(physical, GetToonReflectance());
        }

        /// <summary>
        /// Gets the gloss strength of Toon Standard.
        /// </summary>
        /// <returns>Gloss strength.</returns>
        internal float GetGlossStrength()
        {
            var reflectance = GetToonReflectance();
            if (reflectance <= 0.0f)
            {
                return Smoothness;
            }

            // The disc becomes the largest when the squared roughness is tan^2 of its angular radius.
            var sin2 = GetF0(reflectance) * Visibility / (2.0f * Mathf.PI);
            var roughness = Mathf.Sqrt(sin2 / (1.0f - sin2));
            var gloss = 1.0f - Mathf.Sqrt(roughness);

            // Do not blur the environment reflection.
            return ApplyReflection ? Mathf.Max(gloss, Smoothness) : gloss;
        }

        /// <summary>
        /// Gets the specular sharpness of Toon Standard.
        /// </summary>
        /// <returns>Sharpness.</returns>
        internal float GetSharpness()
        {
            // Border and blur affect the toon highlight only.
            return UseToonHighlight ? Mathf.Clamp01(1.0f - SpecularBlur) : 0.0f;
        }

        // Toon Standard: fresnel = 0.16 * reflectance^2 * saturate(reflectance * 4) for non-metals.
        private static float GetF0(float reflectance)
        {
            return 0.16f * reflectance * reflectance * Mathf.Min(1.0f, reflectance * 4.0f);
        }

        private static float GetReflectanceFromF0(float f0)
        {
            f0 = Mathf.Max(0.0f, f0);
            var reflectance = Mathf.Pow(f0 / 0.64f, 1.0f / 3.0f);
            return Mathf.Clamp01(reflectance < 0.25f ? reflectance : Mathf.Sqrt(f0 / 0.16f));
        }

        // The reflectance whose highlight has the same size as the toon highlight, within what Toon Standard can draw.
        private float GetToonReflectance()
        {
            if (!UseToonHighlight)
            {
                return 0.0f;
            }

            // lilToon draws the highlight where pow(NdotH, 1 / roughness) exceeds the border.
            var perceptualRoughness = 1.0f - Mathf.Clamp01(Smoothness);
            var angle = Mathf.Acos(Mathf.Pow(Mathf.Clamp01(SpecularBorder), perceptualRoughness * perceptualRoughness));

            // Toon Standard cannot dim the disc, so a dark reflection color reduces its area instead.
            angle = Mathf.Min(angle, Mathf.PI / 4.0f) * Mathf.Sqrt(Mathf.Clamp01(ColorWeight));

            var sin = Mathf.Sin(angle);
            var cos = Mathf.Cos(angle);
            var sameSize = GetReflectanceFromF0(2.0f * Mathf.PI * sin * sin * cos * cos / Visibility);
            var limit = MinReflectanceLimit + (ReflectanceLimitPerDegree * angle * Mathf.Rad2Deg);
            return Mathf.Min(sameSize, limit, 1.0f);
        }
    }
}
