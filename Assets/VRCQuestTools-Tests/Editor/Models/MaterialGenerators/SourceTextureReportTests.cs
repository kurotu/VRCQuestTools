// <copyright file="SourceTextureReportTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests that material generators report which source texture each generated texture comes from.
    /// </summary>
    public class SourceTextureReportTests
    {
        private const string PoiyomiShaderName = ".poiyomi/Poiyomi Toon";

        private readonly List<Object> objects = new List<Object>();
        private readonly List<(Texture2D Generated, Texture Source)> reports = new List<(Texture2D Generated, Texture Source)>();

        /// <summary>
        /// Destroys objects created by the test.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var o in objects.Concat(reports.Select(r => r.Generated)))
            {
                Object.DestroyImmediate(o);
            }
            objects.Clear();
            reports.Clear();
        }

        /// <summary>
        /// Test that Toon Lit conversion reports the main texture, also when the texture is restored from the disk cache.
        /// </summary>
        [Test]
        public void ToonLit_ReportsMainTexture_AlsoOnCacheHit()
        {
            var source = CreateMaterial("Standard");
            var main = SetTexture(source, "_MainTex");

            var first = Generate(new ToonLitGenerator(new ToonLitConvertSettings(), false, Report), source);
            var second = Generate(new ToonLitGenerator(new ToonLitConvertSettings(), false, Report), source);

            Assert.AreEqual(2, reports.Count);
            Assert.AreNotSame(first.mainTexture, second.mainTexture);
            AssertSource(main, first.mainTexture);
            AssertSource(main, second.mainTexture);
        }

        /// <summary>
        /// Test that MatCap Lit conversion reports the main texture but not the matcap, which is not generated.
        /// </summary>
        [Test]
        public void MatCapLit_ReportsMainTexture()
        {
            var source = CreateMaterial("Standard");
            var main = SetTexture(source, "_MainTex");
            var settings = new MatCapLitConvertSettings { matCapTexture = CreateTexture("matcap") };

            var result = Generate(new MatCapLitGenerator(settings, false, Report), source);

            Assert.AreEqual(1, reports.Count);
            AssertSource(main, result.mainTexture);
        }

        /// <summary>
        /// Test that a texture generated without any source texture is not reported.
        /// </summary>
        [Test]
        public void ToonLit_WithoutSourceTexture_ReportsNothing()
        {
            var result = Generate(new ToonLitGenerator(new ToonLitConvertSettings(), false, Report), CreateMaterial("Standard"));

            Assert.IsNotNull(result.mainTexture);
            objects.Add(result.mainTexture);
            Assert.IsEmpty(reports);
        }

        /// <summary>
        /// Test that Toon Standard conversion of shaders without a mapping reports the main texture.
        /// </summary>
        [Test]
        public void ToonStandard_UnmappedShader_ReportsMainTexture()
        {
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
            var source = CreateMaterial("Standard");
            var main = SetTexture(source, "_MainTex");

            var result = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(new ToonStandardConvertSettings(), null, false, Report), source));

            Assert.AreEqual(1, reports.Count);
            AssertSource(main, result.MainTexture);
        }

        /// <summary>
        /// Test that Toon Standard conversion of lilToon reports the source texture of each use, and does not report the shadow ramp.
        /// </summary>
        [Test]
        public void ToonStandard_LilToon_ReportsSourceOfEachUse()
        {
            AssertIgnoreOnMissingLilToon();
            var source = CreateLilToonMaterial();
            var main = SetTexture(source, "_MainTex");
            var normal = SetTexture(source, "_BumpMap");
            var emission = SetTexture(source, "_EmissionMap");
            SetTexture(source, "_EmissionBlendMask");
            var matcap = SetTexture(source, "_MatCapTex");
            SetTexture(source, "_MatCapBlendMask");
            var occlusion = SetTexture(source, "_ShadowBorderMask");
            var metallic = SetTexture(source, "_MetallicGlossMap");
            SetTexture(source, "_SmoothnessTex");

            var settings = CreateToonStandardSettings();
            var result = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(settings, null, false, Report), source));

            Assert.AreEqual(5, reports.Count);
            AssertSource(main, result.MainTexture);
            AssertSource(normal, result.NormalMap);
            AssertSource(emission, result.EmissionMap);
            AssertSource(matcap, result.Matcap);
            Assert.AreSame(result.OcclusionMap, result.MetallicMap, "Masks should be packed.");
            AssertSource(occlusion, result.OcclusionMap);
            Assert.IsFalse(reports.Any(r => r.Generated == result.ShadowRamp), "Shadow ramp has no source texture.");
            objects.Add(result.ShadowRamp);

            settings.useOcclusion = false;
            var withoutOcclusion = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(settings, null, false, Report), source));
            objects.Add(withoutOcclusion.ShadowRamp);
            AssertSource(metallic, withoutOcclusion.MetallicMap);
        }

        /// <summary>
        /// Test that lilToon metallic and gloss baked only from the reflection color texture report it.
        /// </summary>
        [Test]
        public void ToonStandard_LilToon_ReflectionColorTextureRepresentsMask()
        {
            AssertIgnoreOnMissingLilToon();
            var source = CreateMaterial("lilToon");
            source.SetFloat("_UseReflection", 1.0f);
            var reflectionColor = SetTexture(source, "_ReflectionColorTex");

            var settings = CreateToonStandardSettings();
            settings.SetAllFeatures(false);
            settings.useSpecular = true;
            var result = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(settings, null, false, Report), source));

            AssertSource(reflectionColor, result.MetallicMap);
        }

        /// <summary>
        /// Test that a lilToon emission without an emission map falls back to its mask and then to the main texture.
        /// </summary>
        [Test]
        public void LilToonEmission_WithoutMap_FallsBackToMaskThenMainTexture()
        {
            AssertIgnoreOnMissingLilToon();
            var source = CreateMaterial("lilToon");
            source.SetFloat("_UseEmission", 1.0f);
            source.SetFloat("_EmissionMainStrength", 1.0f);
            var main = SetTexture(source, "_MainTex");
            var emissionSource = (IEmissionSource)new LilToonMaterial(source);

            CollectionAssert.AreEqual(new[] { main }, emissionSource.GetEmissionMapSourceTextures());

            var mask = SetTexture(source, "_EmissionBlendMask");
            CollectionAssert.AreEqual(new[] { mask, main }, emissionSource.GetEmissionMapSourceTextures());

            source.SetFloat("_EmissionMainStrength", 0.0f);
            CollectionAssert.AreEqual(new[] { mask }, emissionSource.GetEmissionMapSourceTextures());

            // Textures of disabled layers are not baked.
            SetTexture(source, "_Emission2ndMap");
            CollectionAssert.AreEqual(new[] { mask }, emissionSource.GetEmissionMapSourceTextures());
        }

        /// <summary>
        /// Test that Toon Standard conversion of Poiyomi reports the source texture of each use.
        /// </summary>
        [Test]
        public void ToonStandard_Poiyomi_ReportsSourceOfEachUse()
        {
            AssertIgnoreOnMissingPoiyomi();
            var source = CreateMaterial(PoiyomiShaderName);
            var main = SetTexture(source, "_MainTex");
            var normal = SetTexture(source, "_BumpMap");
            source.SetFloat("_EnableEmission", 1.0f);
            SetTexture(source, "_EmissionMask");
            source.SetFloat("_EnableEmission1", 1.0f);
            var emission = SetTexture(source, "_EmissionMap1");
            source.SetFloat("_MatcapEnable", 1.0f);
            var matcap = SetTexture(source, "_Matcap");
            source.SetFloat("_MochieBRDF", 1.0f);
            var metallic = SetTexture(source, "_MochieMetallicMaps");
            var occlusion = SetTexture(source, "_LightingAOMaps");
            source.SetFloat("_LightDataAOStrengthR", 1.0f);

            var settings = CreateToonStandardSettings();
            settings.generateShadowRamp = false;
            var result = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(settings, null, false, Report), source));

            Assert.AreEqual(5, reports.Count);
            AssertSource(main, result.MainTexture);
            AssertSource(normal, result.NormalMap);
            AssertSource(emission, result.EmissionMap);
            AssertSource(matcap, result.Matcap);
            AssertSource(occlusion, result.OcclusionMap);

            settings.useOcclusion = false;
            var withoutOcclusion = new ToonStandardMaterialWrapper(Generate(new ToonStandardGenerator(settings, null, false, Report), source));
            AssertSource(metallic, withoutOcclusion.MetallicMap);
        }

        /// <summary>
        /// Test that a Poiyomi emission which only uses Base Color as Map is represented by the main texture.
        /// </summary>
        [Test]
        public void PoiyomiEmission_BaseColorAsMap_FallsBackToMainTexture()
        {
            AssertIgnoreOnMissingPoiyomi();
            var source = CreateMaterial(PoiyomiShaderName);
            var main = SetTexture(source, "_MainTex");
            source.SetFloat("_EnableEmission", 1.0f);
            source.SetFloat("_EmissionBaseColorAsMap", 1.0f);
            var emissionSource = (IEmissionSource)new PoiyomiMaterial(source);

            CollectionAssert.AreEqual(new[] { main }, emissionSource.GetEmissionMapSourceTextures());

            var mask = SetTexture(source, "_EmissionMask");
            CollectionAssert.AreEqual(new[] { mask, main }, emissionSource.GetEmissionMapSourceTextures());
        }

        /// <summary>
        /// Test that Standard Lite conversion of lilToon reports the source texture of each use.
        /// </summary>
        [Test]
        public void StandardLite_LilToon_ReportsSourceOfEachUse()
        {
            AssertIgnoreOnMissingLilToon();
            var source = CreateLilToonMaterial();
            var main = SetTexture(source, "_MainTex");
            var normal = SetTexture(source, "_BumpMap");
            var emission = SetTexture(source, "_EmissionMap");
            var occlusion = SetTexture(source, "_ShadowBorderMask");
            SetTexture(source, "_MetallicGlossMap");
            var smoothness = SetTexture(source, "_SmoothnessTex");

            var settings = new StandardLiteConvertSettings
            {
                generateQuestTextures = true,
                useNormalMap = true,
                useEmission = true,
                useOcclusion = true,
                useSpecular = true,
            };
            var result = new StandardLiteMaterialWrapper(Generate(new StandardLiteGenerator(settings, false, Report), source));

            Assert.AreEqual(4, reports.Count);
            AssertSource(main, result.Albedo);
            AssertSource(normal, result.NormalMap);
            AssertSource(emission, result.EmissionMap);
            AssertSource(occlusion, result.OcclusionMap);

            settings.useOcclusion = false;
            source.SetTexture("_MetallicGlossMap", null);
            var withoutOcclusion = new StandardLiteMaterialWrapper(Generate(new StandardLiteGenerator(settings, false, Report), source));
            AssertSource(smoothness, withoutOcclusion.MetallicSmoothnessMap);
        }

        private static ToonStandardConvertSettings CreateToonStandardSettings()
        {
            var settings = new ToonStandardConvertSettings { generateQuestTextures = true, generateShadowRamp = true };
            settings.SetAllFeatures(true);
            return settings;
        }

        private static void AssertIgnoreOnMissingLilToon()
        {
            var version = AssetUtility.LilToonVersion;
            if (!AssetUtility.IsLilToonImported() || version < new SemVer(1, 10, 0) || version >= new SemVer(3, 0, 0))
            {
                Assert.Ignore("Supported lilToon is not installed.");
            }
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
        }

        private static void AssertIgnoreOnMissingPoiyomi()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
            }
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
        }

        private void Report(Texture2D generated, Texture source)
        {
            reports.Add((generated, source));
        }

        private void AssertSource(Texture expected, Texture generated)
        {
            Assert.IsNotNull(generated, $"Texture of {expected.name} should be generated.");
            var sources = reports.Where(r => r.Generated == generated).Select(r => r.Source.name);
            CollectionAssert.AreEqual(new[] { expected.name }, sources);
        }

        private Material CreateMaterial(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, $"{shaderName} shader not found.");
            var material = new Material(shader);
            objects.Add(material);
            return material;
        }

        private Material CreateLilToonMaterial()
        {
            var material = CreateMaterial("lilToon");
            foreach (var feature in new[] { "_UseBumpMap", "_UseEmission", "_UseMatCap", "_UseReflection", "_UseShadow" })
            {
                material.SetFloat(feature, 1.0f);
            }
            return material;
        }

        private Texture2D CreateTexture(string name)
        {
            var texture = new Texture2D(8, 8) { name = name };
            objects.Add(texture);
            return texture;
        }

        private Texture2D SetTexture(Material material, string property)
        {
            Assert.IsTrue(material.HasProperty(property), $"{property} not found.");
            var texture = CreateTexture(property);
            material.SetTexture(property, texture);
            return texture;
        }

        private Material Generate(IMaterialGenerator generator, Material source)
        {
            Material result = null;
            var wrapper = new MaterialWrapperBuilder().Build(source);
            generator.GenerateMaterial(wrapper, UnityEditor.BuildTarget.Android, false, string.Empty, (m) => result = m).WaitForCompletion();
            Assert.IsNotNull(result);
            objects.Add(result);
            return result;
        }
    }
}
