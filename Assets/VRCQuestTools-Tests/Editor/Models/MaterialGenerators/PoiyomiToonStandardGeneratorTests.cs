// <copyright file="PoiyomiToonStandardGeneratorTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for Poiyomi to ToonStandard conversion.
    /// </summary>
    public class PoiyomiToonStandardGeneratorTests
    {
        private const string PoiyomiShaderName = ".poiyomi/Poiyomi Toon";

        private static readonly Color MainColor = new Color(0.5f, 0.25f, 1.0f, 1.0f);

        /// <summary>
        /// Ensure non-bake conversion preserves main texture scale/offset from _MainTex_ST.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_MainTextureST_Preserved()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            var expectedScale = new Vector2(2.5f, 3.0f);
            var expectedOffset = new Vector2(0.1f, 0.2f);
            sourceMaterial.Object.SetVector("_MainTex_ST", new Vector4(expectedScale.x, expectedScale.y, expectedOffset.x, expectedOffset.y));

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(expectedScale, wrapper.MainTextureScale, "Main texture scale should be preserved.");
            Assert.AreEqual(expectedOffset, wrapper.MainTextureOffset, "Main texture offset should be preserved.");
        }

        /// <summary>
        /// Ensure non-bake conversion uses flat ramp when shading is disabled.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_ShadingDisabled_UsesFlatRamp()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_ShadingEnabled", 0.0f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(ToonStandardMaterialWrapper.RampTexture.Flat, wrapper.ShadowRamp, "Shadow ramp should be flat when shading is disabled.");
        }

        /// <summary>
        /// Ensure non-bake conversion uses fallback ramp when shading is enabled.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_ShadingEnabled_UsesFallbackRamp()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_ShadingEnabled", 1.0f);

            using var fallbackRamp = DisposableObject.New(new Texture2D(2, 2));
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
                fallbackShadowRamp = fallbackRamp.Object,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(fallbackRamp.Object, wrapper.ShadowRamp, "Shadow ramp should use fallback when shading is enabled.");
        }

        /// <summary>
        /// Ensure non-bake conversion disables emission when all channels are off.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_EmissionDisabled()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_EnableEmission", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            using var sharedBlack = DisposableObject.New(new Texture2D(2, 2));
            sharedBlack.Object.SetPixel(0, 0, Color.black);
            sharedBlack.Object.Apply();

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, sharedBlack.Object, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(sharedBlack.Object, wrapper.EmissionMap, "Emission map should be shared black texture when emission is disabled.");
            Assert.AreEqual(Color.black, wrapper.EmissionColor, "Emission color should be black when emission is disabled.");
        }

        /// <summary>
        /// Preserve an enabled channel's color and strength, including zero, without baking its strength twice.
        /// </summary>
        /// <param name="bake">Whether texture baking is enabled.</param>
        /// <param name="strength">Source emission strength.</param>
        [TestCase(false, 0.0f)]
        [TestCase(false, 0.5f)]
        [TestCase(true, 0.0f)]
        [TestCase(true, 0.5f)]
        public void ConvertToToonStandard_UntexturedEmissionStrengthPreserved(bool bake, float strength)
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_EnableEmission", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 1.0f);
            sourceMaterial.Object.SetFloat("_EmissionStrength3", strength);
            sourceMaterial.Object.SetColor("_EmissionColor3", Color.red);
            sourceMaterial.Object.SetTexture("_EmissionMap3", null);
            sourceMaterial.Object.SetTexture("_EmissionMask3", null);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap3", 0.0f);
            sourceMaterial.Object.mainTexture = null;

            using var sharedBlack = DisposableObject.New(new Texture2D(2, 2));
            sharedBlack.Object.SetPixel(0, 0, Color.black);
            sharedBlack.Object.Apply();

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = bake,
                useNormalMap = false,
                useMatcap = false,
                useOcclusion = false,
                useSpecular = false,
                generateShadowRamp = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, sharedBlack.Object, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreNotEqual(sharedBlack.Object, wrapper.EmissionMap, "An enabled channel must not be replaced with a black texture.");
            Assert.AreEqual(Color.red, wrapper.EmissionColor);
            Assert.AreEqual(strength, wrapper.EmissionStrength);
        }

        /// <summary>
        /// Ensure non-bake conversion uses the texture scale/offset of the channel the primary
        /// emission map comes from, not always channel 0.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_EmissionMapST_FromSelectedChannel()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var emissionMap1 = DisposableObject.New(new Texture2D(4, 4));

            // Disable channel 0, enable only channel 1 with its own UV transform.
            sourceMaterial.Object.SetFloat("_EnableEmission", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap1", emissionMap1.Object);
            var expectedScale = new Vector2(2.0f, 3.0f);
            var expectedOffset = new Vector2(0.25f, 0.5f);
            sourceMaterial.Object.SetTextureScale("_EmissionMap1", expectedScale);
            sourceMaterial.Object.SetTextureOffset("_EmissionMap1", expectedOffset);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(emissionMap1.Object, wrapper.EmissionMap, "Emission map should come from channel 1.");
            Assert.AreEqual(expectedScale, wrapper.EmissionMapTextureScale, "Emission map scale should come from channel 1.");
            Assert.AreEqual(expectedOffset, wrapper.EmissionMapTextureOffset, "Emission map offset should come from channel 1.");
        }

        /// <summary>
        /// Two untextured emission channels are combined by the bake instead of being replaced with white.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_Bake_UntexturedEmissionChannelsCombined()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(CreateTwoUntexturedEmissionChannels(shader));

            // The bake multiplies the strength, so use full strength to compare the colors.
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
                maxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useEmission = true;

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var emissionMap = new ToonStandardMaterialWrapper(resultMat).EmissionMap as Texture2D;
            Assert.IsNotNull(emissionMap, "The channels should be baked into an emission map.");
            using var decoded = DisposableObject.New(TestUtils.DecodeToRGBA32(emissionMap, emissionMap.width, emissionMap.height));
            var color = decoded.Object.GetPixel(emissionMap.width / 2, emissionMap.height / 2);
            Assert.Greater(color.r, 0.9f, "Red of channel 0 should remain.");
            Assert.Greater(color.g, 0.9f, "Green of channel 1 should be added.");
            Assert.Less(color.b, 0.1f, "The combined emission should be yellow, not white.");
        }

        /// <summary>
        /// Without texture generation, two untextured emission channels convert the first channel's color and strength
        /// instead of white.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_UntexturedEmissionChannelsUseFirstChannel()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(CreateTwoUntexturedEmissionChannels(shader));

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(Color.red, wrapper.EmissionColor, "The color of channel 0 should be used.");
            Assert.AreEqual(0.5f, wrapper.EmissionStrength, "The strength of channel 0 should be used.");
        }

        /// <summary>
        /// The emission bake samples the albedo for Base Color as Map with the main texture tiling, because the baked
        /// emission map is used on mesh UV0.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_Bake_BaseColorAsMapFollowsMainTiling()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.mainTexture = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/linear_gradation.png");
            sourceMaterial.Object.mainTextureOffset = new Vector2(0.5f, 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.white);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", null);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
                maxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useEmission = true;

            var generator = new ToonStandardGenerator(settings, null, false);
            Material resultMat = null;
            generator.GenerateMaterial(new PoiyomiMaterial(sourceMaterial.Object), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            var emissionMap = new ToonStandardMaterialWrapper(resultMat).EmissionMap as Texture2D;
            Assert.IsNotNull(emissionMap, "The emission should be baked into an emission map.");

            // The gradation increases along U. Shifted by half a tile, the left half of mesh UV0 shows its brighter half.
            var left = SamplePixel(emissionMap, 0.25f, 0.5f);
            var right = SamplePixel(emissionMap, 0.75f, 0.5f);
            Assert.Greater(left.grayscale, right.grayscale + 0.2f, "The emission should follow the main texture offset.");
        }

        /// <summary>
        /// An emission channel which uses Base Color as Map keeps the detail of the baked albedo instead of being baked at 4x4.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_Bake_BaseColorAsMapEmissionKeepsAlbedoSize()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var albedo = DisposableObject.New(TestUtils.LoadUncompressedTexture("albedo_1024px_png.png"));
            sourceMaterial.Object.mainTexture = albedo.Object;
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.white);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", null);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
                maxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useEmission = true;

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var emissionMap = new ToonStandardMaterialWrapper(resultMat).EmissionMap;
            Assert.IsNotNull(emissionMap, "The channel should be baked into an emission map.");
            Assert.AreEqual(256, emissionMap.width, "The emission map should have the size of the baked albedo.");
            Assert.AreEqual(256, emissionMap.height, "The emission map should have the size of the baked albedo.");
        }

        /// <summary>
        /// Without texture generation, an untextured emission channel which uses Base Color as Map uses the main texture as
        /// the emission map, tinted by the main color, instead of glowing in the plain emission color.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_BaseColorAsMapEmissionUsesMainTexture()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var albedo = DisposableObject.New(TestUtils.LoadUncompressedTexture("albedo_1024px_png.png"));
            sourceMaterial.Object.mainTexture = albedo.Object;
            sourceMaterial.Object.color = new Color(1.0f, 0.5f, 0.25f, 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.white);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", null);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(albedo.Object, wrapper.EmissionMap, "The main texture should be the emission map.");
            Assert.AreEqual(1.0f, wrapper.EmissionColor.r, 1e-3f, "The emission color should be tinted by the main color (R).");
            Assert.AreEqual(0.5f, wrapper.EmissionColor.g, 1e-3f, "The emission color should be tinted by the main color (G).");
            Assert.AreEqual(0.25f, wrapper.EmissionColor.b, 1e-3f, "The emission color should be tinted by the main color (B).");
        }

        /// <summary>
        /// Without texture generation, an enabled channel with only an emission mask uses its mask as the emission map, and a
        /// disabled channel's emission map is never used.
        /// </summary>
        /// <param name="invertMask">Whether the mask is inverted, which an emission map cannot express.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ConvertToToonStandard_NonBake_MaskOnlyChannelUsesMask(bool invertMask)
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var disabledChannelMap = DisposableObject.New(new Texture2D(4, 4));
            using var mask = DisposableObject.New(new Texture2D(4, 4));
            sourceMaterial.Object.SetFloat("_EnableEmission", 0.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", disabledChannelMap.Object);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor1", Color.cyan);
            sourceMaterial.Object.SetFloat("_EmissionStrength1", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap1", null);
            sourceMaterial.Object.SetTexture("_EmissionMask1", mask.Object);
            sourceMaterial.Object.SetTextureScale("_EmissionMask1", new Vector2(2, 3));
            sourceMaterial.Object.SetFloat("_EmissionMaskInvert1", invertMask ? 1.0f : 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreNotEqual(disabledChannelMap.Object, wrapper.EmissionMap, "The map of the disabled channel should not be used.");
            Assert.AreEqual(Color.cyan, wrapper.EmissionColor, "The color of the enabled channel should be used.");
            if (invertMask)
            {
                Assert.IsNull(wrapper.EmissionMap, "An inverted mask cannot be used as the emission map.");
            }
            else
            {
                Assert.AreEqual(mask.Object, wrapper.EmissionMap, "The mask should be the emission map.");
                Assert.AreEqual(new Vector2(2, 3), wrapper.EmissionMapTextureScale, "The emission map should use the mask tiling.");
            }
        }

        /// <summary>
        /// Without texture generation, the mask of a channel without an emission map takes precedence over Base Color as Map,
        /// because it limits where the channel glows.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_MaskTakesPrecedenceOverBaseColorAsMap()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var albedo = DisposableObject.New(new Texture2D(4, 4));
            using var mask = DisposableObject.New(new Texture2D(4, 4));
            sourceMaterial.Object.mainTexture = albedo.Object;
            sourceMaterial.Object.color = MainColor;
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.white);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", mask.Object);
            sourceMaterial.Object.SetFloat("_EmissionMaskInvert", 0.0f);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(mask.Object, wrapper.EmissionMap, "The mask should be the emission map.");
            AssertColor(MainColor, wrapper.EmissionColor, "Base Color as Map should still tint the emission with the main color.");
        }

        /// <summary>
        /// Without texture generation, an enabled channel whose strength is 0 does not glow, so it is not converted even when
        /// it has an emission map.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_PrefersGlowingChannel()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var map = DisposableObject.New(new Texture2D(4, 4));
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.red);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", null);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor1", Color.green);
            sourceMaterial.Object.SetFloat("_EmissionStrength1", 0.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap1", map.Object);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            using var resultMaterial = DisposableObject.New(ConvertWithoutTextureGeneration(sourceMaterial.Object));
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.AreEqual(Color.red, wrapper.EmissionColor, "The color of the glowing channel should be used.");
            Assert.AreEqual(1.0f, wrapper.EmissionStrength, "The strength of the glowing channel should be used.");
            Assert.AreNotEqual(map.Object, wrapper.EmissionMap, "The map of the channel with strength 0 should not be used.");
        }

        /// <summary>
        /// Without texture generation, the mask is reused as the emission map only when the channel reads its red component,
        /// because Toon Standard multiplies the whole RGB of the emission map. A mask of another component cannot be
        /// expressed, so the channel does not glow instead of glowing everywhere.
        /// </summary>
        /// <param name="maskComponent">Mask component the channel reads (0: R, 1: G, 2: B, 3: A).</param>
        /// <param name="usesMask">Whether the mask is expected as the emission map.</param>
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(3, false)]
        public void ConvertToToonStandard_NonBake_MaskOfRedComponentOnly(int maskComponent, bool usesMask)
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var mask = DisposableObject.New(new Texture2D(4, 4));
            sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.cyan);
            sourceMaterial.Object.SetFloat("_EmissionStrength", 1.0f);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetTexture("_EmissionMask", mask.Object);
            sourceMaterial.Object.SetFloat("_EmissionMaskChannel", maskComponent);
            sourceMaterial.Object.SetFloat("_EmissionMaskInvert", 0.0f);
            sourceMaterial.Object.SetFloat("_EmissionBaseColorAsMap", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

            using var resultMaterial = DisposableObject.New(ConvertWithoutTextureGeneration(sourceMaterial.Object));
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            if (usesMask)
            {
                Assert.AreEqual(mask.Object, wrapper.EmissionMap, "A red component mask should be the emission map.");
            }
            else
            {
                Assert.AreNotEqual(mask.Object, wrapper.EmissionMap, "A mask of another component cannot be the emission map.");
                Assert.AreEqual(Color.black, wrapper.EmissionColor, "A mask which cannot be expressed should not glow everywhere.");
            }
        }

        /// <summary>
        /// The platform override of the emission bake comes only from enabled channels, because disabled channels are not baked.
        /// </summary>
        [Test]
        public void GetEmissionMapPlatformOverride_IgnoresDisabledChannels()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            var folder = $"Assets/VRCQuestTools-Tests/Temp/{System.Guid.NewGuid():N}";
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var path = $"{folder}/disabled_channel_map.png";
                using (var texture = DisposableObject.New(new Texture2D(64, 64)))
                {
                    System.IO.File.WriteAllBytes(path, texture.Object.EncodeToPNG());
                }
                UnityEditor.AssetDatabase.ImportAsset(path);
                var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
                importer.SetPlatformTextureSettings(new UnityEditor.TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = 128,
                    format = UnityEditor.TextureImporterFormat.ASTC_8x8,
                });
                importer.SaveAndReimport();
                var disabledChannelMap = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);

                using var sourceMaterial = DisposableObject.New(new Material(shader));
                sourceMaterial.Object.SetFloat("_EnableEmission", 1.0f);
                sourceMaterial.Object.SetTexture("_EmissionMap", null);
                sourceMaterial.Object.SetTexture("_EmissionMask", null);
                sourceMaterial.Object.SetFloat("_EnableEmission1", 0.0f);
                sourceMaterial.Object.SetTexture("_EmissionMap1", disabledChannelMap);
                sourceMaterial.Object.SetFloat("_EnableEmission2", 0.0f);
                sourceMaterial.Object.SetFloat("_EnableEmission3", 0.0f);

                var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
                Assert.IsNull(((IEmissionSource)poiMat).GetEmissionMapPlatformOverride(), "The override of a disabled channel should not be used.");

                sourceMaterial.Object.SetFloat("_EnableEmission1", 1.0f);
                Assert.AreEqual(128, ((IEmissionSource)poiMat).GetEmissionMapPlatformOverride()?.MaxTextureSize, "The override of an enabled channel should be used.");
            }
            finally
            {
                UnityEditor.AssetDatabase.DeleteAsset(folder);
            }
        }

        /// <summary>
        /// Ensure non-bake conversion copies normal map when set.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_NormalMap_CopiedWhenSet()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var normalMap = DisposableObject.New(new Texture2D(4, 4, TextureFormat.RGBA32, false));
            sourceMaterial.Object.SetTexture("_BumpMap", normalMap.Object);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(wrapper.UseNormalMap, "UseNormalMap should be true when source normal map exists.");
            Assert.AreEqual(normalMap.Object, wrapper.NormalMap, "Normal map texture should be copied.");
        }

        /// <summary>
        /// Ensure rim slot 1 is used when slot 0 is disabled but slot 1 is enabled.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_RimSlot1Only_Used()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_EnableRimLighting", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableRim2Lighting", 1.0f);
            sourceMaterial.Object.SetFloat("_Rim2Style", 0.0f); // Poiyomi style
            sourceMaterial.Object.SetColor("_Rim2LightColor", Color.red);
            sourceMaterial.Object.SetFloat("_Rim2Strength", 10.0f); // -> intensity 10/20 = 0.5
            sourceMaterial.Object.SetFloat("_Rim2Width", 0.6f); // -> range 0.6

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(wrapper.UseRimLighting, "Rim lighting should be enabled from slot 1.");
            Assert.AreEqual(0.6f, wrapper.RimRange, 0.01f, "Rim range should come from slot 1 width.");
            Assert.AreEqual(0.5f, wrapper.RimIntensity, 0.01f, "Rim intensity should come from slot 1 strength.");
            Assert.AreEqual(1.0f, wrapper.RimColor.r, 0.05f, "Rim color R should come from slot 1.");
            Assert.AreEqual(0.0f, wrapper.RimColor.g, 0.05f, "Rim color G should come from slot 1.");
            Assert.AreEqual(0.0f, wrapper.RimColor.b, 0.05f, "Rim color B should come from slot 1.");
        }

        /// <summary>
        /// Ensure rim lighting is disabled when both slots are off.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_RimBothDisabled_NotUsed()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_EnableRimLighting", 0.0f);
            sourceMaterial.Object.SetFloat("_EnableRim2Lighting", 0.0f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsFalse(wrapper.UseRimLighting, "Rim lighting should be disabled when both slots are off.");
        }

        /// <summary>
        /// Ensure matcap slot 1 is used when slot 0 is disabled but slot 1 is enabled.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_MatcapSlot1Only_Used()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            using var matcapTex = DisposableObject.New(CreateSolidTexture(Color.white));
            sourceMaterial.Object.SetFloat("_MatcapEnable", 0.0f);
            sourceMaterial.Object.SetFloat("_Matcap2Enable", 1.0f);
            sourceMaterial.Object.SetTexture("_Matcap2", matcapTex.Object);
            sourceMaterial.Object.SetFloat("_Matcap2Intensity", 2.5f);
            sourceMaterial.Object.SetFloat("_Matcap2Replace", 0.5f);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(wrapper.UseMatcap, "Matcap should be enabled from slot 1.");
            Assert.AreEqual(matcapTex.Object, wrapper.Matcap, "Matcap texture should come from slot 1.");
            Assert.AreEqual(0.5f, wrapper.MatcapStrength, 0.01f, "Matcap strength should come from slot 1 blending.");
        }

        /// <summary>
        /// Ensure Stylized Reflections (lilToon mode) takes priority over Mochie BRDF.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_StylizedReflections_PriorityOverMochie()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));

            // Enable both Mochie BRDF and Stylized Reflections; stylized should win.
            sourceMaterial.Object.SetFloat("_MochieBRDF", 1.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMultiplier", 0.1f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMultiplier", 0.2f);

            sourceMaterial.Object.SetFloat("_StylizedSpecular", 1.0f);
            sourceMaterial.Object.SetFloat("_StylizedReflectionMode", 1.0f); // lilToon
            sourceMaterial.Object.SetFloat("_Metallic", 0.7f);
            sourceMaterial.Object.SetFloat("_Smoothness", 0.3f);
            sourceMaterial.Object.SetFloat("_Reflectance", 0.3f);
            sourceMaterial.Object.SetFloat("_SpecularToon", 0.0f); // Realistic

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(wrapper.UseSpecular, "Specular should be enabled.");
            Assert.AreEqual(Mathf.Pow(0.7f, 2.2f), wrapper.MetallicStrength, 0.01f, "Metallic should come from Stylized (lilToon) as a linear value, not Mochie.");
            Assert.AreEqual(0.3f, wrapper.GlossStrength, 0.01f, "Gloss should come from Stylized (lilToon), not Mochie.");
            Assert.AreEqual(Mathf.Sqrt(Mathf.Pow(0.3f, 2.2f) / 0.16f), wrapper.Reflectance, 0.01f, "Reflectance should come from Stylized (lilToon) with the same f0.");
        }

        /// <summary>
        /// Ensure Stylized Reflections UnityChan mode maps to approximate ToonStandard specular.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_NonBake_StylizedReflections_UnityChanMode()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var shader = Shader.Find(PoiyomiShaderName);
            Assert.NotNull(shader, $"{PoiyomiShaderName} shader not found.");

            using var sourceMaterial = DisposableObject.New(new Material(shader));
            sourceMaterial.Object.SetFloat("_StylizedSpecular", 1.0f);
            sourceMaterial.Object.SetFloat("_StylizedReflectionMode", 0.0f); // UnityChan
            sourceMaterial.Object.SetFloat("_StylizedSpecularStrength", 0.8f); // -> reflectance 0.8
            sourceMaterial.Object.SetFloat("_HighColor_Power", 0.25f); // -> gloss 1 - 0.25 = 0.75
            sourceMaterial.Object.SetFloat("_StylizedSpecularFeather", 0.2f); // -> sharpness 1 - 0.2 = 0.8

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(poiMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var wrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(wrapper.UseSpecular, "Specular should be enabled from Stylized Reflections.");
            Assert.AreEqual(0.0f, wrapper.MetallicStrength, 0.01f, "UnityChan mode has no metallic.");
            Assert.AreEqual(0.75f, wrapper.GlossStrength, 0.01f, "Gloss should approximate from highlight size.");
            Assert.AreEqual(0.8f, wrapper.Sharpness, 0.01f, "Sharpness should come from feather.");
            Assert.AreEqual(0.8f, wrapper.Reflectance, 0.01f, "Reflectance should come from stylized strength.");
        }

        /// <summary>
        /// Ensure Mochie channel 4 ("White") is treated as no map.
        /// </summary>
        /// <param name="bake">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ConvertToToonStandard_MochieWhiteChannel_NoMap(bool bake)
        {
            if (!IsPoiyomiTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find(PoiyomiShaderName)));
            using var maps = DisposableObject.New(CreateSolidTexture(new Color(0.25f, 0.5f, 0.0f, 0.0f)));
            sourceMaterial.Object.SetFloat("_MochieBRDF", 1.0f);
            sourceMaterial.Object.SetTexture("_MochieMetallicMaps", maps.Object);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapsMetallicChannel", 4.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapsRoughnessChannel", 4.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapsReflectionMaskChannel", 4.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMultiplier", 0.6f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMultiplier", 0.4f);

            using var resultMaterial = DisposableObject.New(GenerateSpecularMaterial(sourceMaterial.Object, bake));
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.IsTrue(wrapper.UseSpecular, "Specular should be enabled.");
            Assert.IsNull(wrapper.MetallicMap, "Channel 4 (White) should not use the metallic map.");
            Assert.IsNull(wrapper.GlossMap, "Channel 4 (White) should not use the smoothness map.");
            Assert.AreEqual(0.6f, wrapper.MetallicStrength, 0.001f, "Metallic should be the multiplier.");
            Assert.AreEqual(0.4f, wrapper.GlossStrength, 0.001f, "Gloss should be the multiplier.");
        }

        /// <summary>
        /// Ensure inverted Mochie maps are baked as 1 - multiplier * map with strength 1.
        /// </summary>
        [Test]
        public void GenerateMaps_MochieInvertedMaps_BakesInvertedProduct()
        {
            if (!IsPoiyomiTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find(PoiyomiShaderName)));
            using var maps = DisposableObject.New(CreateSolidTexture(new Color(0.25f, 0.5f, 1.0f, 0.0f)));
            sourceMaterial.Object.SetFloat("_MochieBRDF", 1.0f);
            sourceMaterial.Object.SetTexture("_MochieMetallicMaps", maps.Object);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapsMetallicChannel", 0.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapsRoughnessChannel", 1.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMultiplier", 0.6f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMultiplier", 0.4f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapInvert", 1.0f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMapInvert", 1.0f);

            var settings = new ToonStandardConvertSettings();
            var mapping = new PoiyomiToonStandardMapping(new PoiyomiMaterial(sourceMaterial.Object), settings, null);
            Assert.AreEqual(1.0f, mapping.GetMetallicStrength(), 0.001f, "Inverted metallic map should be baked with strength 1.");
            Assert.AreEqual(1.0f, mapping.GetGlossStrength(), 0.001f, "Inverted smoothness map should be baked with strength 1.");

            Texture2D metallic = null;
            mapping.GenerateMetallicMap((t) => metallic = t).WaitForCompletion();
            using var metallicMap = DisposableObject.New(metallic);
            Assert.AreEqual(1.0f - (0.6f * 0.25f), SampleCenterPixel(metallic).r, 0.02f, "Metallic map should be 1 - multiplier * map.");

            Texture2D gloss = null;
            mapping.GenerateGlossMap((t) => gloss = t).WaitForCompletion();
            using var glossMap = DisposableObject.New(gloss);
            Assert.AreEqual(1.0f - (0.4f * 0.5f), SampleCenterPixel(gloss).a, 0.02f, "Smoothness map should be 1 - multiplier * map.");
        }

        /// <summary>
        /// Ensure inverted Mochie values without a map are converted to 1 - multiplier.
        /// </summary>
        /// <param name="bake">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ConvertToToonStandard_MochieInvertedWithoutMap_UsesInvertedMultiplier(bool bake)
        {
            if (!IsPoiyomiTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find(PoiyomiShaderName)));
            sourceMaterial.Object.SetFloat("_MochieBRDF", 1.0f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMultiplier", 0.6f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMultiplier", 0.4f);
            sourceMaterial.Object.SetFloat("_MochieMetallicMapInvert", 1.0f);
            sourceMaterial.Object.SetFloat("_MochieRoughnessMapInvert", 1.0f);

            using var resultMaterial = DisposableObject.New(GenerateSpecularMaterial(sourceMaterial.Object, bake));
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.IsTrue(wrapper.UseSpecular, "Specular should be enabled.");
            Assert.AreEqual(0.4f, wrapper.MetallicStrength, 0.001f, "Inverted metallic should be 1 - multiplier.");
            Assert.AreEqual(0.6f, wrapper.GlossStrength, 0.001f, "Inverted smoothness should be 1 - multiplier.");
        }

        /// <summary>
        /// Ensure occlusion is not used when every AO channel strength is zero, because Poiyomi applies no AO then.
        /// </summary>
        [Test]
        public void OcclusionSource_AllAOStrengthsZero_DoesNotUseOcclusion()
        {
            if (!IsPoiyomiTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find(PoiyomiShaderName)));
            sourceMaterial.Object.SetTexture("_LightingAOMaps", Texture2D.whiteTexture);
            sourceMaterial.Object.SetFloat("_LightDataAOStrengthR", 0.0f);
            sourceMaterial.Object.SetFloat("_LightDataAOStrengthG", 0.0f);
            sourceMaterial.Object.SetFloat("_LightDataAOStrengthB", 0.0f);
            sourceMaterial.Object.SetFloat("_LightDataAOStrengthA", 0.0f);

            var poiMat = new PoiyomiMaterial(sourceMaterial.Object);
            Assert.IsFalse(((IOcclusionSource)poiMat).UseOcclusionMap, "No AO channel has strength, so the AO map should not be used.");

            sourceMaterial.Object.SetFloat("_LightDataAOStrengthG", 0.5f);
            Assert.IsTrue(((IOcclusionSource)poiMat).UseOcclusionMap, "An AO channel with strength should use the AO map.");
            Assert.AreEqual(0.5f, ((IOcclusionSource)poiMat).OcclusionStrength, 0.001f, "Occlusion strength should come from the enabled channel.");
        }

        /// <summary>
        /// Test that the main color is darkened by the min brightness, which Toon Standard adds to the light, so that a fully
        /// lit surface is as bright as in Poiyomi.
        /// </summary>
        /// <param name="sourceMinBrightness">Min brightness of Poiyomi.</param>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [Test]
        public void GenerateMaterial_MinBrightness_DarkensMainColor([Values(0.0f, 0.05f, 0.25f)] float sourceMinBrightness, [Values] bool generateQuestTextures)
        {
            if (!IsPoiyomiTestEnvironmentAvailable())
            {
                return;
            }

            // The main color is baked into the texture when textures are generated.
            using var mainTexture = DisposableObject.New(CreateSolidTexture(Color.white));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find(PoiyomiShaderName)));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.color = MainColor;
            sourceMaterial.Object.SetFloat("_LightingMinLightBrightness", sourceMinBrightness);

            using var resultMaterial = DisposableObject.New(GenerateSpecularMaterial(sourceMaterial.Object, generateQuestTextures));

            // Toon Standard limits the min brightness to 0.1.
            var minBrightness = Mathf.Min(sourceMinBrightness, 0.1f);
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            var original = (generateQuestTextures ? Color.white : MainColor).linear;
            var actual = wrapper.MainColor.linear;
            Assert.AreEqual(minBrightness, wrapper.MinBrightness, 0.001f, "MinBrightness should be the min brightness of Poiyomi.");
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(original[i], actual[i] * (1.0f + minBrightness), 0.001f, "The fully lit main color should be as bright as the original.");
            }
            Assert.AreEqual(1.0f, actual.a, 0.001f, "Alpha should be kept.");
        }

        private static bool IsPoiyomiTestEnvironmentAvailable()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return false;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
            Assert.NotNull(Shader.Find(PoiyomiShaderName), $"{PoiyomiShaderName} shader not found.");
            return true;
        }

        private static Material GenerateSpecularMaterial(Material sourceMaterial, bool generateQuestTextures)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateQuestTextures,
                maxTextureSize = TextureSizeLimit.Max256x256,
                maskMaxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useSpecular = true;

            var generator = new ToonStandardGenerator(settings, null, false);
            Material resultMat = null;
            generator.GenerateMaterial(new PoiyomiMaterial(sourceMaterial), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            return resultMat;
        }

        private static Texture2D CreateSolidTexture(Color color)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            var pixels = new Color[16];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Color SampleCenterPixel(Texture2D texture)
        {
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                readable.Apply(false, false);
                return readable.GetPixel(texture.width / 2, texture.height / 2);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(readable);
            }
        }

        private static Material ConvertWithoutTextureGeneration(Material source)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };
            var generator = new ToonStandardGenerator(settings, null, false);
            Material resultMat = null;
            generator.GenerateMaterial(new PoiyomiMaterial(source), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat = mat; }).WaitForCompletion();
            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            return resultMat;
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.AreEqual(expected.r, actual.r, 0.001f, message + " (R)");
            Assert.AreEqual(expected.g, actual.g, 0.001f, message + " (G)");
            Assert.AreEqual(expected.b, actual.b, 0.001f, message + " (B)");
        }

        private static Material CreateTwoUntexturedEmissionChannels(Shader shader)
        {
            var material = new Material(shader);
            material.mainTexture = null;
            material.SetFloat("_EnableEmission", 1.0f);
            material.SetColor("_EmissionColor", Color.red);
            material.SetFloat("_EmissionStrength", 0.5f);
            material.SetTexture("_EmissionMap", null);
            material.SetTexture("_EmissionMask", null);
            material.SetFloat("_EmissionBaseColorAsMap", 0.0f);
            material.SetFloat("_EnableEmission1", 1.0f);
            material.SetColor("_EmissionColor1", Color.green);
            material.SetFloat("_EmissionStrength1", 1.0f);
            material.SetTexture("_EmissionMap1", null);
            material.SetTexture("_EmissionMask1", null);
            material.SetFloat("_EmissionBaseColorAsMap1", 0.0f);
            material.SetFloat("_EnableEmission2", 0.0f);
            material.SetFloat("_EnableEmission3", 0.0f);
            return material;
        }

        private static Color SamplePixel(Texture2D texture, float u, float v)
        {
            // The baked texture may be non-readable, so read pixels back through a temporary RenderTexture.
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                var readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
                try
                {
                    readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                    readable.Apply(false, false);
                    return readable.GetPixel((int)(texture.width * u), (int)(texture.height * v));
                }
                finally
                {
                    Object.DestroyImmediate(readable);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
