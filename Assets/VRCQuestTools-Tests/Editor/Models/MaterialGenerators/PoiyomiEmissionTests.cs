// <copyright file="PoiyomiEmissionTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for the emission masks and the emission channels of Poiyomi in the conversion to each target.
    /// Requires Poiyomi Toon (com.poiyomi.toon) to be installed; tests are skipped otherwise.
    /// </summary>
    public class PoiyomiEmissionTests
    {
        private const float Tolerance = 0.03f;

        private static readonly Color EmissionColor = new Color(0.8f, 0.4f, 0.1f);

        private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
        private Material source;

        /// <summary>
        /// Set up a black material without emission.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
            source = Track(new Material(Shader.Find(".poiyomi/Poiyomi Toon")));
            source.mainTexture = CreateTexture((u, v) => Color.white);
            source.color = Color.black;
        }

        /// <summary>
        /// Clean up objects.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var obj in objects)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
            objects.Clear();
        }

        /// <summary>
        /// The invert of the emission mask is baked into the emission map.
        /// </summary>
        /// <param name="channel">Emission channel.</param>
        /// <param name="invert">Whether the mask is inverted.</param>
        [Test]
        public void EmissionMapReflectsMaskInvert([Values(0, 1, 2, 3)] int channel, [Values] bool invert)
        {
            SetEmission(channel, EmissionColor, CreateMask(), 1, invert);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(true));
            AssertColor(invert ? Color.black : EmissionColor, Sample(wrapper.EmissionMap, 0.75f, 0.5f), "The right half");
            AssertColor(invert ? EmissionColor : Color.black, Sample(wrapper.EmissionMap, 0.25f, 0.5f), "The left half");
        }

        /// <summary>
        /// Poiyomi treats a missing mask as white, so the channel does not glow when it is inverted.
        /// </summary>
        /// <param name="generateTextures">Whether to generate textures.</param>
        [Test]
        public void InvertWithoutMaskDoesNotGlow([Values] bool generateTextures)
        {
            SetEmission(0, EmissionColor, null, 0, true);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(generateTextures));
            Assert.AreEqual(0.0f, wrapper.EmissionStrength);
        }

        /// <summary>
        /// An emission without an emission map is baked into the main texture by the selected component of the mask.
        /// </summary>
        /// <param name="channel">Emission channel.</param>
        /// <param name="component">Mask component which the channel reads.</param>
        /// <param name="invert">Whether the mask is inverted.</param>
        [Test]
        public void ToonLitReflectsUntexturedEmission([Values(0, 1, 2, 3)] int channel, [Values(0, 1, 2, 3)] int component, [Values] bool invert)
        {
            SetEmission(channel, EmissionColor, CreateMask(), component, invert);

            // Each component is 1 in its own quarter.
            var main = ConvertToToonLit().mainTexture;
            for (var i = 0; i < 4; i++)
            {
                foreach (var v in new[] { 0.25f, 0.75f })
                {
                    var glows = GetMaskValue(component, (i + 0.5f) / 4, v) != invert;
                    AssertColor(glows ? EmissionColor : Color.black, Sample(main, (i + 0.5f) / 4, v), $"Column {i}, v {v}");
                }
            }
        }

        /// <summary>
        /// Without a mask, the emission color is added as it is. The alpha of the color is not used.
        /// </summary>
        [Test]
        public void ToonLitIgnoresEmissionColorAlpha()
        {
            SetEmission(0, new Color(EmissionColor.r, EmissionColor.g, EmissionColor.b, 0.0f), null, 0, false);
            AssertColor(EmissionColor, Sample(ConvertToToonLit().mainTexture, 0.5f, 0.5f), "The main texture");
        }

        /// <summary>
        /// "Use Base Colors" multiplies the emission by the base color when it is baked into the main texture.
        /// </summary>
        [Test]
        public void ToonLitMultipliesEmissionByBaseColor()
        {
            var baseColor = new Color(0.2f, 0.4f, 0.5f);
            source.SetColor("_Color", baseColor.gamma);
            SetEmission(0, EmissionColor, null, 0, false);
            source.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            AssertColor(baseColor + (baseColor * EmissionColor), Sample(ConvertToToonLit().mainTexture, 0.5f, 0.5f), "The main texture");
        }

        /// <summary>
        /// Without texture generation, channels which share the mask are added.
        /// </summary>
        /// <param name="hasMask">Whether the channels have a mask.</param>
        [Test]
        public void ChannelsAreAddedWithoutTextureGeneration([Values] bool hasMask)
        {
            var mask = hasMask ? CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black) : null;
            SetEmission(0, new Color(0.6f, 0.1f, 0.0f), mask, 0, false);
            SetEmission(2, new Color(0.0f, 0.1f, 0.5f), mask, 0, false, 0.5f);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            AssertColor(new Color(0.6f, 0.15f, 0.25f), wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// Without texture generation, the first channel which has a pattern is kept when one texture cannot represent the
        /// channels. The strength of the channel is also kept.
        /// </summary>
        /// <param name="isMask">Whether the pattern is a mask instead of an emission map.</param>
        /// <param name="hasSecondPattern">Whether another channel has a different pattern.</param>
        [Test]
        public void PatternOfOneChannelIsKeptWithoutTextureGeneration([Values] bool isMask, [Values] bool hasSecondPattern)
        {
            var pattern = CreateTexture((u, v) => u < 0.1f ? Color.white : Color.black);
            SetEmission(0, new Color(0.0f, 0.3f, 0.6f), null, 0, false);
            SetEmission(1, EmissionColor, isMask ? pattern : null, 0, false, 0.5f);
            source.SetTexture("_EmissionMap1", isMask ? null : pattern);
            source.SetTextureScale(isMask ? "_EmissionMask1" : "_EmissionMap1", new Vector2(1, 2));
            if (hasSecondPattern)
            {
                SetEmission(2, Color.red, CreateTexture((u, v) => v > 0.5f ? Color.white : Color.black), 0, false);
            }

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(pattern, wrapper.EmissionMap);
            Assert.AreEqual(new Vector2(1, 2), wrapper.EmissionMapTextureScale);
            Assert.AreEqual(0.5f, wrapper.EmissionStrength);
            AssertColor(EmissionColor, wrapper.EmissionColor.linear, "The emission color");
        }

        /// <summary>
        /// Without texture generation, a small pattern on a bright emission is not lost by merging the channels into a color.
        /// </summary>
        [Test]
        public void TinyPatternIsKeptWithoutTextureGeneration()
        {
            var map = CreateTexture((u, v) => u < 0.04f && v < 0.04f ? Color.white : Color.black);
            SetEmission(0, Color.red, null, 0, false);
            SetEmission(1, Color.blue, null, 0, false);
            source.SetTexture("_EmissionMap1", map);

            Assert.AreEqual(map, new ToonStandardMaterialWrapper(ConvertToToonStandard(false)).EmissionMap);
        }

        /// <summary>
        /// Without texture generation, a channel which does not glow or cannot be converted does not hide the following channels.
        /// </summary>
        /// <param name="reason">Why the first channel is not converted.</param>
        /// <param name="hasOthers">Whether there are other channels to convert.</param>
        [Test]
        public void FollowingChannelIsUsedWithoutTextureGeneration([Values("black color", "black map", "hidden map", "inverted mask")] string reason, [Values] bool hasOthers)
        {
            SetEmission(0, reason == "black color" ? Color.black : Color.red, null, 0, false);
            switch (reason)
            {
                case "black color":
                    source.SetTexture("_EmissionMap", CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black));
                    break;
                case "black map":
                    source.SetTexture("_EmissionMap", CreateTexture((u, v) => Color.black));
                    break;
                case "hidden map":
                    source.SetTexture("_EmissionMap", CreateTexture((u, v) => u > 0.1f && u < 0.4f ? Color.white : Color.black));
                    source.SetTexture("_EmissionMask", CreateTexture((u, v) => u > 0.6f && u < 0.9f ? Color.white : Color.black));
                    break;
                default:
                    source.SetTexture("_EmissionMask", CreateTexture((u, v) => u > 0.25f ? Color.white : Color.black));
                    source.SetFloat("_EmissionMaskInvert", 1.0f);
                    break;
            }

            var map = CreateTexture((u, v) => v > 0.5f ? Color.white : Color.black);
            if (hasOthers)
            {
                // The color does not take priority over the patterns. The two patterns cannot be merged.
                SetEmission(1, Color.blue, null, 0, false, 0.5f);
                SetEmission(2, EmissionColor, null, 0, false);
                source.SetTexture("_EmissionMap2", map);
                SetEmission(3, Color.green, null, 0, false);
                source.SetTexture("_EmissionMap3", CreateTexture((u, v) => u > 0.3f && u < 0.5f ? Color.white : Color.black));
            }

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            if (hasOthers)
            {
                Assert.AreEqual(map, wrapper.EmissionMap);
                AssertColor(EmissionColor, wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
            }
            else if (reason != "black map")
            {
                AssertColor(Color.black, wrapper.EmissionColor, "The emission color");
            }
        }

        /// <summary>
        /// Without texture generation, channels of "Use Base Colors" are merged by the main texture.
        /// </summary>
        [Test]
        public void BaseColorChannelsAreAddedWithoutTextureGeneration()
        {
            source.mainTexture = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            source.color = Color.white;
            SetEmission(0, new Color(0.6f, 0.1f, 0.0f), null, 0, false);
            SetEmission(1, new Color(0.0f, 0.1f, 0.5f), null, 0, false);
            source.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            source.SetFloat("_EmissionBaseColorAsMap1", 1.0f);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(source.mainTexture, wrapper.EmissionMap);
            AssertColor(new Color(0.6f, 0.2f, 0.5f), wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// Without texture generation, channels which share a soft mask are merged even when they are too bright for Toon Standard.
        /// </summary>
        [Test]
        public void HdrChannelsAreAddedWithoutTextureGeneration()
        {
            var mask = CreateTexture((u, v) => new Color(u, u, u));
            SetEmission(0, new Color(2.0f, 0.0f, 0.0f), mask, 0, false, 2.0f);
            SetEmission(1, new Color(0.0f, 2.0f, 0.8f), mask, 0, false);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            AssertColor(new Color(2.0f, 1.0f, 0.4f), wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// Without texture generation, a grayscale mask is the emission map whichever color component the channel reads.
        /// </summary>
        /// <param name="component">Mask component which the channel reads.</param>
        [Test]
        public void GrayscaleMaskIsEmissionMapWithoutTextureGeneration([Values(0, 1, 2)] int component)
        {
            var mask = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, mask, component, false, 0.5f);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            Assert.AreEqual(0.5f, wrapper.EmissionStrength, "The strength may be animated, so it should be kept.");
            AssertColor(EmissionColor, wrapper.EmissionColor.linear, "The emission color");
        }

        /// <summary>
        /// Without texture generation, a mask which cannot be an emission map disables the emission, instead of tinting the
        /// emission or glowing where the mask hides it.
        /// </summary>
        /// <param name="invert">Whether the mask is inverted.</param>
        [Test]
        public void PackedOrInvertedMaskDoesNotGlowWithoutTextureGeneration([Values] bool invert)
        {
            var mask = invert ? CreateTexture((u, v) => u > 0.25f ? Color.white : Color.black) : CreateMask();
            SetEmission(0, EmissionColor, mask, 0, invert);
            AssertColor(Color.black, new ToonStandardMaterialWrapper(ConvertToToonStandard(false)).EmissionColor, "The emission color");
        }

        /// <summary>
        /// Without texture generation, the mask takes priority over the emission map which glows where the mask hides it.
        /// </summary>
        /// <param name="component">Mask component which the channel reads.</param>
        [Test]
        public void MaskIsUsedWhenMapGlowsOutsideWithoutTextureGeneration([Values(0, 1, 2)] int component)
        {
            var mask = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, mask, component, false, 0.5f);
            source.SetTexture("_EmissionMap", CreateTexture((u, v) => u > 0.5f ? new Color(1.0f, 0.0f, 1.0f) : Color.white));
            source.SetTextureScale("_EmissionMask", new Vector2(1, 2));

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            Assert.AreEqual(new Vector2(1, 2), wrapper.EmissionMapTextureScale);
            Assert.AreEqual(0.5f, wrapper.EmissionStrength, "The strength may be animated, so it should be kept.");
            AssertColor(new Color(EmissionColor.r, 0.0f, EmissionColor.b), wrapper.EmissionColor.linear, "The emission color");
        }

        /// <summary>
        /// Without texture generation, the emission map is used when it glows only where the mask does not hide it. The mask is
        /// read by the component and the invert of the channel.
        /// </summary>
        /// <param name="component">Mask component which the channel reads.</param>
        /// <param name="invert">Whether the mask is inverted.</param>
        /// <param name="glows">Whether the emission map glows where the channel glows.</param>
        [Test]
        public void MapInsideMaskIsUsedWithoutTextureGeneration([Values(0, 1, 2, 3)] int component, [Values] bool invert, [Values] bool glows)
        {
            SetEmission(0, EmissionColor, CreateMask(), component, invert);
            var map = CreateTexture((u, v) => (GetMaskValue(component, u, v) != invert) == glows ? Color.white : Color.black);
            source.SetTexture("_EmissionMap", map);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            AssertColor(glows ? EmissionColor : Color.black, wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
            if (glows)
            {
                Assert.AreEqual(map, wrapper.EmissionMap);
            }
        }

        /// <summary>
        /// Without texture generation, the emission is disabled when the emission map glows outside of a mask which cannot be an
        /// emission map.
        /// </summary>
        /// <param name="component">Mask component which the channel reads.</param>
        /// <param name="invert">Whether the mask is inverted.</param>
        [Test]
        public void MapOutsidePackedOrInvertedMaskDoesNotGlowWithoutTextureGeneration([Values(0, 3)] int component, [Values] bool invert)
        {
            SetEmission(0, EmissionColor, CreateMask(), component, invert);
            source.SetTexture("_EmissionMap", CreateTexture((u, v) => Color.white));
            AssertColor(Color.black, new ToonStandardMaterialWrapper(ConvertToToonStandard(false)).EmissionColor, "The emission color");
        }

        /// <summary>
        /// Without texture generation, the tiling of the mask decides whether the emission map glows outside of it.
        /// </summary>
        /// <param name="tiled">Whether the mask is tiled to match the emission map.</param>
        [Test]
        public void MaskTilingIsConsideredWithoutTextureGeneration([Values] bool tiled)
        {
            var mask = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            var map = CreateTexture((u, v) => Mathf.Repeat(u * 2, 1.0f) > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, mask, 0, false);
            source.SetTexture("_EmissionMap", map);
            source.SetTextureScale("_EmissionMask", new Vector2(tiled ? 2 : 1, 1));

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(tiled ? map : mask, wrapper.EmissionMap);
        }

        /// <summary>
        /// Without texture generation, a uniform mask darkens the emission map, and the main color tints it by "Use Base Colors".
        /// </summary>
        /// <param name="baseColorAsMap">Whether to use "Use Base Colors".</param>
        [Test]
        public void UniformMaskDarkensMapWithoutTextureGeneration([Values] bool baseColorAsMap)
        {
            var baseColor = new Color(0.5f, 1.0f, 0.5f);
            source.SetColor("_Color", baseColor.gamma);
            var map = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, CreateTexture((u, v) => new Color(0.5f, 0.5f, 0.5f).gamma), 0, false);
            source.SetTexture("_EmissionMap", map);
            source.SetFloat("_EmissionBaseColorAsMap", baseColorAsMap ? 1.0f : 0.0f);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(map, wrapper.EmissionMap);
            AssertColor(EmissionColor * 0.5f * (baseColorAsMap ? baseColor : Color.white), wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// The alpha of the emission map is not used even when the mask is used instead of it.
        /// </summary>
        [Test]
        public void MapAlphaIsIgnoredWithMaskWithoutTextureGeneration()
        {
            var mask = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, mask, 0, false);
            source.SetTexture("_EmissionMap", CreateTexture((u, v) => new Color(1.0f, 1.0f, 1.0f, 0.0f)));

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            AssertColor(EmissionColor, wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// A packed mask is not regarded as grayscale even when its colorful parts are small.
        /// </summary>
        [Test]
        public void SmallPackedMaskIsNotEmissionMapWithoutTextureGeneration()
        {
            var mask = CreateTexture((u, v) => new Color(u < 0.1f && v < 0.1f ? 1.0f : 0.0f, u > 0.9f && v < 0.1f ? 1.0f : 0.0f, 0.0f));
            SetEmission(0, Color.white, mask, 1, false);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreNotEqual(mask, wrapper.EmissionMap);
            AssertColor(Color.black, wrapper.EmissionColor, "The emission color");
        }

        /// <summary>
        /// Without texture generation, a small bright emission map is kept rather than a dim glow of the whole material.
        /// </summary>
        [Test]
        public void SmallBrightMapIsUsedWithoutTextureGeneration()
        {
            var map = CreateTexture((u, v) => u < 0.2f && v < 0.1f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, null, 0, false);
            source.SetTexture("_EmissionMap", map);
            SetEmission(1, Color.white, null, 0, false, 0.05f);

            Assert.AreEqual(map, new ToonStandardMaterialWrapper(ConvertToToonStandard(false)).EmissionMap);
        }

        /// <summary>
        /// Without texture generation, a small part of another channel which is too bright does not darken the kept one.
        /// </summary>
        [Test]
        public void HdrPartDoesNotDarkenOthersWithoutTextureGeneration()
        {
            var map = CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black);
            SetEmission(0, EmissionColor, null, 0, false);
            source.SetTexture("_EmissionMap", map);
            SetEmission(1, Color.white, null, 0, false, 20.0f);
            source.SetTexture("_EmissionMap1", CreateTexture((u, v) => u < 0.04f && v < 0.04f ? Color.white : Color.black));

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(map, wrapper.EmissionMap);
            AssertColor(EmissionColor, wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// Without texture generation, an HDR color keeps its hue and the brightness which Toon Standard can represent.
        /// </summary>
        /// <param name="hasMask">Whether the channel has a mask.</param>
        /// <param name="strength">Emission strength.</param>
        [Test]
        public void HdrColorIsKeptWithoutTextureGeneration([Values] bool hasMask, [Values(0.25f, 1.0f)] float strength)
        {
            var mask = hasMask ? CreateTexture((u, v) => u > 0.5f ? Color.white : Color.black) : null;
            SetEmission(0, new Color(4.0f, 2.0f, 0.8f), mask, 0, false, strength);

            var wrapper = new ToonStandardMaterialWrapper(ConvertToToonStandard(false));
            Assert.AreEqual(mask, wrapper.EmissionMap);
            var intensity = Mathf.Min(4.0f * strength, 2.0f);
            AssertColor(new Color(1.0f, 0.5f, 0.2f) * intensity, wrapper.EmissionColor.linear * wrapper.EmissionStrength, "The emission color");
        }

        /// <summary>
        /// The main texture takes the size of the mask when the material has no main texture.
        /// </summary>
        [Test]
        public void ToonLitKeepsMaskSizeWithoutMainTexture()
        {
            source.mainTexture = null;
            SetEmission(0, EmissionColor, CreateMask(), 1, false);

            var main = ConvertToToonLit().mainTexture;
            Assert.AreEqual(64, main.width);
            AssertColor(EmissionColor, Sample(main, 0.75f, 0.5f), "The right half");
            AssertColor(Color.black, Sample(main, 0.25f, 0.5f), "The left half");
        }

        /// <summary>
        /// R: the 1st column, G: the right half, B: the lower half, A: the upper left.
        /// </summary>
        private static bool GetMaskValue(int component, float u, float v)
        {
            switch (component)
            {
                case 0:
                    return u < 0.25f;
                case 1:
                    return u > 0.5f;
                case 2:
                    return v < 0.5f;
                default:
                    return u < 0.5f && v > 0.5f;
            }
        }

        private static Color Sample(Texture texture, float u, float v)
        {
            var decoded = TestUtils.DecodeToRGBA32((Texture2D)texture, texture.width, texture.height);
            try
            {
                return decoded.GetPixel((int)(u * texture.width), (int)(v * texture.height)).linear;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(expected[i], actual[i], Tolerance, $"{message}: expected {expected}, actual {actual}");
            }
        }

        private void SetEmission(int channel, Color color, Texture mask, int component, bool invert, float strength = 1.0f)
        {
            var suffix = channel == 0 ? string.Empty : channel.ToString();
            source.SetFloat("_EnableEmission" + suffix, 1.0f);
            source.SetColor("_EmissionColor" + suffix, color);
            source.SetFloat("_EmissionStrength" + suffix, strength);
            source.SetTexture("_EmissionMask" + suffix, mask);
            source.SetFloat(channel == 0 ? "_EmissionMaskChannel" : $"_EmissionMask{channel}Channel", component);
            source.SetFloat("_EmissionMaskInvert" + suffix, invert ? 1.0f : 0.0f);
        }

        private Material ConvertToToonStandard(bool generateTextures)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateTextures,
                mobileTextureFormat = MobileTextureFormat.NoOverride,
            };
            return Generate(new ToonStandardGenerator(settings, null, false));
        }

        private Material ConvertToToonLit()
        {
            return Generate(new ToonLitGenerator(new ToonLitConvertSettings { mainTextureBrightness = 1.0f }));
        }

        private Material Generate(IMaterialGenerator generator)
        {
            Material result = null;
            generator.GenerateMaterial(new PoiyomiMaterial(source), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { result = mat; }).WaitForCompletion();
            Assert.IsNotNull(result);
            foreach (var texture in result.GetTexturePropertyNames().Select(result.GetTexture).Where(t => t != null && !objects.Contains(t) && string.IsNullOrEmpty(UnityEditor.AssetDatabase.GetAssetPath(t))))
            {
                Track(texture);
            }
            return Track(result);
        }

        private Texture2D CreateMask()
        {
            return CreateTexture((u, v) => new Color(GetMaskValue(0, u, v) ? 1 : 0, GetMaskValue(1, u, v) ? 1 : 0, GetMaskValue(2, u, v) ? 1 : 0, GetMaskValue(3, u, v) ? 1 : 0));
        }

        private Texture2D CreateTexture(Func<float, float, Color> pixel)
        {
            const int size = 64;
            var texture = Track(new Texture2D(size, size, TextureFormat.RGBA32, false));
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, pixel((x + 0.5f) / size, (y + 0.5f) / size));
                }
            }
            texture.Apply();
            return texture;
        }

        private T Track<T>(T obj)
            where T : UnityEngine.Object
        {
            objects.Add(obj);
            return obj;
        }
    }
}
