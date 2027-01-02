// <copyright file="PoiyomiReflectionMaskTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for the reflection mask of "Reflections &amp; Specular" of Poiyomi.
    /// </summary>
    public class PoiyomiReflectionMaskTests
    {
        private const string PoiyomiShaderName = ".poiyomi/Poiyomi Toon";
        private const float MetallicMultiplier = 0.8f;
        private const float Tolerance = 0.02f;

        // Metallic map in R, reflection mask in B. The right half is masked more than the left half.
        private static readonly Color LeftMaps = new Color(0.75f, 1.0f, 1.0f, 1.0f);
        private static readonly Color RightMaps = new Color(0.25f, 1.0f, 0.4f, 1.0f);

        private readonly List<Object> objects = new List<Object>();
        private Material source;

        /// <summary>
        /// Creates a Poiyomi material with Packed Maps.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
                return;
            }

            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            source = Track(new Material(Shader.Find(PoiyomiShaderName)));
            source.SetFloat("_MochieBRDF", 1.0f);
            source.SetFloat("_MochieMetallicMultiplier", MetallicMultiplier);
            source.SetFloat("_MochieRoughnessMultiplier", 1.0f);

            SetMaps(LeftMaps, RightMaps);
        }

        /// <summary>
        /// Destroys the created objects.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var obj in objects)
            {
                Object.DestroyImmediate(obj);
            }
            objects.Clear();
        }

        /// <summary>
        /// Test that the baked metallic is the metallic of Poiyomi multiplied by its reflection mask.
        /// </summary>
        /// <param name="metallicChannel">Metallic channel.</param>
        /// <param name="maskChannel">Reflection mask channel.</param>
        /// <param name="invertMetallic">Whether to invert metallic.</param>
        /// <param name="invertMask">Whether to invert the reflection mask.</param>
        /// <param name="reflectionStrength">Reflection visibility.</param>
        [TestCase(0, 2, false, false, 1.0f)]
        [TestCase(0, 2, true, false, 1.0f)]
        [TestCase(0, 2, false, true, 0.5f)]
        [TestCase(0, 2, true, true, 0.5f)]
        [TestCase(0, 2, false, false, 0.5f)]
        [TestCase(0, 4, false, false, 0.5f)]
        [TestCase(0, 4, false, true, 0.25f)]
        [TestCase(4, 2, false, false, 1.0f)]
        [TestCase(4, 2, true, false, 1.0f)]
        [TestCase(4, 2, false, true, 0.5f)]
        public void Bake_MultipliesMaskToMetallic(int metallicChannel, int maskChannel, bool invertMetallic, bool invertMask, float reflectionStrength)
        {
            source.SetFloat("_MochieMetallicMapsMetallicChannel", metallicChannel);
            source.SetFloat("_MochieMetallicMapsReflectionMaskChannel", maskChannel);
            source.SetFloat("_MochieMetallicMapInvert", invertMetallic ? 1.0f : 0.0f);
            source.SetFloat("_MochieReflectionMaskInvert", invertMask ? 1.0f : 0.0f);
            source.SetFloat("_MochieReflectionStrength", reflectionStrength);

            float GetExpected(Color maps)
            {
                var metallic = MetallicMultiplier * (metallicChannel < 4 ? maps[metallicChannel] : 1.0f);
                var mask = reflectionStrength * (maskChannel < 4 ? maps[maskChannel] : 1.0f);
                return (invertMetallic ? 1.0f - metallic : metallic) * (invertMask ? 1.0f - mask : mask);
            }

            // Toon Standard
            var mapping = new PoiyomiToonStandardMapping(new PoiyomiMaterial(source), new ToonStandardConvertSettings(), null);
            Assert.IsTrue(mapping.GetUseMetallicMap());
            Texture2D map = null;
            mapping.GenerateMetallicMap((t) => map = Track(t)).WaitForCompletion();
            Assert.AreEqual(GetExpected(LeftMaps), SampleRed(map, 0.25f) * mapping.GetMetallicStrength(), Tolerance);
            Assert.AreEqual(GetExpected(RightMaps), SampleRed(map, 0.75f) * mapping.GetMetallicStrength(), Tolerance);

            // Standard Lite
            var specular = (IPhysicalSpecularSource)new PoiyomiMaterial(source);
            Assert.IsTrue(specular.UsePhysicalMetallicMap);
            specular.GeneratePhysicalMetallicMap(TextureSizeLimit.Max1024x1024, (t) => map = Track(t)).WaitForCompletion();
            Assert.AreEqual(GetExpected(LeftMaps), SampleRed(map, 0.25f) * specular.MetallicLinear, Tolerance);
            Assert.AreEqual(GetExpected(RightMaps), SampleRed(map, 0.75f) * specular.MetallicLinear, Tolerance);
        }

        /// <summary>
        /// Test that metallic is weakened by Reflection Visibility without Packed Maps.
        /// </summary>
        /// <param name="invertMask">Whether to invert the reflection mask.</param>
        /// <param name="reflectionStrength">Reflection visibility.</param>
        /// <param name="expectedMask">Expected reflection mask.</param>
        [TestCase(false, 1.0f, 1.0f)]
        [TestCase(false, 0.25f, 0.25f)]
        [TestCase(false, 0.0f, 0.0f)]
        [TestCase(true, 0.25f, 0.75f)]
        [TestCase(true, 0.0f, 1.0f)]
        public void WithoutMaps_MultipliesReflectionVisibilityToMetallic(bool invertMask, float reflectionStrength, float expectedMask)
        {
            source.SetTexture("_MochieMetallicMaps", null);
            source.SetFloat("_MochieReflectionMaskInvert", invertMask ? 1.0f : 0.0f);
            source.SetFloat("_MochieReflectionStrength", reflectionStrength);

            var specular = (IPhysicalSpecularSource)new PoiyomiMaterial(source);
            Assert.IsFalse(specular.UsePhysicalMetallicMap);
            Assert.AreEqual(MetallicMultiplier * expectedMask, specular.MetallicLinear, 0.001f);
            Assert.AreEqual(expectedMask > 0.0f, specular.UseReflections);
            Assert.AreEqual(MetallicMultiplier * expectedMask, ConvertWithoutTextureGeneration().MetallicStrength, 0.001f);
        }

        /// <summary>
        /// Test that no metallic map is generated only for the mask of a material which is not metallic.
        /// </summary>
        [Test]
        public void NotMetallic_DoesNotUseMask()
        {
            source.SetFloat("_MochieMetallicMultiplier", 0.0f);
            source.SetFloat("_MochieMetallicMapsMetallicChannel", 4);
            Assert.IsFalse(((IPhysicalSpecularSource)new PoiyomiMaterial(source)).UsePhysicalMetallicMap);
        }

        /// <summary>
        /// Test that the mask is used as the metallic map without texture generation when metallic has no map.
        /// </summary>
        [Test]
        public void NoBake_ConstantMetallic_UsesMaskAsMetallicMap()
        {
            source.SetFloat("_MochieMetallicMapsMetallicChannel", 4);
            source.SetFloat("_MochieReflectionStrength", 0.5f);

            var result = ConvertWithoutTextureGeneration();
            Assert.AreEqual(source.GetTexture("_MochieMetallicMaps"), result.MetallicMap);
            Assert.AreEqual(ToonStandardMaterialWrapper.MaskChannel.B, result.MetallicMapChannel);
            Assert.AreEqual(MetallicMultiplier * 0.5f, result.MetallicStrength, 0.001f);
        }

        /// <summary>
        /// Test that the mask is used without texture generation when the metallic map is uniform.
        /// </summary>
        /// <param name="reflectionStrength">Reflection visibility.</param>
        [TestCase(1.0f)]
        [TestCase(0.5f)]
        public void NoBake_UniformMetallicMap_UsesMaskAsMetallicMap(float reflectionStrength)
        {
            SetMaps(new Color(0.5f, 1.0f, 0.0f, 1.0f), new Color(0.5f, 1.0f, 1.0f, 1.0f));
            source.SetFloat("_MochieReflectionStrength", reflectionStrength);

            var result = ConvertWithoutTextureGeneration();
            Assert.AreEqual(ToonStandardMaterialWrapper.MaskChannel.B, result.MetallicMapChannel);
            Assert.AreEqual(MetallicMultiplier * 0.5f * reflectionStrength, result.MetallicStrength, Tolerance);
        }

        /// <summary>
        /// Test that the mask is used without texture generation when the metallic map is dropped because of Invert Metallic.
        /// </summary>
        [Test]
        public void NoBake_InvertedMetallic_UsesMaskAsMetallicMap()
        {
            source.SetFloat("_MochieMetallicMapInvert", 1.0f);

            var result = ConvertWithoutTextureGeneration();
            Assert.AreEqual(ToonStandardMaterialWrapper.MaskChannel.B, result.MetallicMapChannel);
            Assert.AreEqual(1.0f - MetallicMultiplier, result.MetallicStrength, 0.01f);
        }

        /// <summary>
        /// Test that the mask reaches the texture which the whole conversion generates, when metallic has no map.
        /// </summary>
        [Test]
        public void GenerateMaterial_ConstantMetallic_BakesMask()
        {
            source.SetFloat("_MochieMetallicMapsMetallicChannel", 4);

            Material result = null;
            new ToonStandardGenerator(new ToonStandardConvertSettings(), null, false).GenerateMaterial(new PoiyomiMaterial(source), UnityEditor.BuildTarget.StandaloneWindows64, false, string.Empty, (mat) => result = Track(mat)).WaitForCompletion();
            var toon = new ToonStandardMaterialWrapper(result);
            Assert.AreEqual(MetallicMultiplier, toon.MetallicStrength, 0.001f);
            Assert.AreEqual(LeftMaps.b, Sample(toon.MetallicMap, 0.25f)[(int)toon.MetallicMapChannel], Tolerance);
            Assert.AreEqual(RightMaps.b, Sample(toon.MetallicMap, 0.75f)[(int)toon.MetallicMapChannel], Tolerance);

            new StandardLiteGenerator(new StandardLiteConvertSettings()).GenerateMaterial(new PoiyomiMaterial(source), UnityEditor.BuildTarget.StandaloneWindows64, false, string.Empty, (mat) => result = Track(mat)).WaitForCompletion();
            var map = result.GetTexture("_MetallicGlossMap");
            Assert.AreEqual(LeftMaps.b, Sample(map, 0.25f).r, Tolerance);
            Assert.AreEqual(RightMaps.b, Sample(map, 0.75f).r, Tolerance);
        }

        /// <summary>
        /// Test that the metallic map is weakened without texture generation when it is closer to the result than the mask.
        /// </summary>
        /// <param name="invertMask">Whether to invert the reflection mask.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void NoBake_MetallicMapAndMask_WeakensMetallic(bool invertMask)
        {
            source.SetFloat("_MochieReflectionMaskInvert", invertMask ? 1.0f : 0.0f);

            // The average of the mask is weighted by the square of the metallic map.
            var left = invertMask ? 1.0f - LeftMaps.b : LeftMaps.b;
            var right = invertMask ? 1.0f - RightMaps.b : RightMaps.b;
            var leftWeight = LeftMaps.r * LeftMaps.r;
            var rightWeight = RightMaps.r * RightMaps.r;
            var average = ((left * leftWeight) + (right * rightWeight)) / (leftWeight + rightWeight);

            var result = ConvertWithoutTextureGeneration();
            Assert.AreEqual(source.GetTexture("_MochieMetallicMaps"), result.MetallicMap);
            Assert.AreEqual(ToonStandardMaterialWrapper.MaskChannel.R, result.MetallicMapChannel);
            Assert.AreEqual(MetallicMultiplier * average, result.MetallicStrength, Tolerance);
        }

        /// <summary>
        /// Test that a mask which is tiled differently from the metallic map is ignored.
        /// </summary>
        /// <param name="invertMask">Whether to invert the reflection mask.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void SplitMaskSampling_IgnoresMaskMap(bool invertMask)
        {
            source.SetFloat("_PBRSplitMaskSample", 1.0f);
            source.SetFloat("_MochieReflectionMaskInvert", invertMask ? 1.0f : 0.0f);
            Assert.IsTrue(new PoiyomiMaterial(source).UseReflectionMaskChannel, "The mask has the same tiling as the metallic map.");

            source.SetVector("_PBRMaskScaleTiling", new Vector4(2.0f, 2.0f, 0.0f, 0.0f));
            var material = new PoiyomiMaterial(source);
            Assert.IsFalse(material.UseReflectionMaskChannel);
            Assert.AreEqual(MetallicMultiplier, ((IPhysicalSpecularSource)material).MetallicLinear, 0.001f);
            Assert.AreEqual(MetallicMultiplier, ConvertWithoutTextureGeneration().MetallicStrength, 0.001f);
        }

        private static float SampleRed(Texture texture, float u) => Sample(texture, u).r;

        private static Color Sample(Texture texture, float u)
        {
            // Convert to a linear RenderTexture because the generated textures may be non-readable.
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                return readable.GetPixel((int)(texture.width * u), texture.height / 2);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(readable);
            }
        }

        private void SetMaps(Color left, Color right)
        {
            var maps = Track(new Texture2D(32, 32, TextureFormat.RGBA32, false, true));
            for (var y = 0; y < maps.height; y++)
            {
                for (var x = 0; x < maps.width; x++)
                {
                    maps.SetPixel(x, y, x < maps.width / 2 ? left : right);
                }
            }
            maps.Apply();
            source.SetTexture("_MochieMetallicMaps", maps);
        }

        private ToonStandardMaterialWrapper ConvertWithoutTextureGeneration()
        {
            var mapping = new PoiyomiToonStandardMapping(new PoiyomiMaterial(source), new ToonStandardConvertSettings(), null);
            return new ToonStandardMaterialWrapper(Track(mapping.ConvertToToonStandard()));
        }

        private T Track<T>(T obj)
            where T : Object
        {
            objects.Add(obj);
            return obj;
        }
    }
}
