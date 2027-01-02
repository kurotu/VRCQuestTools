// <copyright file="MaskedEmissionApproximation.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Linq;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Approximates an emission map multiplied by a mask with only one of the two textures and a color, because Toon Standard
    /// has one emission map and no mask for it. The area of the mask takes priority over the pattern of the emission map.
    /// </summary>
    internal static class MaskedEmissionApproximation
    {
        /// <summary>
        /// Size of the compared images.
        /// </summary>
        private const int Size = 128;

        /// <summary>
        /// Max size to multiply the textures. Thin lines which both textures have must not be blurred before the multiplication.
        /// </summary>
        private const int MaxMultiplySize = 2048;

        /// <summary>
        /// Largest allowed ratio of the light where the mask hides the emission to all the light, for the emission map to be used.
        /// </summary>
        private const float MaxLeak = 0.01f;

        /// <summary>
        /// Sum of linear RGB below which the ratio of two pixels is not reliable because of the 8 bit precision.
        /// </summary>
        private const float MinBrightness = 0.01f;

        /// <summary>
        /// Chooses the texture which represents the emission.
        /// The emission map is used when it hardly glows where the mask hides it. Otherwise, the mask is used.
        /// </summary>
        /// <param name="map">Emission map.</param>
        /// <param name="mapST">Tiling and offset of the emission map on mesh UV0. Null when it is not on mesh UV0.</param>
        /// <param name="mask">Mask.</param>
        /// <param name="maskST">Tiling and offset of the mask on mesh UV0.</param>
        /// <param name="useMapAlpha">Whether the source multiplies the emission by the alpha of the emission map.</param>
        /// <returns>Whether to use the mask instead of the emission map, and the linear color to multiply the texture by.</returns>
        internal static (bool UseMask, Color Color) Approximate(Texture map, (Vector2 Scale, Vector2 Offset)? mapST, Texture mask, (Vector2 Scale, Vector2 Offset) maskST, bool useMapAlpha = true)
        {
            var (mapPixels, maskPixels, products) = GetPixels(map, mapST, mask, maskST);

            // The color of the emission map considers only the mask, because the alpha of the map is ignored without a mask too.
            // The color of the mask considers all of the emission.
            var maskedMap = products.Select((product, i) => product * maskPixels[i].a).ToArray();
            var emission = useMapAlpha ? maskedMap.Select((pixel, i) => pixel * mapPixels[i].a).ToArray() : maskedMap;
            var mapColor = Fit(mapPixels, maskedMap);
            var maskColor = Fit(maskPixels, emission);

            // How much of the emission map is visible through the mask. Lines which are thinner than a pixel look dark in the mask,
            // so consider also how much of the map remains. A mask which only varies a little does not hide anything.
            var visibility = maskPixels.Select((pixel, i) =>
            {
                var brightness = GetBrightness(mapPixels[i]);
                var remaining = brightness > MinBrightness ? GetBrightness(maskedMap[i]) / brightness : 0.0f;
                return Mathf.Max(pixel.maxColorComponent * pixel.a, remaining);
            }).ToArray();
            var hidden = GetMaxAround(visibility, GetEdgeWidth(mask, maskST.Scale))
                .Select(level => level < mapColor.maxColorComponent * 0.5f)
                .ToArray();
            var mapLeak = GetLeak(mapPixels, mapColor, maskedMap, hidden);

            // Toon Standard ignores the alpha of the mask, so a mask whose shape is in the alpha glows outside of it too.
            var useMask = mapLeak > MaxLeak && GetLeak(maskPixels, maskColor, emission, hidden) <= mapLeak;
            return (useMask, useMask ? maskColor : mapColor);
        }

        /// <summary>
        /// Gets the linear pixels of the textures and their product on mesh UV0 (0-1). The alpha is not multiplied to RGB.
        /// </summary>
        private static (Color[] Map, Color[] Mask, Color[] Product) GetPixels(Texture map, (Vector2 Scale, Vector2 Offset)? mapST, Texture mask, (Vector2 Scale, Vector2 Offset) maskST)
        {
            var multiplySize = Mathf.Clamp(Mathf.Max(map.width, map.height, mask.width, mask.height), Size, MaxMultiplySize);
            var mapRT = RenderTexture.GetTemporary(multiplySize, multiplySize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var maskRT = RenderTexture.GetTemporary(multiplySize, multiplySize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var productRT = RenderTexture.GetTemporary(multiplySize, multiplySize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var activeRT = RenderTexture.active;
            try
            {
                Graphics.Blit(mask, maskRT, maskST.Scale, maskST.Offset);
                var maskPixels = ReadPixels(maskRT);
                if (!mapST.HasValue)
                {
                    // The positions of the two textures cannot be compared, so only the average color of the map is known.
                    var average = TextureUtility.GetAverageColor(map, pixel => pixel);
                    return (Enumerable.Repeat(average, maskPixels.Length).ToArray(), maskPixels, maskPixels.Select(pixel => pixel * average).ToArray());
                }

                Graphics.Blit(map, mapRT, mapST.Value.Scale, mapST.Value.Offset);
                using (var multiply = DisposableObject.New(new Material(Shader.Find("Hidden/VRCQuestTools/Multiply"))))
                {
                    multiply.Object.SetTexture("_Texture0", mapRT);
                    multiply.Object.SetTexture("_Texture1", maskRT);
                    Graphics.Blit(mapRT, productRT, multiply.Object);
                }
                return (ReadPixels(mapRT), maskPixels, ReadPixels(productRT));
            }
            finally
            {
                RenderTexture.active = activeRT;
                RenderTexture.ReleaseTemporary(mapRT);
                RenderTexture.ReleaseTemporary(maskRT);
                RenderTexture.ReleaseTemporary(productRT);
            }
        }

        private static Color[] ReadPixels(RenderTexture texture)
        {
            return TextureUtility.GetDownscaledPixels(texture, Size).Pixels.Select(pixel => pixel.linear).ToArray();
        }

        /// <summary>
        /// Gets the color which makes the pixels closest to the target with the least squares method.
        /// </summary>
        private static Color Fit(Color[] pixels, Color[] target)
        {
            var color = Color.white;
            for (var channel = 0; channel < 3; channel++)
            {
                var product = 0.0f;
                var square = 0.0f;
                for (var i = 0; i < pixels.Length; i++)
                {
                    product += pixels[i][channel] * target[i][channel];
                    square += pixels[i][channel] * pixels[i][channel];
                }
                color[channel] = square > 0.0f ? product / square : 0.0f;
            }
            return color;
        }

        /// <summary>
        /// Gets how much light the colored texture adds to the hidden part, relative to all the light of the emission.
        /// </summary>
        private static float GetLeak(Color[] pixels, Color color, Color[] emission, bool[] hidden)
        {
            var total = 0.0f;
            var leak = 0.0f;
            for (var i = 0; i < pixels.Length; i++)
            {
                var brightness = GetBrightness(emission[i]);
                total += brightness;
                if (hidden[i])
                {
                    leak += Mathf.Max(GetBrightness(pixels[i] * color) - brightness, 0.0f);
                }
            }
            return total > 0.0f ? leak / total : 0.0f;
        }

        /// <summary>
        /// Gets the max value around each pixel, so that blurred edges are not regarded as hidden when both
        /// textures have the same shape.
        /// </summary>
        private static float[] GetMaxAround(float[] values, int radius)
        {
            var result = new float[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                var centerX = i % Size;
                var centerY = i / Size;
                for (var y = Mathf.Max(centerY - radius, 0); y <= Mathf.Min(centerY + radius, Size - 1); y++)
                {
                    for (var x = Mathf.Max(centerX - radius, 0); x <= Mathf.Min(centerX + radius, Size - 1); x++)
                    {
                        result[i] = Mathf.Max(result[i], values[(y * Size) + x]);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Gets how many pixels of the compared images the blurred edge of an enlarged texture covers on one side. It is half a
        /// pixel of the texture. A wider range would overlook small parts which the mask hides.
        /// </summary>
        private static int GetEdgeWidth(Texture texture, Vector2 scale)
        {
            const int max = 8;
            var resolution = Mathf.Min(texture.width * Mathf.Abs(scale.x), texture.height * Mathf.Abs(scale.y));
            return resolution > 0.0f && resolution < Size ? Mathf.Min(Mathf.CeilToInt(Size / resolution / 2.0f), max) : 0;
        }

        private static float GetBrightness(Color color)
        {
            return color.r + color.g + color.b;
        }
    }
}
