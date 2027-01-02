// <copyright file="MaskedEmissionApproximation.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Approximates an emission map multiplied by a mask with only one of the two textures and a color, because Toon Standard
    /// has one emission map and no mask for it. The area of the mask takes priority over the pattern of the emission map, unless
    /// the mask alone cannot limit the area either.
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
        /// Largest allowed ratio of the light beside the edge of the mask to all the light, which an emission map in a low
        /// resolution adds because it cannot follow the edge exactly.
        /// </summary>
        private const float MaxEdgeLeak = 0.1f;

        /// <summary>
        /// Largest allowed ratio of the light in a wrong color to all the light, for the emission map to be used with a colored mask.
        /// </summary>
        private const float MaxColorLeak = 0.1f;

        /// <summary>
        /// Sum of linear RGB below which the ratio of two pixels is not reliable because of the 8 bit precision.
        /// </summary>
        private const float MinBrightness = 0.01f;

        /// <summary>
        /// Chooses the texture which represents the emission.
        /// The emission map is used when it hardly glows where the mask hides it. Otherwise, the mask is used.
        /// </summary>
        /// <param name="map">Emission map.</param>
        /// <param name="mapST">Tiling and offset of the emission map on mesh UV0. Null when its position is unknown, because it is on another UV or rotated.</param>
        /// <param name="mask">Mask.</param>
        /// <param name="maskST">Tiling and offset of the mask on mesh UV0. Null when its position is unknown, because it is rotated.</param>
        /// <param name="useMapAlpha">Whether the source multiplies the emission by the alpha of the emission map.</param>
        /// <returns>Whether to use the mask instead of the emission map, and the linear color to multiply the texture by.</returns>
        internal static (bool UseMask, Color Color) Approximate(Texture map, (Vector2 Scale, Vector2 Offset)? mapST, Texture mask, (Vector2 Scale, Vector2 Offset)? maskST, bool useMapAlpha = true)
        {
            // The color of the emission map considers only the mask, because the alpha of the map is ignored without a mask too.
            // The color of the mask considers all of the emission.
            var (mapPixels, maskPixels, opaqueMaskPixels, maskedMap, emission) = GetPixels(map, mapST, mask, maskST);
            if (!useMapAlpha)
            {
                emission = maskedMap;
            }

            var mapColor = Fit(mapPixels, maskedMap);
            var maskColor = Fit(maskPixels, emission);

            // How much of the emission map is visible through the mask. Lines which are thinner than a pixel look dark in the mask,
            // so consider also how much of the map remains. A mask which only varies a little does not hide anything.
            var threshold = mapColor.maxColorComponent * 0.5f;
            var visibility = opaqueMaskPixels.Select((pixel, i) =>
            {
                var brightness = GetBrightness(mapPixels[i]);
                var remaining = brightness > MinBrightness ? GetBrightness(maskedMap[i]) / brightness : 0.0f;
                return Mathf.Max(pixel.maxColorComponent, remaining);
            }).ToArray();
            var maskEdge = maskST.HasValue ? GetWidth(mask, maskST.Value.Scale, 0.5f) : Vector2Int.zero;
            var hidden = GetMaxAround(visibility, maskEdge).Select(level => level < threshold).ToArray();

            // An emission map in a low resolution cannot follow the edge of the mask exactly, even if both have the same shape.
            // Its light beside the edge is allowed to some extent, where the map itself gets dark too.
            var mapEdge = mapST.HasValue ? GetWidth(map, mapST.Value.Scale, 1.0f) : Vector2Int.zero;
            var isNearVisible = GetMaxAround(visibility, maskEdge + mapEdge).Select(level => level >= threshold).ToArray();
            var mapBrightness = mapPixels.Select(GetBrightness).ToArray();
            var maxAround = GetMaxAround(mapBrightness, mapEdge);
            var minAround = GetMaxAround(mapBrightness.Select(brightness => -brightness).ToArray(), mapEdge).Select(value => -value).ToArray();
            var isEdge = hidden.Select((value, i) => value && isNearVisible[i] && minAround[i] < maxAround[i] * 0.1f).ToArray();

            var mapLeak = GetLeak(mapPixels, mapColor, maskedMap, hidden);
            var edgeLeak = GetLeak(mapPixels, mapColor, maskedMap, isEdge);
            var mapError = GetError(mapPixels, mapColor, maskedMap);
            var maskError = GetError(maskPixels, maskColor, emission);

            bool useMask;
            if (mapLeak - edgeLeak > MaxLeak || edgeLeak > MaxEdgeLeak)
            {
                // Toon Standard ignores the alpha of the mask, so a mask whose shape is in the alpha glows outside of it too.
                // Such a mask has to be clearly better to lose the pattern of the emission map.
                var maskLeak = GetLeak(maskPixels, maskColor, emission, hidden);
                useMask = maskLeak < mapLeak * 0.5f || (maskLeak <= mapLeak && maskError < mapError);
            }
            else
            {
                // The mask does not limit the area, but its colors can still hide the color of the emission map. The errors are not
                // enough to judge it, because they overlook patterns which are finer than the compared images.
                useMask = GetColorLeak(mapPixels, mapColor, maskedMap, opaqueMaskPixels) > MaxColorLeak && maskError < mapError * 0.5f;
            }
            return (useMask, useMask ? maskColor : mapColor);
        }

        /// <summary>
        /// Gets the linear pixels on mesh UV0 (0-1): the textures without their alpha applied, the mask multiplied by its alpha,
        /// the emission map multiplied by that, and the emission which considers the alpha of the emission map too.
        /// A texture whose position is unknown has the average color of the whole texture in all pixels.
        /// </summary>
        private static (Color[] Map, Color[] Mask, Color[] OpaqueMask, Color[] MaskedMap, Color[] Emission) GetPixels(Texture map, (Vector2 Scale, Vector2 Offset)? mapST, Texture mask, (Vector2 Scale, Vector2 Offset)? maskST)
        {
            var size = Mathf.Clamp(Mathf.Max(map.width, map.height, mask.width, mask.height), Size, MaxMultiplySize);
            var textures = new List<RenderTexture>();
            var activeRT = RenderTexture.active;
            var multiply = new Material(Shader.Find("Hidden/VRCQuestTools/Multiply"));

            RenderTexture Blit(Texture source, Vector2 scale, Vector2 offset)
            {
                var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                textures.Add(rt);
                Graphics.Blit(source, rt, scale, offset);
                return rt;
            }

            RenderTexture Multiply(Texture texture0, Texture texture1, bool applyAlpha)
            {
                var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                textures.Add(rt);
                multiply.SetTexture("_Texture0", texture0);
                multiply.SetTexture("_Texture1", texture1);
                multiply.SetColor("_BackgroundColor", applyAlpha ? Color.black : Color.clear);
                Graphics.Blit(texture0, rt, multiply);
                return rt;
            }

            try
            {
                // Apply the alpha before the downscale, because the average of a product is not the product of averages.
                var mapRT = Blit(map, mapST?.Scale ?? Vector2.one, mapST?.Offset ?? Vector2.zero);
                var maskRT = Blit(mask, maskST?.Scale ?? Vector2.one, maskST?.Offset ?? Vector2.zero);
                var opaqueMapRT = Multiply(mapRT, Texture2D.whiteTexture, true);
                var opaqueMaskRT = Multiply(maskRT, Texture2D.whiteTexture, true);
                var mapPixels = ReadPixels(mapRT, !mapST.HasValue);
                var maskPixels = ReadPixels(maskRT, !maskST.HasValue);
                var opaqueMaskPixels = ReadPixels(opaqueMaskRT, !maskST.HasValue);
                if (mapST.HasValue && maskST.HasValue)
                {
                    var maskedMapRT = Multiply(mapRT, opaqueMaskRT, false);
                    var emissionRT = Multiply(opaqueMapRT, opaqueMaskRT, false);
                    return (mapPixels, maskPixels, opaqueMaskPixels, ReadPixels(maskedMapRT, false), ReadPixels(emissionRT, false));
                }

                // The positions of the two textures cannot be compared, so only the average color is known.
                var opaqueMapPixels = ReadPixels(opaqueMapRT, !mapST.HasValue);
                return (
                    mapPixels,
                    maskPixels,
                    opaqueMaskPixels,
                    mapPixels.Zip(opaqueMaskPixels, (x, y) => x * y).ToArray(),
                    opaqueMapPixels.Zip(opaqueMaskPixels, (x, y) => x * y).ToArray());
            }
            finally
            {
                RenderTexture.active = activeRT;
                textures.ForEach(RenderTexture.ReleaseTemporary);
                Object.DestroyImmediate(multiply);
            }
        }

        private static Color[] ReadPixels(RenderTexture texture, bool average)
        {
            var pixels = TextureUtility.GetDownscaledPixels(texture, Size).Pixels.Select(pixel => pixel.linear).ToArray();
            return average ? Enumerable.Repeat(pixels.Aggregate(Color.clear, (x, y) => x + y) / pixels.Length, pixels.Length).ToArray() : pixels;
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
        /// Gets how much light the colored texture adds to the specified pixels, relative to all the light of the emission.
        /// </summary>
        private static float GetLeak(Color[] pixels, Color color, Color[] emission, bool[] targets)
        {
            var total = emission.Sum(GetBrightness);
            var leak = pixels.Select((pixel, i) => targets[i] ? Mathf.Max(GetBrightness(pixel * color) - GetBrightness(emission[i]), 0.0f) : 0.0f).Sum();
            return total > 0.0f ? leak / total : 0.0f;
        }

        /// <summary>
        /// Gets how much light the colored emission map adds to the channels which a colored mask hides in its visible pixels,
        /// relative to all the light of the emission. It is always zero with a gray mask.
        /// </summary>
        private static float GetColorLeak(Color[] pixels, Color color, Color[] emission, Color[] mask)
        {
            var total = emission.Sum(GetBrightness);
            var leak = 0.0f;
            for (var i = 0; i < pixels.Length; i++)
            {
                for (var channel = 0; channel < 3; channel++)
                {
                    if (mask[i].maxColorComponent >= color.maxColorComponent * 0.5f && mask[i][channel] < color[channel] * 0.5f)
                    {
                        leak += Mathf.Max((pixels[i][channel] * color[channel]) - emission[i][channel], 0.0f);
                    }
                }
            }
            return total > 0.0f ? leak / total : 0.0f;
        }

        /// <summary>
        /// Gets the difference between the colored texture and the emission, relative to all the light of the emission.
        /// </summary>
        private static float GetError(Color[] pixels, Color color, Color[] emission)
        {
            var total = emission.Sum(GetBrightness);
            var error = pixels.Select((pixel, i) =>
            {
                var difference = (pixel * color) - emission[i];
                return Mathf.Abs(difference.r) + Mathf.Abs(difference.g) + Mathf.Abs(difference.b);
            }).Sum();
            return total > 0.0f ? error / total : 0.0f;
        }

        /// <summary>
        /// Gets the max value in the rectangle around each pixel.
        /// </summary>
        private static float[] GetMaxAround(float[] values, Vector2Int radius)
        {
            float GetMax(float[] source, int index, int position, int step, int distance)
            {
                var max = source[index];
                for (var offset = -Mathf.Min(distance, position); offset <= Mathf.Min(distance, Size - 1 - position); offset++)
                {
                    max = Mathf.Max(max, source[index + (offset * step)]);
                }
                return max;
            }

            var rows = values.Select((_, i) => GetMax(values, i, i % Size, 1, radius.x)).ToArray();
            return rows.Select((_, i) => GetMax(rows, i, i / Size, Size, radius.y)).ToArray();
        }

        /// <summary>
        /// Gets how many pixels of the compared images the specified number of pixels of an enlarged texture covers. It is zero when
        /// the texture is not enlarged. The blurred edge covers half a pixel of the texture on one side. A wider range would
        /// overlook small parts which the mask hides.
        /// </summary>
        private static Vector2Int GetWidth(Texture texture, Vector2 scale, float pixels)
        {
            int GetAxisWidth(float resolution)
            {
                const int max = 8;
                return resolution > 0.0f && resolution < Size ? Mathf.Min(Mathf.CeilToInt(Size / resolution * pixels), max) : 0;
            }

            return new Vector2Int(GetAxisWidth(texture.width * Mathf.Abs(scale.x)), GetAxisWidth(texture.height * Mathf.Abs(scale.y)));
        }

        private static float GetBrightness(Color color)
        {
            return color.r + color.g + color.b;
        }
    }
}
