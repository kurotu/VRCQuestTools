// <copyright file="LilToonToonStandardGeneratorTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for main texture UV tiling preservation in ToonStandard conversion.
    /// </summary>
    public class LilToonToonStandardGeneratorTests
    {
        /// <summary>
        /// Test that ToonStandardMaterialWrapper correctly stores and retrieves MainTextureScale.
        /// </summary>
        [Test]
        public void ToonStandardMaterialWrapper_MainTextureScale_RoundTrips()
        {
            var shader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (shader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            using var material = DisposableObject.New(new Material(shader));
            var wrapper = new ToonStandardMaterialWrapper(material.Object);
            var expected = new Vector2(2.5f, 3.0f);
            wrapper.MainTextureScale = expected;
            Assert.AreEqual(expected, wrapper.MainTextureScale);
        }

        /// <summary>
        /// Test that ToonStandardMaterialWrapper correctly stores and retrieves MainTextureOffset.
        /// </summary>
        [Test]
        public void ToonStandardMaterialWrapper_MainTextureOffset_RoundTrips()
        {
            var shader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (shader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            using var material = DisposableObject.New(new Material(shader));
            var wrapper = new ToonStandardMaterialWrapper(material.Object);
            var expected = new Vector2(0.25f, 0.75f);
            wrapper.MainTextureOffset = expected;
            Assert.AreEqual(expected, wrapper.MainTextureOffset);
        }

        /// <summary>
        /// Test that ToonStandardMaterialWrapper defaults to identity scale and zero offset.
        /// </summary>
        [Test]
        public void ToonStandardMaterialWrapper_MainTextureST_DefaultValues()
        {
            var shader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (shader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            using var material = DisposableObject.New(new Material(shader));
            var wrapper = new ToonStandardMaterialWrapper(material.Object);
            Assert.AreEqual(Vector2.one, wrapper.MainTextureScale, "Default scale should be (1,1).");
            Assert.AreEqual(Vector2.zero, wrapper.MainTextureOffset, "Default offset should be (0,0).");
        }

        /// <summary>
        /// Test that ConvertToToonStandard preserves main texture UV scale and offset from lilToon material.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_PreservesMainTextureScaleAndOffset()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var toonStandardShader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (toonStandardShader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            var expectedScale = new Vector2(2.0f, 3.0f);
            var expectedOffset = new Vector2(0.5f, 0.25f);
            sourceMaterial.Object.SetTextureScale("_MainTex", expectedScale);
            sourceMaterial.Object.SetTextureOffset("_MainTex", expectedOffset);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(expectedScale, resultWrapper.MainTextureScale, "Main texture scale should be preserved.");
            Assert.AreEqual(expectedOffset, resultWrapper.MainTextureOffset, "Main texture offset should be preserved.");
        }

        /// <summary>
        /// Test that ConvertToToonStandard preserves default (identity) UV when not modified.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_PreservesDefaultUV()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var toonStandardShader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (toonStandardShader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
            };

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(Vector2.one, resultWrapper.MainTextureScale, "Default scale should be (1,1).");
            Assert.AreEqual(Vector2.zero, resultWrapper.MainTextureOffset, "Default offset should be (0,0).");
        }

        /// <summary>
        /// Test that GenerateMaterial with texture baking preserves main texture UV scale and offset.
        /// </summary>
        [Test]
        public void GenerateMaterial_WithBake_PreservesMainTextureST()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var toonStandardShader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (toonStandardShader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            using var dummyTexture = DisposableObject.New(new Texture2D(4, 4));
            var expectedScale = new Vector2(2.0f, 3.0f);
            var expectedOffset = new Vector2(0.5f, 0.25f);
            sourceMaterial.Object.mainTexture = dummyTexture.Object;
            sourceMaterial.Object.SetTextureScale("_MainTex", expectedScale);
            sourceMaterial.Object.SetTextureOffset("_MainTex", expectedOffset);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
            };
            settings.SetAllFeatures(false);

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMainTex = DisposableObject.New(resultMat != null ? resultMat.mainTexture : null);
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(expectedScale, resultWrapper.MainTextureScale, "Main texture scale should be preserved after baking.");
            Assert.AreEqual(expectedOffset, resultWrapper.MainTextureOffset, "Main texture offset should be preserved after baking.");
        }

        /// <summary>
        /// Test that LilToonMaterial correctly reads MainTextureScale and MainTextureOffset.
        /// </summary>
        [Test]
        public void LilToonMaterial_MainTextureST_ReadsCorrectly()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            var expectedScale = new Vector2(4.0f, 5.0f);
            var expectedOffset = new Vector2(-0.5f, 1.5f);
            sourceMaterial.Object.SetTextureScale("_MainTex", expectedScale);
            sourceMaterial.Object.SetTextureOffset("_MainTex", expectedOffset);

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            Assert.AreEqual(expectedScale, lilMat.MainTextureScale, "LilToonMaterial should read correct scale.");
            Assert.AreEqual(expectedOffset, lilMat.MainTextureOffset, "LilToonMaterial should read correct offset.");
        }

        /// <summary>
        /// Test that LilToonMaterial correctly reads EmissionMapTextureScale and EmissionMapTextureOffset.
        /// </summary>
        [Test]
        public void LilToonMaterial_EmissionMapST_ReadsCorrectly()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            var expectedScale = new Vector2(3.0f, 4.0f);
            var expectedOffset = new Vector2(0.1f, 0.2f);
            sourceMaterial.Object.SetTextureScale("_EmissionMap", expectedScale);
            sourceMaterial.Object.SetTextureOffset("_EmissionMap", expectedOffset);

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            Assert.AreEqual(expectedScale, lilMat.EmissionMapTextureScale, "LilToonMaterial should read correct emission scale.");
            Assert.AreEqual(expectedOffset, lilMat.EmissionMapTextureOffset, "LilToonMaterial should read correct emission offset.");
        }

        /// <summary>
        /// Test that ToonStandardMaterialWrapper correctly stores and retrieves EmissionMapTextureScale and EmissionMapTextureOffset.
        /// </summary>
        [Test]
        public void ToonStandardMaterialWrapper_EmissionMapST_RoundTrips()
        {
            var shader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (shader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            using var material = DisposableObject.New(new Material(shader));
            var wrapper = new ToonStandardMaterialWrapper(material.Object);
            var expectedScale = new Vector2(2.0f, 3.0f);
            var expectedOffset = new Vector2(0.1f, 0.5f);
            wrapper.EmissionMapTextureScale = expectedScale;
            wrapper.EmissionMapTextureOffset = expectedOffset;
            Assert.AreEqual(expectedScale, wrapper.EmissionMapTextureScale, "Emission map scale should round-trip.");
            Assert.AreEqual(expectedOffset, wrapper.EmissionMapTextureOffset, "Emission map offset should round-trip.");
        }

        /// <summary>
        /// Test that ConvertToToonStandard preserves emission map UV scale and offset when main and emission have different UV tiling.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_PreservesEmissionMapST_WhenDifferentFromMainUV()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var toonStandardShader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (toonStandardShader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));

            // Set main texture UV tiling different from emission UV tiling
            var mainScale = new Vector2(2.0f, 2.0f);
            var mainOffset = new Vector2(0.0f, 0.0f);
            sourceMaterial.Object.SetTextureScale("_MainTex", mainScale);
            sourceMaterial.Object.SetTextureOffset("_MainTex", mainOffset);

            var emissionScale = new Vector2(3.0f, 4.0f);
            var emissionOffset = new Vector2(0.1f, 0.2f);
            sourceMaterial.Object.SetTextureScale("_EmissionMap", emissionScale);
            sourceMaterial.Object.SetTextureOffset("_EmissionMap", emissionOffset);
            sourceMaterial.Object.SetFloat("_UseEmission", 1);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = false,
                useEmission = true,
            };

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.AreEqual(mainScale, resultWrapper.MainTextureScale, "Main texture scale should be preserved.");
            Assert.AreEqual(mainOffset, resultWrapper.MainTextureOffset, "Main texture offset should be preserved.");
            Assert.AreEqual(emissionScale, resultWrapper.EmissionMapTextureScale, "Emission map scale should be preserved independently.");
            Assert.AreEqual(emissionOffset, resultWrapper.EmissionMapTextureOffset, "Emission map offset should be preserved independently.");
        }

        /// <summary>
        /// Test that LilToonMaterial.GenerateAlbedo does NOT bake UV tiling into the output texture.
        /// The ltsother_baker shader operates in UV space (0-1) and ignores _MainTex_ST by design.
        /// UV tiling is a real-time rendering concept; for ToonStandard it is preserved on the output
        /// material via GetMainTextureST(), not baked into the texture pixels.
        /// </summary>
        [Test]
        public void LilToonMaterial_GenerateAlbedo_MainUVTilingDoesNotAffectBakedOutput()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            // Use an AssetDatabase asset texture so that DestroyNonAssetTexture inside
            // MainBake creates a fresh uncompressed copy each time without destroying the
            // original, allowing both bake calls to use the same source texture.
            var mainTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(TestUtils.TexturesFolder + "/albedo_1024px_png.png");
            if (mainTexture == null)
            {
                Assert.Ignore("albedo_1024px_png.png fixture not found.");
                return;
            }

            var settings = new ToonLitConvertSettings
            {
                mainTextureBrightness = 1.0f,
            };

            using var mat11 = DisposableObject.New(new Material(lilToonShader));
            using var mat22 = DisposableObject.New(new Material(lilToonShader));
            mat11.Object.mainTexture = mainTexture;
            mat11.Object.SetTextureScale("_MainTex", Vector2.one);
            mat11.Object.SetTextureOffset("_MainTex", Vector2.zero);

            mat22.Object.mainTexture = mainTexture;
            mat22.Object.SetTextureScale("_MainTex", new Vector2(2f, 2f));
            mat22.Object.SetTextureOffset("_MainTex", Vector2.zero);

            Texture2D result11 = null;
            new LilToonMaterial(mat11.Object).GenerateAlbedo(AlbedoBakeRequest.FromToonLitSettings(settings), (t) => { result11 = t; }).WaitForCompletion();
            using var result11Disposable = DisposableObject.New(result11);

            Texture2D result22 = null;
            new LilToonMaterial(mat22.Object).GenerateAlbedo(AlbedoBakeRequest.FromToonLitSettings(settings), (t) => { result22 = t; }).WaitForCompletion();
            using var result22Disposable = DisposableObject.New(result22);

            Assert.IsNotNull(result11, "result for scale (1,1) should not be null.");
            Assert.IsNotNull(result22, "result for scale (2,2) should not be null.");

            var diff = TestUtils.MaxDifference(result11, result22);
            Assert.Less(diff, 0.01f, "UV tiling should NOT affect the baked texture content. The ltsother_baker shader ignores _MainTex_ST by design and operates in UV space (0-1).");
        }

        /// <summary>
        /// Test that the ToonStandard bake path (GenerateMainTexture) does NOT bake UV tiling
        /// into the texture, preventing double-tiling. UV tiling is applied separately to the
        /// output material via GetMainTextureST(). Two materials with different UV tiling should
        /// produce baked textures with the same pixel content.
        /// </summary>
        [Test]
        public void GenerateMaterial_WithBake_ToonStandardBakesTextureWithoutUVTiling()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var toonStandardShader = Shader.Find("VRChat/Mobile/Toon Standard");
            if (toonStandardShader == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            // Use an AssetDatabase asset texture so that DestroyNonAssetTexture inside
            // MainBake creates a fresh uncompressed copy each time without destroying the
            // original, allowing both bake calls to use the same source texture.
            var mainTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(TestUtils.TexturesFolder + "/albedo_1024px_png.png");
            if (mainTexture == null)
            {
                Assert.Ignore("albedo_1024px_png.png fixture not found.");
                return;
            }

            using var mat11 = DisposableObject.New(new Material(lilToonShader));
            using var mat22 = DisposableObject.New(new Material(lilToonShader));
            mat11.Object.mainTexture = mainTexture;
            mat11.Object.SetTextureScale("_MainTex", Vector2.one);
            mat11.Object.SetTextureOffset("_MainTex", Vector2.zero);

            mat22.Object.mainTexture = mainTexture;
            mat22.Object.SetTextureScale("_MainTex", new Vector2(2f, 2f));
            mat22.Object.SetTextureOffset("_MainTex", Vector2.zero);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
            };
            settings.SetAllFeatures(false);

            var lilMat11 = new LilToonMaterial(mat11.Object);
            var gen11 = new ToonStandardGenerator(settings, null, false);
            var lilMat22 = new LilToonMaterial(mat22.Object);
            var gen22 = new ToonStandardGenerator(settings, null, false);

            Material resultMat11 = null;
            gen11.GenerateMaterial(lilMat11, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat11 = mat; }).WaitForCompletion();
            using var result11Tex = DisposableObject.New(resultMat11 != null ? resultMat11.mainTexture : null);
            using var result11 = DisposableObject.New(resultMat11);

            Material resultMat22 = null;
            gen22.GenerateMaterial(lilMat22, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) => { resultMat22 = mat; }).WaitForCompletion();
            using var result22Tex = DisposableObject.New(resultMat22 != null ? resultMat22.mainTexture : null);
            using var result22 = DisposableObject.New(resultMat22);

            Assert.IsNotNull(resultMat11, "ToonStandard result for scale (1,1) should not be null.");
            Assert.IsNotNull(resultMat22, "ToonStandard result for scale (2,2) should not be null.");

            var wrapper11 = new ToonStandardMaterialWrapper(resultMat11);
            var wrapper22 = new ToonStandardMaterialWrapper(resultMat22);

            Assert.AreEqual(Vector2.one, wrapper11.MainTextureScale, "Scale (1,1) source should produce (1,1) on output material.");
            Assert.AreEqual(new Vector2(2f, 2f), wrapper22.MainTextureScale, "Scale (2,2) source should produce (2,2) on output material.");

            var bakedTex11 = resultMat11.mainTexture as Texture2D;
            var bakedTex22 = resultMat22.mainTexture as Texture2D;

            if (bakedTex11 != null && bakedTex22 != null)
            {
                var diff = TestUtils.MaxDifference(bakedTex11, bakedTex22);
                Assert.Less(diff, 0.01f, "Baked textures should be nearly identical: UV tiling must not be baked into the texture to avoid double-tiling.");
            }
            else
            {
                Assert.Ignore("Baked textures are not available as Texture2D for comparison (may be RenderTexture on this platform).");
            }
        }

        /// <summary>
        /// Test that ConvertToToonStandard uses the main texture tiling for the occlusion map, because lilToon samples
        /// _ShadowBorderMask on the main texture UV without its own tiling.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_OcclusionMapUsesMainTextureST()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap());
            var mainScale = new Vector2(2.0f, 3.0f);
            var mainOffset = new Vector2(0.5f, 0.25f);
            sourceMaterial.Object.SetTextureScale("_MainTex", mainScale);
            sourceMaterial.Object.SetTextureOffset("_MainTex", mainOffset);

            // lilToon ignores the tiling of _ShadowBorderMask.
            sourceMaterial.Object.SetTextureScale("_ShadowBorderMask", new Vector2(3.0f, 2.0f));
            sourceMaterial.Object.SetTextureOffset("_ShadowBorderMask", new Vector2(0.1f, 0.3f));

            var resultMat = GenerateMaterial(sourceMaterial.Object, false);
            using var resultMaterial = DisposableObject.New(resultMat);

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(resultWrapper.UseOcclusion, "UseOcclusion should be enabled.");
            AssertVector2(mainScale, resultWrapper.OcclusionMapTextureScale, "Occlusion map texture scale should be the main texture scale.");
            AssertVector2(mainOffset, resultWrapper.OcclusionMapTextureOffset, "Occlusion map texture offset should be the main texture offset.");
        }

        /// <summary>
        /// Test that the tiling of textures which lilToon samples on the main texture UV is composed with the main texture tiling,
        /// because Toon Standard samples every texture on mesh UV0.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_ComposesSecondaryTextureTilingWithMainTextureST(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap());
            var material = sourceMaterial.Object;
            material.SetTextureScale("_MainTex", new Vector2(2.0f, 3.0f));
            material.SetTextureOffset("_MainTex", new Vector2(0.25f, 0.5f));

            material.SetFloat("_UseBumpMap", 1);
            material.SetTexture("_BumpMap", Texture2D.normalTexture);
            material.SetTextureScale("_BumpMap", new Vector2(2.0f, 2.0f));
            material.SetTextureOffset("_BumpMap", new Vector2(0.1f, 0.2f));

            material.SetFloat("_UseReflection", 1);
            material.SetTexture("_MetallicGlossMap", Texture2D.whiteTexture);
            material.SetTextureScale("_MetallicGlossMap", new Vector2(1.0f, 2.0f));
            material.SetTextureOffset("_MetallicGlossMap", new Vector2(0.0f, 0.5f));
            material.SetTexture("_SmoothnessTex", Texture2D.whiteTexture);
            material.SetTextureScale("_SmoothnessTex", new Vector2(0.5f, 1.0f));

            material.SetFloat("_UseMatCap", 1);
            material.SetTexture("_MatCapTex", Texture2D.whiteTexture);
            material.SetTexture("_MatCapBlendMask", Texture2D.whiteTexture);
            material.SetTextureScale("_MatCapBlendMask", new Vector2(3.0f, 1.0f));

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateQuestTextures,
                maxTextureSize = TextureSizeLimit.Max256x256,
                maskMaxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useNormalMap = true;
            settings.useOcclusion = true;
            settings.useSpecular = true;
            settings.useMatcap = true;

            var generator = new ToonStandardGenerator(settings, null, false);
            Material resultMat = null;
            generator.GenerateMaterial(new LilToonMaterial(material), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            using var resultMaterial = DisposableObject.New(resultMat);

            // (uv0 * mainScale + mainOffset) * scale + offset = uv0 * (mainScale * scale) + (mainOffset * scale + offset).
            var result = new ToonStandardMaterialWrapper(resultMat);
            AssertVector2(new Vector2(4.0f, 6.0f), result.NormalMapTextureScale, "Normal map scale.");
            AssertVector2(new Vector2(0.6f, 1.2f), result.NormalMapTextureOffset, "Normal map offset.");
            AssertVector2(new Vector2(2.0f, 3.0f), result.OcclusionMapTextureScale, "Occlusion map scale.");
            AssertVector2(new Vector2(0.25f, 0.5f), result.OcclusionMapTextureOffset, "Occlusion map offset.");
            AssertVector2(new Vector2(2.0f, 6.0f), result.MetallicMapTextureScale, "Metallic map scale.");
            AssertVector2(new Vector2(0.25f, 1.5f), result.MetallicMapTextureOffset, "Metallic map offset.");
            AssertVector2(new Vector2(1.0f, 3.0f), result.GlossMapTextureScale, "Gloss map scale.");
            AssertVector2(new Vector2(0.125f, 0.5f), result.GlossMapTextureOffset, "Gloss map offset.");
            AssertVector2(new Vector2(6.0f, 3.0f), result.MatcapMaskTextureScale, "Matcap mask scale.");
            AssertVector2(new Vector2(0.75f, 0.5f), result.MatcapMaskTextureOffset, "Matcap mask offset.");
        }

        /// <summary>
        /// Test that NoLimit for both maxTextureSize and maskMaxTextureSize does not produce zero-sized packed mask.
        /// </summary>
        [Test]
        public void GenerateMaterial_WithNoLimitMaskSizes_DoesNotCreateZeroSizedMaskTexture()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return;
            }

            var lilToonShader = Shader.Find("lilToon");
            if (lilToonShader == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(lilToonShader));
            using var mainTexture = DisposableObject.New(new Texture2D(64, 64));
            using var occlusionMask = DisposableObject.New(new Texture2D(32, 32));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.SetFloat("_UseShadow", 1);
            sourceMaterial.Object.SetTexture("_ShadowBorderMask", occlusionMask.Object);

            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = true,
                maxTextureSize = TextureSizeLimit.NoLimit,
                maskMaxTextureSize = TextureSizeLimit.NoLimit,
                useOcclusion = true,
            };
            settings.SetAllFeatures(false);
            settings.useOcclusion = true;

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(resultWrapper.UseOcclusion, "UseOcclusion should be enabled.");
            Assert.IsNotNull(resultWrapper.OcclusionMap, "Occlusion map should be generated.");

            if (resultWrapper.OcclusionMap is Texture2D texture2D)
            {
                Assert.Greater(texture2D.width, 0, "Generated occlusion texture width should be greater than zero.");
                Assert.Greater(texture2D.height, 0, "Generated occlusion texture height should be greater than zero.");
            }
        }

        /// <summary>
        /// Test that the brightness of lilToon's shadow color is baked into the occlusion map, and that the strength for the original
        /// AO map is close to it without texture generation.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [Test]
        public void GenerateMaterial_OcclusionMatchesShadowColor([Values] bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var shadowColor = new Color(0.5f, 0.5f, 0.5f, 1.0f);
            var brightness = Utils.ColorUtility.GetRec709Grayscale(shadowColor.linear);
            var clear = new Color(0, 0, 0, 0);

            Assert.AreEqual(brightness, GetOcclusion(generateQuestTextures, 0.0f, shadowColor, clear), 0.02f, "Black should be the shadow color.");
            Assert.AreEqual(1.0f, GetOcclusion(generateQuestTextures, 1.0f, shadowColor, clear), 0.01f, "White should not be darkened.");
            foreach (var strength in new[] { 0.0f, 0.5f })
            {
                Assert.AreEqual(
                    Mathf.Lerp(1.0f, brightness, strength),
                    GetOcclusion(generateQuestTextures, 0.0f, shadowColor, clear, material => material.SetFloat("_ShadowStrength", strength)),
                    0.02f,
                    $"Occlusion with shadow strength {strength}.");
            }
        }

        /// <summary>
        /// Test that the 1st and 2nd shadow colors are used for the AO values with which lilToon shows them, as the AO map moves
        /// the borders of shadows.
        /// </summary>
        /// <param name="shadowColor">Gray value of the 1st shadow color.</param>
        /// <param name="shadow2ndColor">Gray value of the 2nd shadow color.</param>
        [TestCase(0.3f, 0.7f)]
        [TestCase(0.7f, 0.3f)]
        public void GenerateMaterial_OcclusionFollowsShadowBorders(float shadowColor, float shadow2ndColor)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var color1 = new Color(shadowColor, shadowColor, shadowColor, 1.0f);
            var color2 = new Color(shadow2ndColor, shadow2ndColor, shadow2ndColor, 1.0f);

            // The 1st border is at 0.5 and the 2nd border is at 0.15.
            Assert.AreEqual(color2.linear.r, GetOcclusion(true, 0.0f, color1, color2), 0.03f, "Black should be the 2nd shadow color.");
            Assert.AreEqual(color1.linear.r, GetOcclusion(true, 0.42f, color1, color2), 0.03f, "Gray between borders should be the 1st shadow color.");
            Assert.AreEqual(1.0f, GetOcclusion(true, 1.0f, color1, color2), 0.01f, "White should not be darkened.");
        }

        /// <summary>
        /// Test that a white AO map does not darken the material even when the shadow covers the whole surface and is almost black.
        /// </summary>
        /// <param name="contrast">Contrast of shadows.</param>
        [TestCase(0.999f)]
        [TestCase(1.0f)]
        public void GenerateMaterial_WhiteAOMapIsNeutralWithBlackShadow(float contrast)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var occlusion = GetOcclusion(true, 1.0f, new Color(0.5f, 0.5f, 0.5f, 1.0f), new Color(0, 0, 0, 0), material =>
            {
                material.SetFloat("_ShadowBorder", 1.0f);
                material.SetFloat("_ShadowBlur", 0.0f);
                material.SetFloat("_ShadowMainStrength", contrast);
            });
            Assert.AreEqual(1.0f, occlusion, 0.01f);
        }

        /// <summary>
        /// Test that the strength for the original AO map is fitted to its pixels, not to its mipmaps in which fine patterns are gray.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_OcclusionStrengthUsesOriginalPixels()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            const int size = 256;
            using var aoMap = DisposableObject.New(new Texture2D(size, size, TextureFormat.RGBA32, true, true));

            // Anisotropic filtering of software renderers blurs textures even when they are not scaled.
            aoMap.Object.anisoLevel = 0;
            aoMap.Object.SetPixels(Enumerable.Range(0, size * size).Select(i => ((i % size) + (i / size)) % 2 == 0 ? Color.black : Color.white).ToArray());
            aoMap.Object.Apply();

            var shadowColor = new Color(0.7f, 0.7f, 0.7f, 1.0f);
            using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap(aoMap.Object));
            sourceMaterial.Object.SetColor("_ShadowColor", shadowColor);
            sourceMaterial.Object.SetColor("_Shadow2ndColor", new Color(0, 0, 0, 0));
            sourceMaterial.Object.SetColor("_Shadow3rdColor", new Color(0, 0, 0, 0));
            sourceMaterial.Object.SetColor("_ShadowBorderColor", Color.black);

            using var resultMaterial = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, false));
            Assert.AreEqual(1.0f - shadowColor.linear.r, new ToonStandardMaterialWrapper(resultMaterial.Object).OcclusionStrength, 0.02f);
        }

        /// <summary>
        /// Test that the contrast of lilToon shadows darkens the shadow ramp and the occlusion, and tints shadows with the main color.
        /// </summary>
        [Test]
        public void GenerateMaterial_ShadowContrastTintsShadows()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var shadowColor = new Color(0.7f, 0.7f, 0.7f, 1.0f);
            var clear = new Color(0, 0, 0, 0);
            foreach (var contrast in new[] { 0.0f, 0.5f, 1.0f })
            {
                using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap());
                sourceMaterial.Object.SetColor("_ShadowColor", shadowColor);
                sourceMaterial.Object.SetColor("_Shadow2ndColor", clear);
                sourceMaterial.Object.SetColor("_Shadow3rdColor", clear);
                sourceMaterial.Object.SetFloat("_ShadowMainStrength", contrast);

                using var resultMaterial = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, true));
                var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
                var darkest = shadowColor.linear.r * (1.0f - contrast);

                // The ramp is an sRGB texture.
                Assert.AreEqual(darkest, SamplePixel((Texture2D)wrapper.ShadowRamp, 0.0f, 0.5f).r, 0.02f, $"Shadow ramp with contrast {contrast}.");
                Assert.AreEqual(darkest, GetOcclusion(true, 0.0f, shadowColor, clear, material => material.SetFloat("_ShadowMainStrength", contrast)), 0.03f, $"Occlusion with contrast {contrast}.");

                // The shadow on a white main color keeps its brightness: ramp + (1 - ramp) * tint.
                Assert.AreEqual(shadowColor.linear.r, darkest + ((1.0f - darkest) * wrapper.ShadowTint), 0.001f, $"Shadow tint with contrast {contrast}.");
                Assert.AreEqual(contrast > 0.0f, wrapper.ShadowTint > 0.0f, "Shadows should be tinted only with contrast.");
            }
        }

        /// <summary>
        /// Test that lilToon metallic, which is a gamma property, is converted to the linear Toon Standard metallic strength.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_MetallicStrengthIsLinear(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetFloat("_Metallic", 0.6f);

            var resultMat = GenerateMaterial(sourceMaterial.Object, generateQuestTextures, true);
            using var resultMaterial = DisposableObject.New(resultMat);

            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);
            Assert.IsTrue(resultWrapper.UseSpecular, "UseSpecular should be enabled.");
            Assert.AreEqual(Mathf.GammaToLinearSpace(0.6f), resultWrapper.MetallicStrength, 0.001f, "MetallicStrength should be the linearized lilToon metallic.");
        }

        /// <summary>
        /// Test that the main color is darkened by the min brightness, which Toon Standard adds to the light, so that a fully
        /// lit surface is as bright as in lilToon.
        /// </summary>
        /// <param name="lightMinLimit">Light min limit of lilToon.</param>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [Test]
        public void GenerateMaterial_MinBrightness_DarkensMainColor([Values(0.0f, 0.05f, 0.25f)] float lightMinLimit, [Values] bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            // The main color is baked into the texture when textures are generated.
            var mainColor = new Color(1.0f, 0.8f, 0.5f, 1.0f);
            using var mainTexture = DisposableObject.New(new Texture2D(16, 16));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.color = mainColor;
            sourceMaterial.Object.SetFloat("_LightMinLimit", lightMinLimit);

            using var resultMaterial = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, generateQuestTextures, true));

            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            var original = (generateQuestTextures ? Color.white : mainColor).linear;
            var actual = resultWrapper.MainColor.linear;
            Assert.AreEqual(lightMinLimit, resultWrapper.MinBrightness, 0.001f, "MinBrightness should be the light min limit of lilToon.");
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(original[i], actual[i] * (1.0f + lightMinLimit), 0.001f, "The fully lit main color should be as bright as the original.");
            }
            Assert.AreEqual(1.0f, actual.a, 0.001f, "Alpha should be kept.");
        }

        /// <summary>
        /// Test that the normal map is not used without a texture, even when the normal map is enabled.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_NormalMapEnabledWithoutTexture_DoesNotUseNormalMap(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseBumpMap", 1);
            sourceMaterial.Object.SetTexture("_BumpMap", null);

            var settings = CreateFeatureSettings(generateQuestTextures);
            settings.useNormalMap = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.IsFalse(resultWrapper.UseNormalMap, "UseNormalMap should be disabled without a normal map texture.");
        }

        /// <summary>
        /// Test that the 2nd emission is converted without texture generation when only the 2nd emission is enabled.
        /// </summary>
        [Test]
        public void ConvertToToonStandard_OnlyEmission2nd_UsesEmission2nd()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var emissionMap = DisposableObject.New(new Texture2D(4, 4));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseEmission", 0);
            sourceMaterial.Object.SetFloat("_UseEmission2nd", 1);
            sourceMaterial.Object.SetTexture("_Emission2ndMap", emissionMap.Object);
            sourceMaterial.Object.SetTextureScale("_Emission2ndMap", new Vector2(2.0f, 1.0f));
            sourceMaterial.Object.SetTextureOffset("_Emission2ndMap", new Vector2(0.5f, 0.0f));
            var emission2ndColor = new Color(0.2f, 0.4f, 1.0f, 1.0f);
            sourceMaterial.Object.SetColor("_Emission2ndColor", emission2ndColor);

            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.AreEqual(emissionMap.Object, resultWrapper.EmissionMap, "The 2nd emission map should be used.");
            AssertVector2(new Vector2(2.0f, 1.0f), resultWrapper.EmissionMapTextureScale, "The 2nd emission map scale should be used.");
            AssertVector2(new Vector2(0.5f, 0.0f), resultWrapper.EmissionMapTextureOffset, "The 2nd emission map offset should be used.");
            Assert.AreEqual(emission2ndColor.r, resultWrapper.EmissionColor.linear.r, 0.001f, "The 2nd emission color should be used.");
            Assert.AreEqual(emission2ndColor.g, resultWrapper.EmissionColor.linear.g, 0.001f, "The 2nd emission color should be used.");
            Assert.AreEqual(emission2ndColor.b, resultWrapper.EmissionColor.linear.b, 0.001f, "The 2nd emission color should be used.");
        }

        /// <summary>
        /// Test that rim intensity and matcap strength are the same with and without texture generation.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_RimIntensityAndMatcapStrength_MatchBothPaths(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseRim", 1);
            sourceMaterial.Object.SetColor("_RimColor", new Color(1.0f, 1.0f, 1.0f, 0.5f));
            sourceMaterial.Object.SetFloat("_RimEnableLighting", 0.6f);
            sourceMaterial.Object.SetFloat("_UseMatCap", 1);
            sourceMaterial.Object.SetTexture("_MatCapTex", Texture2D.whiteTexture);
            sourceMaterial.Object.SetColor("_MatCapColor", new Color(1.0f, 1.0f, 1.0f, 0.5f));
            sourceMaterial.Object.SetFloat("_MatCapBlend", 0.8f);

            var settings = CreateFeatureSettings(generateQuestTextures);
            settings.useRimLighting = true;
            settings.useMatcap = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.IsTrue(resultWrapper.UseRimLighting, "Rim lighting should be enabled.");
            Assert.IsTrue(resultWrapper.RimEnvironmental, "Rim environmental should be enabled.");
            Assert.AreEqual(0.5f, resultWrapper.RimIntensity, 0.001f, "Rim intensity should be _RimColor.a.");
            Assert.AreEqual(0.212f, resultWrapper.RimRange, 0.001f, "Rim range should be fitted to the ramp of lilToon.");
            Assert.AreEqual(0.158f, resultWrapper.RimSoftness, 0.001f, "Rim softness should be fitted to the ramp of lilToon.");
            Assert.IsTrue(resultWrapper.UseMatcap, "Matcap should be enabled.");
            Assert.AreEqual(0.8f * 0.5f, resultWrapper.MatcapStrength, 0.001f, "Matcap strength should be _MatCapBlend * _MatCapColor.a.");
        }

        /// <summary>
        /// Test that the rim light is weakened by the average of the rim color texture multiplied by its alpha.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_RimColorTexture_WeakensRim(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var texture = DisposableObject.New(TextureUtility.CreateColorTexture(new Color32(255, 0, 0, 128)));
            texture.Object.Apply();
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseRim", 1);
            sourceMaterial.Object.SetColor("_RimColor", Color.white);
            sourceMaterial.Object.SetTexture("_RimColorTex", texture.Object);

            var settings = CreateFeatureSettings(generateQuestTextures);
            settings.useRimLighting = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.AreEqual(0.5f, resultWrapper.RimIntensity, 0.01f, "Rim intensity should be the average of the texture.");
            Assert.AreEqual(1.0f, resultWrapper.RimColor.r, 0.01f, "Rim color should be tinted by the texture.");
            Assert.AreEqual(0.0f, resultWrapper.RimColor.g, 0.01f, "Rim color should be tinted by the texture.");
            Assert.AreEqual(0.0f, resultWrapper.RimColor.b, 0.01f, "Rim color should be tinted by the texture.");
        }

        /// <summary>
        /// Test that a rim light with the Multiply blend mode is not converted, because Toon Standard can only add the rim.
        /// </summary>
        /// <param name="blendMode">Blend mode (1: Add, 3: Multiply).</param>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        /// <param name="expected">Expected use of the rim.</param>
        [TestCase(1, false, true)]
        [TestCase(1, true, true)]
        [TestCase(3, false, false)]
        [TestCase(3, true, false)]
        public void GenerateMaterial_RimBlendMode_SkipsMultiply(int blendMode, bool generateQuestTextures, bool expected)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseRim", 1);
            sourceMaterial.Object.SetFloat("_RimBlendMode", blendMode);

            var settings = CreateFeatureSettings(generateQuestTextures);
            settings.useRimLighting = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            Assert.AreEqual(expected, new ToonStandardMaterialWrapper(resultMaterial.Object).UseRimLighting);
        }

        /// <summary>
        /// Test that the matcap color is multiplied to the matcap texture without being squared.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="mainStrength">Main color strength.</param>
        /// <param name="attenuation">Expected linear attenuation by the main color strength.</param>
        [TestCase(0, 0.0f, 1.0f)]
        [TestCase(0, 1.0f, 1.0f)]
        [TestCase(1, 0.0f, 1.0f)]
        [TestCase(1, 0.5f, 0.3185f)]
        [TestCase(2, 0.0f, 1.0f)]
        [TestCase(3, 0.0f, 1.0f)]
        [TestCase(3, 1.0f, 1.0f)]
        public void GenerateMaterial_MatcapColor_NotSquared(int blendMode, float mainStrength, float attenuation)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            var color = new Color(1.0f, 0.5f, 0.75f, 1.0f);
            sourceMaterial.Object.SetFloat("_UseMatCap", 1);
            sourceMaterial.Object.SetTexture("_MatCapTex", Texture2D.whiteTexture);
            sourceMaterial.Object.SetColor("_MatCapColor", color);
            sourceMaterial.Object.SetFloat("_MatCapBlendMode", blendMode);
            sourceMaterial.Object.SetFloat("_MatCapMainStrength", mainStrength);

            var settings = CreateFeatureSettings(true);
            settings.useMatcap = true;
            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));

            var matcap = SampleCenterPixel((Texture2D)new ToonStandardMaterialWrapper(resultMaterial.Object).Matcap);
            Assert.AreEqual(color.linear.r * attenuation, matcap.r, 0.02f, "Matcap color (R)");
            Assert.AreEqual(color.linear.g * attenuation, matcap.g, 0.02f, "Matcap color (G)");
            Assert.AreEqual(color.linear.b * attenuation, matcap.b, 0.02f, "Matcap color (B)");
        }

        /// <summary>
        /// Test that the _ShadowAOShift remap is baked into the generated occlusion mask.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_BakesShadowAOShiftIntoOcclusionMask()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var aoMap = DisposableObject.New(new Texture2D(4, 4));
            var pixels = new Color[4 * 4];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color(0.25f, 0.25f, 0.25f, 1.0f);
            }
            aoMap.Object.SetPixels(pixels);
            aoMap.Object.Apply();

            using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap(aoMap.Object));

            // Scale 0 and offset 1 remap every AO value to white regardless of color space conversion.
            sourceMaterial.Object.SetVector("_ShadowAOShift", new Vector4(0.0f, 1.0f, 1.0f, 0.0f));
            sourceMaterial.Object.SetColor("_Shadow2ndColor", new Color(0, 0, 0, 0));
            sourceMaterial.Object.SetColor("_Shadow3rdColor", new Color(0, 0, 0, 0));

            var resultMat = GenerateMaterial(sourceMaterial.Object, true);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.IsTrue(resultWrapper.UseOcclusion, "UseOcclusion should be enabled.");
            var occlusionMap = resultWrapper.OcclusionMap as Texture2D;
            Assert.IsNotNull(occlusionMap, "Occlusion map should be generated as Texture2D.");

            var sample = SampleCenterPixel(occlusionMap);
            Assert.GreaterOrEqual(sample.g, 0.99f, "AO values remapped by _ShadowAOShift should be baked as white.");
        }

        /// <summary>
        /// The toon highlight of lilToon is kept with and without texture generation, also when the reflection color is not white.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [Test]
        public void GenerateMaterial_ToonHighlightIsKept([Values] bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetFloat("_Smoothness", 0.7f);
            sourceMaterial.Object.SetColor("_ReflectionColor", new Color(0.8f, 0.8f, 0.8f, 1.0f));

            var resultMat = GenerateMaterial(sourceMaterial.Object, generateQuestTextures, useSpecular: true);
            using var resultMaterial = DisposableObject.New(resultMat);
            var wrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.IsNull(wrapper.GlossMap, "The color should not lower the gloss, which would erase the highlight.");
            Assert.AreEqual(1.0f, wrapper.Sharpness, 0.001f, "The edge should be sharp.");
            Assert.AreEqual(0.73f, wrapper.Reflectance, 0.02f);
            Assert.AreEqual(0.75f, wrapper.GlossStrength, 0.02f);
        }

        /// <summary>
        /// Test that Metallic/Gloss maps derive their ReflectionColor scalar from the
        /// sRGB-decoded (linear) luminance, not the raw Inspector (gamma) value.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_MetallicAndGlossMapsUseLinearReflectionColorLuminance()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            // Equal RGB components make the expected luminance equal to the (decoded) component value,
            // and alpha != 1 exercises that the alpha multiplier itself is left untouched.
            var reflectionColor = new Color(0.8f, 0.8f, 0.8f, 0.6f);

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetColor("_ReflectionColor", reflectionColor);

            // The toon highlight does not bake the color into the gloss map.
            sourceMaterial.Object.SetFloat("_SpecularToon", 0);

            var resultMat = GenerateMaterial(sourceMaterial.Object, true, useSpecular: true);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.IsTrue(resultWrapper.UseSpecular, "UseSpecular should be enabled.");
            var metallicTex = resultWrapper.MetallicMap as Texture2D;
            var glossTex = resultWrapper.GlossMap as Texture2D;
            Assert.IsNotNull(metallicTex, "Metallic map should be generated as Texture2D.");
            Assert.IsNotNull(glossTex, "Gloss map should be generated as Texture2D.");

            // Correct value: linearize the sRGB Inspector color before taking luminance.
            var expected = Utils.ColorUtility.GetRec709Grayscale(reflectionColor.linear) * reflectionColor.a;

            var metallicSample = SampleCenterPixel(metallicTex);
            var glossSample = SampleCenterPixel(glossTex);
            Assert.AreEqual(expected, metallicSample.r, 0.05f, "Metallic map R should equal linear-space Rec.709 luminance of ReflectionColor.");
            Assert.AreEqual(expected, glossSample.a, 0.05f, "Gloss map A should equal linear-space Rec.709 luminance of ReflectionColor.");

            // Sanity check the fixture actually discriminates linear vs. gamma-space math.
            var naiveGammaSpaceValue = Utils.ColorUtility.GetRec709Grayscale(reflectionColor) * reflectionColor.a;
            Assert.Greater(Mathf.Abs(expected - naiveGammaSpaceValue), 0.1f, "Fixture should meaningfully separate linear vs. gamma-space results.");
        }

        /// <summary>
        /// Test that an untextured emission which multiplies the main color is baked with the albedo's detail, instead of
        /// being converted to the plain emission color.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_UntexturedMainColorEmissionFollowsAlbedo()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var albedo = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/showcase_albedo.png");
            using var sourceMaterial = DisposableObject.New(CreateMainColorEmissionMaterial(albedo));
            var settings = CreateFeatureSettings(true);
            settings.useEmission = true;

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();
            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            var emissionMap = resultWrapper.EmissionMap as Texture2D;
            var mainTexture = resultWrapper.MainTexture as Texture2D;
            Assert.IsNotNull(emissionMap, "The emission should be baked into an emission map.");
            Assert.IsNotNull(mainTexture, "The main texture should be baked.");
            Assert.AreEqual(mainTexture.width, emissionMap.width, "The emission map should have the size of the baked albedo.");
            Assert.AreEqual(mainTexture.height, emissionMap.height, "The emission map should have the size of the baked albedo.");

            // A white emission fully multiplied by the main color glows in the albedo color.
            var emission = SampleCenterPixel(emissionMap);
            var main = SampleCenterPixel(mainTexture);
            Assert.AreEqual(main.r, emission.r, 0.1f, "The emission should follow the albedo (R).");
            Assert.AreEqual(main.g, emission.g, 0.1f, "The emission should follow the albedo (G).");
            Assert.AreEqual(main.b, emission.b, 0.1f, "The emission should follow the albedo (B).");
        }

        /// <summary>
        /// Test that a disabled emission layer, which is not baked, does not size the emission bake.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_DisabledEmissionLayerDoesNotSizeEmissionBake()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var albedo = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/showcase_albedo.png");
            var largerTexture = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/emission_1024px.png");
            using var sourceMaterial = DisposableObject.New(CreateMainColorEmissionMaterial(albedo));
            sourceMaterial.Object.SetFloat("_UseEmission2nd", 0);
            sourceMaterial.Object.SetTexture("_Emission2ndMap", largerTexture);
            var settings = CreateFeatureSettings(true);
            settings.maxTextureSize = TextureSizeLimit.Max1024x1024;
            settings.useEmission = true;

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();
            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            var emissionMap = resultWrapper.EmissionMap as Texture2D;
            var mainTexture = resultWrapper.MainTexture as Texture2D;
            Assert.IsNotNull(emissionMap, "The emission should be baked into an emission map.");
            Assert.IsNotNull(mainTexture, "The main texture should be baked.");
            Assert.Less(mainTexture.width, largerTexture.width, "The fixture needs a disabled layer texture larger than the albedo.");
            Assert.AreEqual(mainTexture.width, emissionMap.width, "The emission map should have the size of the baked albedo.");
            Assert.AreEqual(mainTexture.height, emissionMap.height, "The emission map should have the size of the baked albedo.");
        }

        /// <summary>
        /// Test that conversion without texture generation uses the main texture as the emission map for an untextured
        /// emission which mostly multiplies the main color.
        /// </summary>
        /// <param name="mainStrength">Main color strength of the emission.</param>
        /// <param name="usesMainTexture">Whether the main texture is expected as the emission map.</param>
        [TestCase(1.0f, true)]
        [TestCase(0.3f, false)]
        public void ConvertToToonStandard_UntexturedMainColorEmissionUsesMainTexture(float mainStrength, bool usesMainTexture)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var albedo = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/showcase_albedo.png");
            using var sourceMaterial = DisposableObject.New(CreateMainColorEmissionMaterial(albedo));
            sourceMaterial.Object.SetFloat("_EmissionMainStrength", mainStrength);
            sourceMaterial.Object.color = new Color(1.0f, 0.5f, 0.25f, 1.0f);
            sourceMaterial.Object.SetTextureScale("_MainTex", new Vector2(2, 3));
            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;

            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            if (usesMainTexture)
            {
                Assert.AreEqual(albedo, resultWrapper.EmissionMap, "The main texture should be the emission map.");
                AssertVector2(new Vector2(2, 3), resultWrapper.EmissionMapTextureScale, "The emission map should use the main texture tiling.");
                var color = resultWrapper.EmissionColor;
                Assert.AreEqual(1.0f, color.r, 1e-3f, "The emission color should be tinted by the main color (R).");
                Assert.AreEqual(0.5f, color.g, 1e-3f, "The emission color should be tinted by the main color (G).");
                Assert.AreEqual(0.25f, color.b, 1e-3f, "The emission color should be tinted by the main color (B).");
            }
            else
            {
                Assert.IsNull(resultWrapper.EmissionMap, "A weak main color strength does not use the main texture.");

                // The main color still tints the emission color by the main color strength, in linear space as lilToon does.
                var expected = Color.Lerp(Color.white, new Color(1.0f, 0.5f, 0.25f, 1.0f).linear, mainStrength);
                var color = resultWrapper.EmissionColor.linear;
                Assert.AreEqual(expected.r, color.r, 1e-3f, "The emission color should be partly tinted by the main color (R).");
                Assert.AreEqual(expected.g, color.g, 1e-3f, "The emission color should be partly tinted by the main color (G).");
                Assert.AreEqual(expected.b, color.b, 1e-3f, "The emission color should be partly tinted by the main color (B).");
            }
        }

        /// <summary>
        /// Test that conversion keeps the source textures which are not assets, such as textures generated by other tools at
        /// build time. The bakes loaded them as they are and destroyed them as if they were their own copies.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_KeepsRuntimeSourceTextures()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var mainTexture = DisposableObject.New(TestUtils.LoadUncompressedTexture("albedo_1024px_png.png"));
            using var emissionMap = DisposableObject.New(TestUtils.LoadUncompressedTexture("emission_1024px.png"));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.SetFloat("_UseEmission", 1);
            sourceMaterial.Object.SetTexture("_EmissionMap", emissionMap.Object);
            var settings = CreateFeatureSettings(true);
            settings.useEmission = true;

            // A cached bake of the same material would skip the bakes.
            CacheManager.Texture.Clear();
            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);

            Assert.IsTrue(mainTexture.Object != null, "The source main texture should not be destroyed.");
            Assert.IsTrue(emissionMap.Object != null, "The source emission map should not be destroyed.");
            Assert.AreEqual(mainTexture.Object, sourceMaterial.Object.mainTexture, "The source material should keep its main texture.");
        }

        /// <summary>
        /// Test that conversion without texture generation uses the blend mask of an emission layer without an emission map
        /// as the emission map, even when the layer also multiplies the main color. The mask keeps its own tiling and does not
        /// follow the main texture tiling, like lilToon in the Editor.
        /// </summary>
        /// <param name="mainStrength">Main color strength of the emission.</param>
        [TestCase(0.0f)]
        [TestCase(1.0f)]
        public void ConvertToToonStandard_UntexturedEmissionUsesBlendMask(float mainStrength)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var albedo = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/showcase_albedo.png");
            var mask = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/linear_gradation.png");
            using var sourceMaterial = DisposableObject.New(CreateMainColorEmissionMaterial(albedo));
            sourceMaterial.Object.SetFloat("_EmissionMainStrength", mainStrength);
            sourceMaterial.Object.SetTextureScale("_MainTex", new Vector2(2, 3));
            sourceMaterial.Object.SetTextureOffset("_MainTex", new Vector2(0.25f, 0.5f));
            sourceMaterial.Object.SetTexture("_EmissionBlendMask", mask);
            sourceMaterial.Object.SetTextureScale("_EmissionBlendMask", new Vector2(4, 5));
            sourceMaterial.Object.SetTextureOffset("_EmissionBlendMask", new Vector2(0.125f, 0.75f));
            var mainColor = new Color(0.5f, 0.25f, 1.0f, 1.0f);
            sourceMaterial.Object.color = mainColor;
            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;

            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.AreEqual(mask, resultWrapper.EmissionMap, "The blend mask should be the emission map.");
            AssertVector2(new Vector2(4, 5), resultWrapper.EmissionMapTextureScale, "The mask should keep its own tiling.");
            AssertVector2(new Vector2(0.125f, 0.75f), resultWrapper.EmissionMapTextureOffset, "The mask should keep its own offset.");

            // The mask replaces the main texture, but the main color still tints the emission by the main color strength.
            var expectedColor = Color.Lerp(Color.white, mainColor, mainStrength);
            Assert.AreEqual(expectedColor.r, resultWrapper.EmissionColor.r, 0.001f, "The main color should tint the emission (R).");
            Assert.AreEqual(expectedColor.g, resultWrapper.EmissionColor.g, 0.001f, "The main color should tint the emission (G).");
            Assert.AreEqual(expectedColor.b, resultWrapper.EmissionColor.b, 0.001f, "The main color should tint the emission (B).");
        }

        /// <summary>
        /// Test that an emission layer converted without baking keeps the strength by which lilToon applies it: the blend
        /// times the alpha of its color.
        /// </summary>
        /// <param name="generateQuestTextures">Whether texture generation is enabled.</param>
        /// <param name="secondLayer">Whether only the 2nd emission is enabled instead of the 1st.</param>
        /// <param name="blend">Blend of the layer.</param>
        [TestCase(false, false, 0.6f)]
        [TestCase(false, true, 0.6f)]
        [TestCase(true, false, 1.0f)]
        [TestCase(true, true, 1.0f)]
        public void ConvertToToonStandard_UnbakedEmissionStrengthUsesBlendAndColorAlpha(bool generateQuestTextures, bool secondLayer, float blend)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            var prefix = secondLayer ? "_Emission2nd" : "_Emission";
            sourceMaterial.Object.SetFloat("_UseEmission", secondLayer ? 0 : 1);
            sourceMaterial.Object.SetFloat("_UseEmission2nd", secondLayer ? 1 : 0);
            sourceMaterial.Object.SetColor($"{prefix}Color", new Color(1.0f, 0.5f, 0.25f, 0.5f));
            sourceMaterial.Object.SetFloat($"{prefix}Blend", blend);
            sourceMaterial.Object.SetTexture(secondLayer ? "_Emission2ndMap" : "_EmissionMap", null);
            sourceMaterial.Object.SetTexture($"{prefix}BlendMask", null);
            sourceMaterial.Object.SetFloat($"{prefix}MainStrength", 0);
            var settings = CreateFeatureSettings(generateQuestTextures);
            settings.useEmission = true;

            CacheManager.Texture.Clear();
            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.AreEqual(blend * 0.5f, resultWrapper.EmissionStrength, 1e-4f, "The emission strength should be the blend times the color alpha.");
        }

        /// <summary>
        /// Test that conversion without texture generation does not ignore the blend mask of an emission layer which also has an
        /// emission map.
        /// </summary>
        /// <param name="secondLayer">Whether only the 2nd emission is enabled instead of the 1st.</param>
        /// <param name="mapIsWhite">
        /// Whether the emission map is white, so that it glows outside of the mask, instead of the same texture as the mask.
        /// </param>
        /// <param name="uvMode">UV mode of the lilToon emission map.</param>
        [TestCase(false, true, 0)]
        [TestCase(false, true, 1)]
        [TestCase(false, false, 0)]
        [TestCase(true, true, 0)]
        [TestCase(true, false, 0)]
        public void ConvertToToonStandard_EmissionDoesNotGlowOutsideOfBlendMask(bool secondLayer, bool mapIsWhite, int uvMode)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var layer = secondLayer ? "Emission2nd" : "Emission";
            using var mask = DisposableObject.New(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            using var map = DisposableObject.New(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            for (var i = 0; i < 64 * 64; i++)
            {
                var color = i % 64 < 32 ? Color.white : Color.black;
                mask.Object.SetPixel(i % 64, i / 64, color);
                map.Object.SetPixel(i % 64, i / 64, mapIsWhite ? Color.white : color);
            }
            mask.Object.Apply();
            map.Object.Apply();

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat($"_Use{layer}", 1);
            sourceMaterial.Object.SetColor($"_{layer}Color", Color.red);
            sourceMaterial.Object.SetTexture($"_{layer}Map", map.Object);
            sourceMaterial.Object.SetFloat($"_{layer}Map_UVMode", uvMode);
            sourceMaterial.Object.SetTexture($"_{layer}BlendMask", mask.Object);
            sourceMaterial.Object.SetTextureOffset($"_{layer}BlendMask", new Vector2(1, 0));
            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;

            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.AreEqual(mapIsWhite ? mask.Object : map.Object, resultWrapper.EmissionMap, "The emission map should not glow outside of the mask.");
            AssertVector2(mapIsWhite ? new Vector2(1, 0) : Vector2.zero, resultWrapper.EmissionMapTextureOffset, "The offset should be of the used texture.");
            Assert.AreEqual(ToonStandardMaterialWrapper.UVMapMode.UV0, resultWrapper.EmissionUVMap, "The mask should be on UV0.");
            Assert.AreEqual(1.0f, resultWrapper.EmissionColor.r, 0.02f, "The brightness in the mask should be kept.");
            Assert.AreEqual(0.0f, resultWrapper.EmissionColor.g, 0.01f, "The emission color should be kept.");
            Assert.AreEqual(1.0f, resultWrapper.EmissionStrength, 0.01f, "The emission strength should be kept.");
        }

        /// <summary>
        /// Test that conversion without texture generation uses the first frame of a scrolling emission, and that the emission is not
        /// lost when a texture has an angle, which Toon Standard cannot reproduce.
        /// </summary>
        /// <param name="secondLayer">Whether only the 2nd emission is enabled instead of the 1st.</param>
        /// <param name="texture">Texture to move.</param>
        /// <param name="scrollSpeed">Scroll speed of the texture.</param>
        /// <param name="angle">Angle of the texture in radians.</param>
        /// <param name="isLit">Whether the mask and the emission map are expected to overlap.</param>
        [TestCase(false, "Map", 0.5f, 0.0f, false)]
        [TestCase(false, "Map", 0.0f, Mathf.PI, true)]
        [TestCase(false, "BlendMask", 0.5f, 0.0f, false)]
        [TestCase(false, "BlendMask", 0.0f, Mathf.PI, true)]
        [TestCase(true, "Map", 0.5f, 0.0f, false)]
        [TestCase(true, "Map", 0.0f, Mathf.PI, true)]
        [TestCase(true, "BlendMask", 0.0f, Mathf.PI, true)]
        public void ConvertToToonStandard_MovingEmissionWithBlendMask_UsesFirstFrame(bool secondLayer, string texture, float scrollSpeed, float angle, bool isLit)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var layer = secondLayer ? "Emission2nd" : "Emission";
            using var mask = DisposableObject.New(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            using var map = DisposableObject.New(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            for (var i = 0; i < 64 * 64; i++)
            {
                mask.Object.SetPixel(i % 64, i / 64, i % 64 < 32 ? Color.white : Color.black);
                map.Object.SetPixel(i % 64, i / 64, i % 64 < 32 ? Color.black : Color.white);
            }
            mask.Object.filterMode = FilterMode.Point;
            map.Object.filterMode = FilterMode.Point;
            mask.Object.Apply();
            map.Object.Apply();

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat($"_Use{layer}", 1);
            sourceMaterial.Object.SetColor($"_{layer}Color", Color.red);
            sourceMaterial.Object.SetTexture($"_{layer}Map", map.Object);
            sourceMaterial.Object.SetVector($"_{layer}{texture}_ScrollRotate", new Vector4(scrollSpeed, 0.0f, angle, 0.0f));
            sourceMaterial.Object.SetTexture($"_{layer}BlendMask", mask.Object);
            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;

            using var resultMaterial = DisposableObject.New(GenerateMaterialWithSettings(sourceMaterial.Object, settings));
            var resultWrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);

            if (isLit)
            {
                Assert.AreEqual(texture == "Map" ? mask.Object : map.Object, resultWrapper.EmissionMap, "The texture without the angle should be used.");
                Assert.Greater(resultWrapper.EmissionColor.r, 0.5f, "The emission should not be lost.");
            }
            else
            {
                Assert.AreEqual(0.0f, resultWrapper.EmissionColor.r, 0.01f, "Nothing should glow as in the first frame.");
            }
        }

        /// <summary>
        /// Test that conversion without texture generation keeps the UV set of the emission map when Toon Standard has it.
        /// </summary>
        /// <param name="secondLayer">Whether only the 2nd emission is enabled instead of the 1st.</param>
        /// <param name="uvMode">UV mode of the lilToon emission map.</param>
        /// <param name="usesUV1">Whether UV1 is expected.</param>
        [TestCase(false, 0, false)]
        [TestCase(false, 1, true)]
        [TestCase(false, 2, false)]
        [TestCase(true, 1, true)]
        public void ConvertToToonStandard_EmissionMapKeepsUVSet(bool secondLayer, int uvMode, bool usesUV1)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var emissionMap = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/emission_1024px.png");
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseEmission", secondLayer ? 0 : 1);
            sourceMaterial.Object.SetFloat("_UseEmission2nd", secondLayer ? 1 : 0);
            sourceMaterial.Object.SetTexture(secondLayer ? "_Emission2ndMap" : "_EmissionMap", emissionMap);
            sourceMaterial.Object.SetFloat(secondLayer ? "_Emission2ndMap_UVMode" : "_EmissionMap_UVMode", uvMode);
            var settings = CreateFeatureSettings(false);
            settings.useEmission = true;

            var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
            using var resultMaterial = DisposableObject.New(resultMat);
            var resultWrapper = new ToonStandardMaterialWrapper(resultMat);

            Assert.AreEqual(emissionMap, resultWrapper.EmissionMap, "The emission map should be converted.");
            Assert.AreEqual(usesUV1 ? ToonStandardMaterialWrapper.UVMapMode.UV1 : ToonStandardMaterialWrapper.UVMapMode.UV0, resultWrapper.EmissionUVMap);
        }

        /// <summary>
        /// Test that the emission bake applies the main texture tiling to the albedo multiplied by the main color, which
        /// lilToon samples on the main texture UV. The baked emission map is used on mesh UV0.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_MainColorEmissionFollowsMainTiling()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var gradation = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/linear_gradation.png");
            using var sourceMaterial = DisposableObject.New(CreateMainColorEmissionMaterial(gradation));
            sourceMaterial.Object.SetTextureOffset("_MainTex", new Vector2(0.5f, 0.0f));

            var (left, right) = BakeEmissionAndSampleHalves(sourceMaterial.Object);

            // The gradation increases along U. Shifted by half a tile, the left half of mesh UV0 shows its brighter half.
            Assert.Greater(left.grayscale, right.grayscale + 0.2f, "The emission should follow the main texture offset.");
        }

        /// <summary>
        /// Test that the blend masks do not follow the main texture tiling in the emission bake. lilToon samples them on mesh
        /// UV0 in the Editor.
        /// </summary>
        /// <param name="secondLayer">Whether to use the 2nd emission instead of the 1st.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void GenerateMaterial_QuestTextures_EmissionBlendMaskIgnoresMainTiling(bool secondLayer)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var gradation = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/linear_gradation.png");
            var layer = secondLayer ? "Emission2nd" : "Emission";
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/showcase_albedo.png");
            sourceMaterial.Object.SetTextureOffset("_MainTex", new Vector2(0.5f, 0.0f));
            sourceMaterial.Object.SetFloat($"_Use{layer}", 1);
            sourceMaterial.Object.SetColor($"_{layer}Color", Color.white);
            sourceMaterial.Object.SetFloat($"_{layer}MainStrength", 0);
            sourceMaterial.Object.SetTexture($"_{layer}BlendMask", gradation);

            var (left, right) = BakeEmissionAndSampleHalves(sourceMaterial.Object);

            // The gradation increases along U on mesh UV0, whatever the offset of the main texture is.
            Assert.Greater(right.grayscale, left.grayscale + 0.2f, "The blend mask should not follow the main texture offset.");
        }

        /// <summary>
        /// Test that the platform override of the main texture sizes the baked albedo, which takes precedence over the size
        /// limit of the conversion settings.
        /// </summary>
        [Test]
        public void GenerateMaterial_QuestTextures_MainTextureOverrideSizesAlbedo()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var folder = $"Assets/VRCQuestTools-Tests/Temp/{System.Guid.NewGuid():N}";
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var path = $"{folder}/main_with_override.png";
                System.IO.File.Copy($"{TestUtils.TexturesFolder}/showcase_albedo.png", path);
                UnityEditor.AssetDatabase.ImportAsset(path);
                var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
                importer.SetPlatformTextureSettings(new UnityEditor.TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = 512,
                    format = UnityEditor.TextureImporterFormat.ASTC_6x6,
                });
                importer.SaveAndReimport();
                var mainTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);

                using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
                sourceMaterial.Object.mainTexture = mainTexture;
                var settings = CreateFeatureSettings(true);

                CacheManager.Texture.Clear();
                var resultMat = GenerateMaterialWithSettings(sourceMaterial.Object, settings);
                using var resultMaterial = DisposableObject.New(resultMat);
                var bakedMain = new ToonStandardMaterialWrapper(resultMat).MainTexture;

                Assert.IsNotNull(bakedMain, "The main texture should be baked.");
                Assert.Greater(512, (int)settings.maxTextureSize, "The fixture needs an override larger than the size limit.");
                Assert.AreEqual(512, bakedMain.width, "The override of the main texture should size the albedo.");
            }
            finally
            {
                UnityEditor.AssetDatabase.DeleteAsset(folder);
            }
        }

        private static (Color Left, Color Right) BakeEmissionAndSampleHalves(Material sourceMaterial)
        {
            var settings = CreateFeatureSettings(true);
            settings.useEmission = true;

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();
            var resultMat = GenerateMaterialWithSettings(sourceMaterial, settings);
            using var resultMaterial = DisposableObject.New(resultMat);

            var emissionMap = new ToonStandardMaterialWrapper(resultMat).EmissionMap as Texture2D;
            Assert.IsNotNull(emissionMap, "The emission should be baked into an emission map.");
            return (SamplePixel(emissionMap, 0.25f, 0.5f), SamplePixel(emissionMap, 0.75f, 0.5f));
        }

        private static Material CreateMainColorEmissionMaterial(Texture2D mainTexture)
        {
            var material = new Material(Shader.Find("lilToon"));
            material.mainTexture = mainTexture;
            material.SetFloat("_UseEmission", 1);
            material.SetColor("_EmissionColor", Color.white);
            material.SetTexture("_EmissionMap", null);
            material.SetTexture("_EmissionBlendMask", null);
            material.SetFloat("_EmissionBlend", 1);
            material.SetFloat("_EmissionMainStrength", 1);
            return material;
        }

        private static bool IsLilToonTestEnvironmentAvailable()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return false;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            var requiredVersion = new SemVer(1, 10, 0);
            var breakingVersion = new SemVer(3, 0, 0);
            if (lilToonVersion < requiredVersion || lilToonVersion >= breakingVersion)
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return false;
            }

            if (Shader.Find("VRChat/Mobile/Toon Standard") == null)
            {
                Assert.Ignore("VRChat/Mobile/Toon Standard shader not available.");
                return false;
            }

            if (Shader.Find("lilToon") == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return false;
            }

            return true;
        }

        private static Material CreateLilToonMaterialWithAOMap(Texture2D aoMap = null)
        {
            var material = new Material(Shader.Find("lilToon"));
            material.SetFloat("_UseShadow", 1);
            material.SetTexture("_ShadowBorderMask", aoMap != null ? aoMap : Texture2D.whiteTexture);
            return material;
        }

        private static Material GenerateMaterial(Material sourceMaterial, bool generateQuestTextures, bool useSpecular = false)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateQuestTextures,
                maxTextureSize = TextureSizeLimit.NoLimit,
                maskMaxTextureSize = TextureSizeLimit.NoLimit,
            };
            settings.SetAllFeatures(false);
            settings.useOcclusion = true;
            settings.useSpecular = useSpecular;

            var lilMat = new LilToonMaterial(sourceMaterial);
            var generator = new ToonStandardGenerator(settings, null, false);

            Material resultMat = null;
            generator.GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();

            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            return resultMat;
        }

        private static ToonStandardConvertSettings CreateFeatureSettings(bool generateQuestTextures)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateQuestTextures,
                maxTextureSize = TextureSizeLimit.Max256x256,
                maskMaxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            return settings;
        }

        private static Material GenerateMaterialWithSettings(Material sourceMaterial, ToonStandardConvertSettings settings)
        {
            var generator = new ToonStandardGenerator(settings, null, false);
            Material resultMat = null;
            generator.GenerateMaterial(new LilToonMaterial(sourceMaterial), UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            return resultMat;
        }

        private static Color SampleCenterPixel(Texture2D texture)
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
                    return readable.GetPixel(texture.width / 2, texture.height / 2);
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

        private static void AssertVector2(Vector2 expected, Vector2 actual, string message)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-5f, message);
            Assert.AreEqual(expected.y, actual.y, 1e-5f, message);
        }

        private static float GetOcclusion(bool generateQuestTextures, float aoValue, Color shadowColor, Color shadow2ndColor, System.Action<Material> setup = null)
        {
            using var aoMap = DisposableObject.New(new Texture2D(4, 4, TextureFormat.RGBA32, false, true));
            aoMap.Object.SetPixels(Enumerable.Repeat(new Color(aoValue, aoValue, aoValue, 1.0f), 16).ToArray());
            aoMap.Object.Apply();

            using var sourceMaterial = DisposableObject.New(CreateLilToonMaterialWithAOMap(aoMap.Object));
            sourceMaterial.Object.SetColor("_ShadowColor", shadowColor);
            sourceMaterial.Object.SetColor("_Shadow2ndColor", shadow2ndColor);
            sourceMaterial.Object.SetColor("_Shadow3rdColor", new Color(0, 0, 0, 0));
            sourceMaterial.Object.SetColor("_ShadowBorderColor", Color.black);
            setup?.Invoke(sourceMaterial.Object);

            using var resultMaterial = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, generateQuestTextures));
            var wrapper = new ToonStandardMaterialWrapper(resultMaterial.Object);
            Assert.IsTrue(wrapper.UseOcclusion, "UseOcclusion should be enabled.");
            var channel = (int)wrapper.OcclusionMapChannel;
            return Mathf.Lerp(1.0f, SampleCenterPixel((Texture2D)wrapper.OcclusionMap)[channel], wrapper.OcclusionStrength);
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
