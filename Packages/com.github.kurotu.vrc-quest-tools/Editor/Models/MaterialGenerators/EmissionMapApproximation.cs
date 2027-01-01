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
    internal static class EmissionMapApproximation
    {
        /// <summary>
        /// Number of pixels which <see cref="Sample"/> returns.
        /// </summary>
        internal const int PixelCount = Size * Size;

        private const int Size = 64;

        /// <summary>
        /// Samples a texture in the mesh UV0 space (0-1).
        /// </summary>
        /// <param name="texture">Texture. It does not have to be readable. Null is treated as white.</param>
        /// <param name="scale">Tiling.</param>
        /// <param name="offset">Offset.</param>
        /// <returns>Linear colors of a fixed number of pixels.</returns>
        internal static Color[] Sample(Texture texture, Vector2 scale, Vector2 offset)
        {
            if (texture == null)
            {
                return Enumerable.Repeat(Color.white, PixelCount).ToArray();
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
            return result;
        }

        /// <summary>
        /// Gets whether the sampled pixels are almost grayscale.
        /// </summary>
        /// <param name="pixels">Linear colors.</param>
        /// <returns>True when the pixels are almost grayscale.</returns>
        internal static bool IsGrayscale(Color[] pixels)
        {
            return pixels.Average(p => p.maxColorComponent - Mathf.Min(p.r, p.g, p.b)) < 0.02f;
        }

        /// <summary>
        /// Finds the candidate which is the closest to the emission when it is multiplied by a color.
        /// </summary>
        /// <param name="emission">Linear colors of the emission.</param>
        /// <param name="candidates">Linear colors of the candidates. The former one takes priority among the same results.</param>
        /// <returns>Index of the candidate and the linear color to multiply.</returns>
        internal static (int Index, Color Color) Fit(Color[] emission, IReadOnlyList<Color[]> candidates)
        {
            var best = (Index: 0, Color: Color.black);
            var bestError = float.PositiveInfinity;
            for (var i = 0; i < candidates.Count; i++)
            {
                var color = Color.white;
                var error = 0.0f;
                for (var channel = 0; channel < 3; channel++)
                {
                    var (scale, channelError) = FitChannel(emission, candidates[i], channel);
                    color[channel] = scale;
                    error += channelError;
                }

                if (error < bestError - 1e-5f)
                {
                    best = (i, color);
                    bestError = error;
                }
            }
            return best;
        }

        /// <summary>
        /// Fits a channel with the least squares method. The difference is evaluated in the perceptual brightness, where the
        /// scale is still a simple multiplication because the curve is a power function.
        /// </summary>
        private static (float Scale, float Error) FitChannel(Color[] emission, Color[] candidate, int channel)
        {
            var product = 0.0f;
            var square = 0.0f;
            for (var i = 0; i < emission.Length; i++)
            {
                var c = ToPerceptual(candidate[i][channel]);
                product += c * ToPerceptual(emission[i][channel]);
                square += c * c;
            }

            var max = ToPerceptual(ToonStandardMaterialWrapper.MaxEmissionStrength);
            var scale = square > 0.0f ? Mathf.Min(product / square, max) : 0.0f;
            var error = 0.0f;
            for (var i = 0; i < emission.Length; i++)
            {
                var diff = ToPerceptual(emission[i][channel]) - (scale * ToPerceptual(candidate[i][channel]));
                error += diff * diff;
            }
            return (Mathf.Pow(scale, 2.2f), error / emission.Length);
        }

        private static float ToPerceptual(float linear)
        {
            return Mathf.Pow(Mathf.Clamp(linear, 0.0f, ToonStandardMaterialWrapper.MaxEmissionStrength), 1.0f / 2.2f);
        }
    }
}
