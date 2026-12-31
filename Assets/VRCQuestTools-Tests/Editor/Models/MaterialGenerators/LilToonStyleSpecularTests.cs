// <copyright file="LilToonStyleSpecularTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for <see cref="LilToonStyleSpecular"/>.
    /// </summary>
    public class LilToonStyleSpecularTests
    {
        /// <summary>
        /// The default highlight of lilToon stays visible, and is not larger than that of lilToon.
        /// </summary>
        /// <param name="smoothness">Smoothness.</param>
        [Test]
        public void ToonHighlight_IsVisibleAndNotLargerThanLilToon([Values(0.0f, 0.3f, 0.5f, 0.7f, 0.8f, 0.9f, 0.95f, 0.98f)] float smoothness)
        {
            var specular = CreateDefault(smoothness);
            var lilToonDegrees = Mathf.Acos(Mathf.Pow(0.5f, Mathf.Pow(1.0f - smoothness, 2.0f))) * Mathf.Rad2Deg;

            Assert.AreEqual(1.0f, specular.GetSharpness(), "The edge should be sharp.");
            Assert.Greater(GetDirectSpecular(specular, 0.0f), 0.5f, "The highlight should be visible.");
            Assert.Less(GetDirectSpecular(specular, lilToonDegrees + 0.5f), 0.5f, "The highlight should not be larger than lilToon's.");
        }

        /// <summary>
        /// The toon highlight of lilToon does not depend on reflectance.
        /// </summary>
        [Test]
        public void ToonHighlight_IgnoresReflectance()
        {
            var low = CreateDefault(0.8f);
            var high = CreateDefault(0.8f);
            high.LinearReflectance = 1.0f;

            Assert.AreEqual(low.GetReflectance(), high.GetReflectance());
            Assert.AreEqual(low.GetGlossStrength(), high.GetGlossStrength());
        }

        /// <summary>
        /// lilToon draws no toon highlight when smoothness is 1, the default, or the reflection color is black.
        /// </summary>
        /// <param name="smoothness">Smoothness.</param>
        /// <param name="colorWeight">Brightness of the reflection color.</param>
        [TestCase(1.0f, 1.0f)]
        [TestCase(0.8f, 0.0f)]
        public void ToonHighlight_IsAbsentLikeLilToon(float smoothness, float colorWeight)
        {
            var specular = CreateDefault(smoothness);
            specular.ColorWeight = colorWeight;

            Assert.AreEqual(0.0f, specular.GetReflectance(), 0.001f);
            Assert.AreEqual(smoothness, specular.GetGlossStrength(), 0.001f);
        }

        /// <summary>
        /// A darker reflection color makes the highlight smaller instead of erasing it.
        /// </summary>
        [Test]
        public void ToonHighlight_DarkColorMakesItSmaller()
        {
            var white = CreateDefault(0.8f);
            var gray = CreateDefault(0.8f);
            gray.ColorWeight = 0.3f;

            Assert.Less(gray.GetReflectance(), white.GetReflectance());
            Assert.Greater(GetDirectSpecular(gray, 0.0f), 0.5f);
        }

        /// <summary>
        /// The realistic highlight has the same f0 as lilToon, up to 0.16 which is the maximum of Toon Standard.
        /// </summary>
        /// <param name="f0">Reflectance of lilToon as a linear value.</param>
        [Test]
        public void RealisticHighlight_KeepsF0([Values(0.0f, 0.0031f, 0.02f, 0.1f, 0.16f, 0.5f)] float f0)
        {
            var specular = CreateDefault(0.8f);
            specular.SpecularToon = false;
            specular.LinearReflectance = f0;

            Assert.AreEqual(Mathf.Min(f0, 0.16f), GetFresnel(specular.GetReflectance()), 0.0005f);
            Assert.AreEqual(0.8f, specular.GetGlossStrength());
            Assert.AreEqual(0.0f, specular.GetSharpness(), "The edge should be soft.");
        }

        /// <summary>
        /// The environment reflection is not blurred for the sake of the toon highlight.
        /// </summary>
        [Test]
        public void EnvironmentReflection_KeepsF0AndSmoothness()
        {
            var specular = CreateDefault(0.95f);
            specular.ApplyReflection = true;
            specular.LinearReflectance = 0.1f;

            Assert.AreEqual(0.1f, GetFresnel(specular.GetReflectance()), 0.0005f);
            Assert.AreEqual(0.95f, specular.GetGlossStrength());
        }

        /// <summary>
        /// Nothing is reflected when both the highlight and the environment reflection are disabled.
        /// </summary>
        [Test]
        public void Disabled_HasNoReflectance()
        {
            var specular = CreateDefault(0.8f);
            specular.ApplySpecular = false;

            Assert.AreEqual(0.0f, specular.GetReflectance());
        }

        // Default values of lilToon except for smoothness.
        private static LilToonStyleSpecular CreateDefault(float smoothness)
        {
            return new LilToonStyleSpecular
            {
                Smoothness = smoothness,
                LinearReflectance = Mathf.GammaToLinearSpace(0.04f),
                ColorWeight = 1.0f,
                ApplySpecular = true,
                ApplyReflection = false,
                SpecularToon = true,
                SpecularBorder = 0.5f,
                SpecularBlur = 0.0f,
            };
        }

        private static float GetFresnel(float reflectance)
        {
            return 0.16f * reflectance * reflectance * Mathf.Clamp01(reflectance * 4.0f);
        }

        // GetDirectSpecular() of Toon Standard before sharpening, for a light 50 degrees away from the view. The sharpened
        // highlight is drawn where this exceeds 0.5.
        private static float GetDirectSpecular(LilToonStyleSpecular specular, float degreesFromCenter)
        {
            var perceptualRoughness = 1.0f - specular.GetGlossStrength();
            var roughness = Mathf.Max(perceptualRoughness * perceptualRoughness, 0.0045f);
            var a2 = roughness * roughness;
            var nh = Mathf.Cos(degreesFromCenter * Mathf.Deg2Rad);
            var d = (((nh * a2) - nh) * nh) + 1.0f;
            var distribution = a2 / (Mathf.PI * d * d);
            var n = Mathf.Cos(25.0f * Mathf.Deg2Rad);
            var visibility = 0.5f / Mathf.Lerp(2.0f * n * n, 2.0f * n, roughness);
            return distribution * visibility * GetFresnel(specular.GetReflectance());
        }
    }
}
