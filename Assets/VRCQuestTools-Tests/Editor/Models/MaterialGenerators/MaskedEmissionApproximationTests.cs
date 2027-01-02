// <copyright file="MaskedEmissionApproximationTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for <see cref="MaskedEmissionApproximation"/>.
    /// </summary>
    internal class MaskedEmissionApproximationTests
    {
        private const int Size = 64;

        private static readonly (Vector2 Scale, Vector2 Offset) Identity = (Vector2.one, Vector2.zero);

        /// <summary>
        /// The mask is used with the average color of the emission map in the mask, when the map glows outside of the mask.
        /// </summary>
        [Test]
        public void Approximate_MapGlowsOutsideOfMask_UsesMask()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.red : Color.blue);
            using var mask = CreateTexture((x, y) => x < 0.25f ? Color.white : Color.black);

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsTrue(useMask);
            AssertColor(Color.red, color);
        }

        /// <summary>
        /// A small part which the mask hides does not glow either.
        /// </summary>
        [Test]
        public void Approximate_MaskHidesSmallPart_UsesMask()
        {
            using var map = CreateTexture((x, y) => Color.white);
            using var mask = CreateTexture((x, y) => x < 0.2f && y < 0.2f ? Color.black : Color.white);

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsTrue(useMask);
            AssertColor(Color.white, color);
        }

        /// <summary>
        /// Narrow parts which the mask hides do not glow either.
        /// </summary>
        /// <param name="maskWidth">Width of the mask.</param>
        /// <param name="period">Period of the stripes in pixels of the mask.</param>
        /// <param name="hiddenWidth">Width of the hidden part of each stripe in pixels of the mask.</param>
        [TestCase(1024, 24, 16)]
        [TestCase(32, 32, 2)]
        public void Approximate_MaskHidesStripes_UsesMask(int maskWidth, int period, int hiddenWidth)
        {
            using var map = CreateTexture((x, y) => Color.white);
            using var mask = CreateTexture((x, y) => (int)(x * maskWidth) % period < hiddenWidth ? Color.black : Color.white, maskWidth, maskWidth);

            Assert.IsTrue(MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity).UseMask);
        }

        /// <summary>
        /// The emission map is used as it is when the mask does not hide any light of it, even if both have the same shape.
        /// </summary>
        /// <param name="maskRadius">Radius of the round mask. The emission map glows in the radius 0.2.</param>
        [TestCase(0.2f)]
        [TestCase(0.4f)]
        public void Approximate_MapIsInsideOfMask_UsesMap(float maskRadius)
        {
            using var map = CreateTexture((x, y) => GetDistance(x, y) < 0.2f ? new Color(0.2f, 1.0f, 0.8f) : Color.black);
            using var mask = CreateTexture((x, y) => GetDistance(x, y) < maskRadius ? Color.white : Color.black);

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsFalse(useMask);
            AssertColor(Color.white, color);
        }

        /// <summary>
        /// The emission map keeps its pattern and is darkened when the mask is uniform.
        /// </summary>
        [Test]
        public void Approximate_UniformMask_DarkensMap()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.red : Color.cyan);
            using var mask = CreateTexture((x, y) => new Color(0.5f, 0.5f, 0.5f, 1.0f));

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsFalse(useMask);
            AssertColor(new Color(0.5f, 0.5f, 0.5f).linear, color);
        }

        /// <summary>
        /// The tiling and offset of both textures are considered.
        /// </summary>
        [Test]
        public void Approximate_ConsidersTilingAndOffset()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            using var mask = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            var shifted = (Vector2.one, new Vector2(0.5f, 0.0f));
            var tiled = (new Vector2(2.0f, 1.0f), Vector2.zero);

            Assert.IsFalse(MaskedEmissionApproximation.Approximate(map.Object, shifted, mask.Object, shifted).UseMask, "The same offset should match.");
            Assert.IsTrue(MaskedEmissionApproximation.Approximate(map.Object, tiled, mask.Object, Identity).UseMask, "The tiled map should glow outside of the mask.");
        }

        /// <summary>
        /// When the emission map is not on mesh UV0, the mask is used unless it is uniform, because the positions cannot be compared.
        /// </summary>
        [Test]
        public void Approximate_MapOnOtherUV_UsesMaskUnlessUniform()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            using var mask = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            using var uniform = CreateTexture((x, y) => Color.white);

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, null, mask.Object, Identity);
            Assert.IsTrue(useMask);
            AssertColor(new Color(0.5f, 0.5f, 0.5f), color);

            Assert.IsFalse(MaskedEmissionApproximation.Approximate(map.Object, null, uniform.Object, Identity).UseMask);
        }

        /// <summary>
        /// The brightness is almost kept when both textures have the same thin lines in a large texture.
        /// </summary>
        [Test]
        public void Approximate_SameThinLines_KeepsBrightness()
        {
            Color GetLine(float x, float y) => (int)(x * 1024) % 64 < 2 ? Color.white : Color.black;
            using var map = CreateTexture(GetLine, 1024, 1024);
            using var mask = CreateTexture(GetLine, 1024, 1024);

            // Both textures have the same shape, so either of them can be used.
            var (_, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.Greater(color.r, 0.7f, "The lines should not be darkened by the downscale before the multiplication.");
        }

        /// <summary>
        /// Blurred edges of the same shape in different resolutions are not regarded as light outside of the mask.
        /// </summary>
        /// <param name="mapWidth">Width of the emission map.</param>
        /// <param name="maskWidth">Width of the mask.</param>
        [TestCase(512, 32)]
        [TestCase(32, 32)]
        [TestCase(128, 512)]
        public void Approximate_SameShapeInOtherResolution_UsesMap(int mapWidth, int maskWidth)
        {
            Color GetShape(float x, float y) => x < 0.5f ? Color.white : Color.black;
            using var map = CreateTexture(GetShape, mapWidth, 64);
            using var mask = CreateTexture(GetShape, maskWidth, 64);

            Assert.IsFalse(MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity).UseMask);
        }

        /// <summary>
        /// Toon Standard ignores the alpha, so a white mask whose shape is only in the alpha is not used when the emission map
        /// glows less outside of it.
        /// </summary>
        [Test]
        public void Approximate_MaskShapeIsInAlpha_ChoosesLessLeak()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            using var mask = CreateTexture((x, y) => x < 0.4f ? Color.white : new Color(1.0f, 1.0f, 1.0f, 0.0f));

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsFalse(useMask);
            AssertColor(new Color(0.8f, 0.8f, 0.8f), color);
        }

        /// <summary>
        /// The color of the mask considers the transparent part of the emission map.
        /// </summary>
        [Test]
        public void Approximate_TransparentMap_DarkensMask()
        {
            using var map = CreateTexture((x, y) => new Color(1.0f, 1.0f, 1.0f, 0.5f));
            using var mask = CreateTexture((x, y) => x < 0.25f ? Color.white : Color.black);

            var (useMask, color) = MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity);

            Assert.IsTrue(useMask);
            AssertColor(new Color(0.5f, 0.5f, 0.5f), color);
        }

        /// <summary>
        /// Nothing glows when the mask hides the whole emission map.
        /// </summary>
        [Test]
        public void Approximate_MaskHidesEverything_IsBlack()
        {
            using var map = CreateTexture((x, y) => x < 0.5f ? Color.white : Color.black);
            using var mask = CreateTexture((x, y) => x < 0.5f ? Color.black : Color.white);
            using var black = CreateTexture((x, y) => Color.black);

            AssertColor(Color.black, MaskedEmissionApproximation.Approximate(map.Object, Identity, mask.Object, Identity).Color);
            AssertColor(Color.black, MaskedEmissionApproximation.Approximate(map.Object, Identity, black.Object, Identity).Color);
        }

        private static float GetDistance(float x, float y)
        {
            return new Vector2(x - 0.5f, y - 0.5f).magnitude;
        }

        private static DisposableObject<Texture2D> CreateTexture(Func<float, float, Color> getColor, int width = Size, int height = Size)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    texture.SetPixel(x, y, getColor((x + 0.5f) / width, (y + 0.5f) / height));
                }
            }
            texture.Apply(false, true);
            return DisposableObject.New(texture);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 0.05f, "R");
            Assert.AreEqual(expected.g, actual.g, 0.05f, "G");
            Assert.AreEqual(expected.b, actual.b, 0.05f, "B");
        }
    }
}
