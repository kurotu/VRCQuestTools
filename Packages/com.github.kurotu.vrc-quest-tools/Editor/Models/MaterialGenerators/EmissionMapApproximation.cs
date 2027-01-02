// <copyright file="EmissionMapApproximation.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Approximates an emission which consists of multiple textures by one of the textures and a color, because Toon Standard
    /// has only one emission map and textures may not be generated.
    /// </summary>
    internal class EmissionMapApproximation
    {
        /// <summary>
        /// Number of pixels which <see cref="Sample"/> returns.
        /// </summary>
        internal const int PixelCount = Size * Size;

        /// <summary>
        /// Pixels darker than this ratio of the brightest pixel are regarded as not glowing.
        /// </summary>
        internal const float GlowThreshold = 0.01f;

        private const int Size = 64;

        // Ratio of the light which may come from the pixels which do not glow in the source.
        private const float MaxSpill = 0.05f;

        // Difference which is hardly visible, in the perceptual brightness relative to the brightest pixel.
        private const float MaxExactError = 0.05f;

        // Ratio of the colorful part to the brightness below which a texture is regarded as grayscale.
        private const float MaxChroma = 0.05f;

        private readonly Dictionary<(Texture Texture, Vector2 Scale, Vector2 Offset), Color[]> samples = new Dictionary<(Texture Texture, Vector2 Scale, Vector2 Offset), Color[]>();

        /// <summary>
        /// Gets whether the sampled pixels are almost grayscale. The brightness is taken into account because the colorful part
        /// may be small.
        /// </summary>
        /// <param name="pixels">Linear colors.</param>
        /// <returns>True when the pixels are almost grayscale.</returns>
        internal static bool IsGrayscale(Color[] pixels)
        {
            return pixels.Sum(p => p.maxColorComponent - Mathf.Min(p.r, p.g, p.b)) <= pixels.Sum(p => p.maxColorComponent) * MaxChroma;
        }

        /// <summary>
        /// Finds the candidate which is the closest to the emission when it is multiplied by a color. Candidates which glow
        /// where the source does not are excluded.
        /// </summary>
        /// <param name="emission">Linear colors of the emission.</param>
        /// <param name="candidates">Linear colors of the candidates. The former one takes priority among the same results.</param>
        /// <returns>Index of the candidate and the linear color to multiply. Null when no candidate represents the emission.</returns>
        internal static (int Index, Color Color)? Fit(Color[] emission, IReadOnlyList<Color[]> candidates)
        {
            // Toon Standard cannot represent brighter emission. Darken only such pixels, keeping the hue.
            var target = emission.Select(c => Utils.ColorUtility.LimitIntensity(c, ToonStandardMaterialWrapper.MaxEmissionStrength)).ToArray();
            var threshold = target.Max(c => c.maxColorComponent) * GlowThreshold;
            var tolerance = target.Sum(c => GetSquare(c)) * 1e-4f;

            (int Index, Color Color)? best = null;
            var bestError = float.PositiveInfinity;
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var color = new Color(FitChannel(target, candidate, 0), FitChannel(target, candidate, 1), FitChannel(target, candidate, 2));
                color = Utils.ColorUtility.LimitIntensity(color, ToonStandardMaterialWrapper.MaxEmissionStrength);

                // Compare them in linear space, so that small bright parts are not buried in a dim glow of a large area.
                var error = 0.0f;
                var light = 0.0f;
                var spill = 0.0f;
                for (var j = 0; j < target.Length; j++)
                {
                    var result = candidate[j] * color;
                    error += GetSquare(result - target[j]);
                    light += result.maxColorComponent;
                    spill += target[j].maxColorComponent < threshold ? result.maxColorComponent : 0.0f;
                }

                if (light > 0.0f && spill <= light * MaxSpill && error < bestError - tolerance)
                {
                    best = (i, color);
                    bestError = error;
                }
            }
            return best;
        }

        /// <summary>
        /// Finds the candidate which is almost the same as the emission everywhere when it is multiplied by a color.
        /// </summary>
        /// <param name="emission">Linear colors of the emission.</param>
        /// <param name="candidates">Linear colors of the candidates. The former one takes priority.</param>
        /// <returns>Index of the candidate and the linear color to multiply, which may be brighter than Toon Standard can
        /// represent. Null when no candidate is the same as the emission.</returns>
        internal static (int Index, Color Color)? FitExactly(Color[] emission, IReadOnlyList<Color[]> candidates)
        {
            var maxError = ToPerceptual(emission.Max(c => c.maxColorComponent)) * MaxExactError;
            if (maxError <= 0.0f)
            {
                return null;
            }

            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var color = new Color(FitChannel(emission, candidate, 0), FitChannel(emission, candidate, 1), FitChannel(emission, candidate, 2));
                if (emission.Select((target, j) => GetPerceptualError(candidate[j] * color, target)).All(error => error <= maxError))
                {
                    return (i, color);
                }
            }
            return null;
        }

        /// <summary>
        /// Samples a texture in the mesh UV0 space (0-1).
        /// </summary>
        /// <param name="texture">Texture. It does not have to be readable. Null is treated as white.</param>
        /// <param name="scale">Tiling.</param>
        /// <param name="offset">Offset.</param>
        /// <returns>Linear colors of <see cref="PixelCount"/> pixels. They are cached, so do not change them.</returns>
        internal Color[] Sample(Texture texture, Vector2 scale, Vector2 offset)
        {
            if (texture == null)
            {
                return Enumerable.Repeat(Color.white, PixelCount).ToArray();
            }

            if (samples.TryGetValue((texture, scale, offset), out var cache))
            {
                return cache;
            }

            var (pixels, width, height) = TextureUtility.GetDownscaledPixels(texture);
            var result = new Color[PixelCount];
            for (var i = 0; i < result.Length; i++)
            {
                var u = ((((i % Size) + 0.5f) / Size) * scale.x) + offset.x;
                var v = ((((i / Size) + 0.5f) / Size) * scale.y) + offset.y;
                var x = Mathf.Min((int)(Mathf.Repeat(u, 1.0f) * width), width - 1);
                var y = Mathf.Min((int)(Mathf.Repeat(v, 1.0f) * height), height - 1);
                result[i] = pixels[(y * width) + x].linear;
            }
            samples[(texture, scale, offset)] = result;
            return result;
        }

        /// <summary>
        /// Gets the scale of a channel with the least squares method. It is calculated in the perceptual brightness, where the
        /// scale is still a simple multiplication because the curve is a power function.
        /// </summary>
        private static float FitChannel(Color[] target, Color[] candidate, int channel)
        {
            var product = 0.0f;
            var square = 0.0f;
            for (var i = 0; i < target.Length; i++)
            {
                var c = ToPerceptual(candidate[i][channel]);
                product += c * ToPerceptual(target[i][channel]);
                square += c * c;
            }
            return square > 0.0f ? Mathf.Pow(product / square, 2.2f) : 0.0f;
        }

        private static float ToPerceptual(float linear)
        {
            return Mathf.Pow(Mathf.Max(linear, 0.0f), 1.0f / 2.2f);
        }

        private static float GetPerceptualError(Color a, Color b)
        {
            var r = Mathf.Abs(ToPerceptual(a.r) - ToPerceptual(b.r));
            var g = Mathf.Abs(ToPerceptual(a.g) - ToPerceptual(b.g));
            return Mathf.Max(r, Mathf.Max(g, Mathf.Abs(ToPerceptual(a.b) - ToPerceptual(b.b))));
        }

        private static float GetSquare(Color color)
        {
            return (color.r * color.r) + (color.g * color.g) + (color.b * color.b);
        }
    }
}
