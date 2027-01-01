// <copyright file="PoiyomiToonStandardMatcapTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests for matcap of Poiyomi to Toon Standard conversion.
    /// </summary>
    public class PoiyomiToonStandardMatcapTests
    {
        private const string PoiyomiShaderName = ".poiyomi/Poiyomi Toon";

        // Block compression changes solid colors slightly.
        private const float TextureTolerance = 0.02f;

        private readonly List<Object> objects = new List<Object>();
        private Material source;

        /// <summary>
        /// Creates a Poiyomi material whose matcap is enabled with the default values of Poiyomi (Replace).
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
            source.SetFloat("_MatcapEnable", 1.0f);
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
        /// Test that a matcap with the default values replaces the base color at full strength.
        /// </summary>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void Replace_HidesBaseColor(bool hasMainTexture)
        {
            source.mainTexture = hasMainTexture ? CreateSolidTexture(Color.white) : null;

            var result = Convert();

            Assert.IsTrue(result.UseMatcap);
            Assert.AreEqual(ToonStandardMaterialWrapper.MatcapTypeMode.Additive, result.MatcapType);
            Assert.AreEqual(1.0f, result.MatcapStrength, 0.001f);
            AssertColor(Color.white, SamplePixel(result.Matcap, 0.5f), "Matcap");
            AssertColor(Color.black, GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that a partial replacement by Replace and the alpha leaves the rest of the base color.
        /// </summary>
        /// <param name="generateTextures">Whether to generate textures.</param>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Replace_Partial_LeavesBaseColor(bool generateTextures, bool hasMainTexture)
        {
            source.mainTexture = hasMainTexture ? CreateSolidTexture(Color.white) : null;
            source.SetFloat("_MatcapReplace", 0.8f);
            source.SetColor("_MatcapColor", new Color(1.0f, 1.0f, 1.0f, 0.5f));

            var result = Convert(generateTextures);

            Assert.AreEqual(0.4f, result.MatcapStrength, 0.001f);
            AssertColor(new Color(0.6f, 0.6f, 0.6f), GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the base color is hidden only where the mask displays the matcap.
        /// </summary>
        /// <param name="slot">Matcap slot.</param>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        /// <param name="invert">Whether the mask is inverted.</param>
        [TestCase(0, false, false)]
        [TestCase(0, true, false)]
        [TestCase(0, true, true)]
        [TestCase(1, false, false)]
        [TestCase(1, true, true)]
        public void Replace_Masked_HidesBaseColorInMask(int slot, bool hasMainTexture, bool invert)
        {
            var prefix = slot == 0 ? "_Matcap" : "_Matcap2";
            source.SetFloat("_MatcapEnable", slot == 0 ? 1.0f : 0.0f);
            source.SetFloat("_Matcap2Enable", slot == 1 ? 1.0f : 0.0f);
            source.mainTexture = hasMainTexture ? CreateSolidTexture(Color.white, 32) : null;
            source.SetFloat(prefix + "Replace", 1.0f);
            source.SetTexture(prefix + "Mask", CreateGreenMask());
            source.SetFloat(prefix + "MaskChannel", 1.0f); // G
            source.SetFloat(prefix + "MaskInvert", invert ? 1.0f : 0.0f);

            var result = Convert();

            // The left half of the mask is black, and the right half is white.
            var maskedU = invert ? 0.25f : 0.75f;
            AssertColor(Color.black, GetAlbedo(result, maskedU), "Albedo in the mask");
            AssertColor(Color.white, GetAlbedo(result, 1.0f - maskedU), "Albedo out of the mask");
            Assert.AreEqual(1.0f, SamplePixel(result.MatcapMask, maskedU)[(int)result.MatcapMaskChannel], TextureTolerance, "Matcap mask in the mask");
            Assert.AreEqual(0.0f, SamplePixel(result.MatcapMask, 1.0f - maskedU)[(int)result.MatcapMaskChannel], TextureTolerance, "Matcap mask out of the mask");
        }

        /// <summary>
        /// Test that the mask is baked on the mesh UV when the main texture has tiling and offset.
        /// </summary>
        [Test]
        public void Replace_Masked_FollowsMainTextureTiling()
        {
            source.mainTexture = CreateSolidTexture(Color.white, 32);
            source.SetVector("_MainTex_ST", new Vector4(0.5f, 1.0f, 0.5f, 0.0f));
            source.SetTexture("_MatcapMask", CreateGreenMask());
            source.SetFloat("_MatcapMaskChannel", 1.0f); // G

            var result = Convert();

            // The mesh UV 0-1 is mapped to 0.5-1 of the main texture.
            AssertColor(Color.white, GetAlbedo(result, 0.625f), "Albedo out of the mask");
            AssertColor(Color.black, GetAlbedo(result, 0.875f), "Albedo in the mask");
        }

        /// <summary>
        /// Test that the matcap color is not squared and the intensity is multiplied to it.
        /// </summary>
        /// <param name="slot">Matcap slot.</param>
        /// <param name="blend">Blend mode property without prefix.</param>
        /// <param name="intensity">Intensity.</param>
        [TestCase(0, "Replace", 1.0f)]
        [TestCase(0, "Multiply", 1.0f)]
        [TestCase(0, "Add", 0.5f)]
        [TestCase(0, "Add", 2.0f)]
        [TestCase(1, "Screen", 1.0f)]
        [TestCase(1, "Multiply", 2.0f)]
        public void Color_MultipliedByIntensity(int slot, string blend, float intensity)
        {
            var prefix = slot == 0 ? "_Matcap" : "_Matcap2";
            source.SetFloat("_MatcapEnable", slot == 0 ? 1.0f : 0.0f);
            source.SetFloat("_Matcap2Enable", slot == 1 ? 1.0f : 0.0f);
            source.SetFloat(prefix + "Replace", 0.0f);
            source.SetFloat(prefix + blend, 1.0f);
            source.SetFloat(prefix + "Intensity", intensity);
            source.SetColor(prefix + "Color", new Color(1.0f, 0.5f, 0.25f, 1.0f));

            var result = Convert();

            var linear = new Color(1.0f, 0.5f, 0.25f, 1.0f).linear * intensity;
            var expected = new Color(Mathf.Min(1.0f, linear.r), Mathf.Min(1.0f, linear.g), Mathf.Min(1.0f, linear.b));
            AssertColor(expected, SamplePixel(result.Matcap, 0.5f), "Matcap");
            Assert.AreEqual(1.0f, result.MatcapStrength, 0.001f);
        }

        /// <summary>
        /// Test the matcap type and strength for the blend modes.
        /// </summary>
        /// <param name="replace">Replace.</param>
        /// <param name="multiply">Multiply.</param>
        /// <param name="add">Add.</param>
        /// <param name="mixed">Mixed.</param>
        /// <param name="screen">Screen.</param>
        /// <param name="unlitAdd">Unlit Add.</param>
        /// <param name="baseColorMix">Base Color Mix.</param>
        /// <param name="multiplicative">Whether the matcap type should be multiplicative.</param>
        /// <param name="strength">Expected strength.</param>
        [TestCase(0.0f, 0.6f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, true, 0.6f)]
        [TestCase(0.0f, 0.0f, 0.6f, 0.0f, 0.0f, 0.0f, 0.0f, false, 0.6f)]
        [TestCase(0.0f, 0.0f, 0.0f, 0.6f, 0.0f, 0.0f, 0.0f, false, 0.6f)]
        [TestCase(0.0f, 0.0f, 0.0f, 0.0f, 0.6f, 0.0f, 0.0f, false, 0.6f)]
        [TestCase(0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.6f, 0.0f, false, 0.6f)]
        [TestCase(0.5f, 0.0f, 0.25f, 0.0f, 0.0f, 0.0f, 0.0f, false, 0.75f)]
        [TestCase(1.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f, false, 1.0f)]
        [TestCase(0.0f, 1.0f, 0.1f, 0.0f, 0.0f, 0.0f, 0.0f, true, 1.0f)]
        [TestCase(0.6f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, true, 0.6f)]
        [TestCase(0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, false, 0.0f)]
        public void BlendModes_TypeAndStrength(float replace, float multiply, float add, float mixed, float screen, float unlitAdd, float baseColorMix, bool multiplicative, float strength)
        {
            source.SetFloat("_MatcapReplace", replace);
            source.SetFloat("_MatcapMultiply", multiply);
            source.SetFloat("_MatcapAdd", add);
            source.SetFloat("_MatcapMixed", mixed);
            source.SetFloat("_MatcapScreen", screen);
            source.SetFloat("_MatcapAddToLight", unlitAdd);
            source.SetFloat("_MatcapBaseColorMix", baseColorMix);

            foreach (var generateTextures in new[] { false, true })
            {
                var result = Convert(generateTextures);
                Assert.AreEqual(multiplicative ? ToonStandardMaterialWrapper.MatcapTypeMode.Multiplicative : ToonStandardMaterialWrapper.MatcapTypeMode.Additive, result.MatcapType);
                Assert.AreEqual(strength, result.MatcapStrength, 0.001f);
            }
        }

        /// <summary>
        /// Test that an additive matcap is darkened only as much as it is multiplied by the base color.
        /// </summary>
        /// <param name="baseColorMix">Base Color Mix.</param>
        /// <param name="add">Add.</param>
        /// <param name="mixed">Mixed.</param>
        /// <param name="expectedMix">Expected ratio of the matcap which is multiplied by the base color.</param>
        [TestCase(0.0f, 1.0f, 0.0f, 0.0f)]
        [TestCase(0.5f, 1.0f, 0.0f, 0.5f)]
        [TestCase(0.0f, 0.0f, 1.0f, 1.0f)]
        [TestCase(0.0f, 0.5f, 0.5f, 0.5f)]
        public void Additive_DarkenedByBaseColorMix(float baseColorMix, float add, float mixed, float expectedMix)
        {
            source.SetFloat("_MatcapReplace", 0.0f);
            source.SetFloat("_MatcapAdd", add);
            source.SetFloat("_MatcapMixed", mixed);
            source.SetFloat("_MatcapBaseColorMix", baseColorMix);

            var result = Convert();

            var value = Mathf.GammaToLinearSpace(1.0f - (0.8f * expectedMix));
            AssertColor(new Color(value, value, value), SamplePixel(result.Matcap, 0.5f), "Matcap");
        }

        /// <summary>
        /// Test that Replace which fully multiplies the base color keeps the base color, which the matcap multiplies.
        /// </summary>
        [Test]
        public void Replace_BaseColorMix_KeepsBaseColor()
        {
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatcapBaseColorMix", 1.0f);

            var result = Convert();

            AssertColor(Color.white, GetAlbedo(result, 0.5f), "Albedo");
            AssertColor(Color.white, SamplePixel(result.Matcap, 0.5f), "Matcap");
        }

        /// <summary>
        /// Test that a matcap with an inverted mask is dropped without texture generation.
        /// </summary>
        [Test]
        public void NonBake_InvertedMask_Dropped()
        {
            source.SetTexture("_MatcapMask", CreateGreenMask());
            source.SetFloat("_MatcapMaskInvert", 1.0f);

            var result = Convert(false);

            Assert.IsFalse(result.UseMatcap);
            AssertColor(Color.white, GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the detail map hides the base color only in the mask without texture generation.
        /// </summary>
        /// <param name="blend">Blend mode property without prefix.</param>
        /// <param name="weight">Weight of the blend mode.</param>
        /// <param name="expected">Expected brightness of the base color in the mask, or a negative value when the detail map is not used.</param>
        [TestCase("Replace", 1.0f, 0.0f)]
        [TestCase("Replace", 0.5f, 0.5f)]
        [TestCase("Add", 1.0f, -1.0f)]
        [TestCase("Multiply", 1.0f, -1.0f)]
        public void NonBake_Masked_HidesBaseColorInMask(string blend, float weight, float expected)
        {
            var mask = CreateGreenMask();
            source.SetFloat("_MatcapReplace", 0.0f);
            source.SetFloat("_Matcap" + blend, weight);
            source.SetTexture("_MatcapMask", mask);
            source.SetFloat("_MatcapMaskChannel", 1.0f); // G
            source.SetTextureScale("_MatcapMask", new Vector2(2.0f, 3.0f));
            source.SetTextureOffset("_MatcapMask", new Vector2(0.1f, 0.2f));

            var result = Convert(false);

            AssertColor(Color.white, GetAlbedo(result, 0.5f), "Albedo");
            Assert.AreEqual(expected >= 0.0f, result.UseDetail);
            if (result.UseDetail)
            {
                Assert.AreEqual(ToonStandardMaterialWrapper.DetailMapMode.Multiply, result.DetailMode);
                Assert.AreEqual(mask, result.DetailMask);
                Assert.AreEqual(ToonStandardMaterialWrapper.MaskChannel.G, result.DetailMaskChannel);
                Assert.AreEqual(new Vector2(2.0f, 3.0f), result.DetailMaskTextureScale);
                Assert.AreEqual(new Vector2(0.1f, 0.2f), result.DetailMaskTextureOffset);
                AssertColor(new Color(expected, expected, expected), SamplePixel(result.DetailTexture, 0.5f), "Detail texture");
            }
        }

        /// <summary>
        /// Test that a low intensity weakens an additive matcap without texture generation.
        /// </summary>
        [Test]
        public void NonBake_LowIntensity_WeakensAdditiveMatcap()
        {
            source.SetFloat("_MatcapReplace", 0.0f);
            source.SetFloat("_MatcapAdd", 1.0f);
            source.SetFloat("_MatcapIntensity", 0.3f);

            Assert.AreEqual(0.3f, Convert(false).MatcapStrength, 0.001f);
        }

        /// <summary>
        /// Test that the transparent part of the matcap texture has no effect in the generated matcap. Adding black or
        /// multiplying by white keeps the base color.
        /// </summary>
        /// <param name="slot">Matcap slot.</param>
        /// <param name="blend">Blend mode property without prefix.</param>
        /// <param name="alpha">Alpha of the matcap texture.</param>
        /// <param name="expectedMatcap">Expected brightness of the generated matcap.</param>
        /// <param name="expectedAlbedo">Expected brightness of the base color.</param>
        [TestCase(0, "Replace", 1.0f, 0.5f, 0.0f)]
        [TestCase(0, "Replace", 0.5f, 0.25f, 0.5f)]
        [TestCase(0, "Replace", 0.0f, 0.0f, 1.0f)]
        [TestCase(1, "Replace", 0.5f, 0.25f, 0.5f)]
        [TestCase(0, "Add", 1.0f, 0.5f, 1.0f)]
        [TestCase(0, "Add", 0.5f, 0.25f, 1.0f)]
        [TestCase(0, "Screen", 0.0f, 0.0f, 1.0f)]
        [TestCase(0, "Multiply", 1.0f, 0.5f, 1.0f)]
        [TestCase(0, "Multiply", 0.5f, 0.75f, 1.0f)]
        [TestCase(0, "Multiply", 0.0f, 1.0f, 1.0f)]
        [TestCase(1, "Multiply", 0.5f, 0.75f, 1.0f)]
        public void TransparentTexture_HasNoEffect(int slot, string blend, float alpha, float expectedMatcap, float expectedAlbedo)
        {
            var prefix = slot == 0 ? "_Matcap" : "_Matcap2";
            var gray = Mathf.LinearToGammaSpace(0.5f);
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatcapEnable", slot == 0 ? 1.0f : 0.0f);
            source.SetFloat("_Matcap2Enable", slot == 1 ? 1.0f : 0.0f);
            source.SetFloat(prefix + "Replace", 0.0f);
            source.SetFloat(prefix + blend, 1.0f);
            source.SetTexture(prefix, CreateSolidTexture(new Color(gray, gray, gray, alpha)));

            var result = Convert();

            Assert.AreEqual(1.0f, result.MatcapStrength, 0.001f);
            AssertColor(new Color(expectedMatcap, expectedMatcap, expectedMatcap), SamplePixel(result.Matcap, 0.5f), "Matcap");
            AssertColor(new Color(expectedAlbedo, expectedAlbedo, expectedAlbedo), GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the transparent part has no effect after the generated matcap is saved as a PNG asset, whose importer
        /// spreads the color of the opaque part into transparent pixels.
        /// </summary>
        /// <param name="blend">Blend mode property without prefix.</param>
        /// <param name="expected">Expected brightness of the transparent part.</param>
        [TestCase("Replace", 0.0f)]
        [TestCase("Multiply", 1.0f)]
        public void TransparentTexture_SavedAsPng_HasNoEffect(string blend, float expected)
        {
            // Transparent in the left half and opaque in the right half.
            var gray = Mathf.LinearToGammaSpace(0.5f);
            var texture = CreateSolidTexture(new Color(gray, gray, gray, 1.0f), 32);
            texture.SetPixels(0, 0, 16, 32, Enumerable.Repeat(new Color(gray, gray, gray, 0.0f), 16 * 32).ToArray());
            texture.Apply();
            source.name = "Poiyomi"; // The default name is the shader name, whose slash cannot be used in a file name.
            source.SetFloat("_MatcapReplace", 0.0f);
            source.SetFloat("_Matcap" + blend, 1.0f);
            source.SetTexture("_Matcap", texture);

            var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "VRCQuestToolsPoiyomiMatcapTest"));
            try
            {
                var matcap = Convert(texturesPath: folder).Matcap;

                Assert.IsTrue(AssetDatabase.Contains(matcap), "Matcap should be saved as an asset.");
                AssertColor(new Color(expected, expected, expected), SamplePixel(matcap, 0.25f), "Transparent part");
                AssertColor(new Color(0.5f, 0.5f, 0.5f), SamplePixel(matcap, 0.75f), "Opaque part");
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        /// <summary>
        /// Test that the base color is hidden by the average alpha of the matcap texture only in the mask.
        /// </summary>
        [Test]
        public void TransparentTexture_Masked_HidesBaseColorByAlpha()
        {
            source.mainTexture = CreateSolidTexture(Color.white, 32);
            source.SetTexture("_Matcap", CreateSolidTexture(new Color(1.0f, 1.0f, 1.0f, 0.5f)));
            source.SetTexture("_MatcapMask", CreateGreenMask());
            source.SetFloat("_MatcapMaskChannel", 1.0f); // G

            var result = Convert();

            AssertColor(new Color(0.5f, 0.5f, 0.5f), GetAlbedo(result, 0.75f), "Albedo in the mask");
            AssertColor(Color.white, GetAlbedo(result, 0.25f), "Albedo out of the mask");
        }

        /// <summary>
        /// Test that the average alpha of the matcap texture weakens the matcap without texture generation.
        /// </summary>
        /// <param name="blend">Blend mode property without prefix.</param>
        /// <param name="alpha">Alpha of the matcap texture.</param>
        [Test]
        public void TransparentTexture_NonBake_WeakensMatcap([Values("Replace", "Add", "Multiply")] string blend, [Values(0.0f, 0.25f, 1.0f)] float alpha)
        {
            source.SetFloat("_MatcapReplace", 0.0f);
            source.SetFloat("_Matcap" + blend, 0.5f);
            source.SetTexture("_Matcap", CreateSolidTexture(new Color(1.0f, 1.0f, 1.0f, alpha)));

            var result = Convert(false);

            var albedo = blend == "Replace" ? 1.0f - (0.5f * alpha) : 1.0f;
            Assert.AreEqual(0.5f * alpha, result.MatcapStrength, 0.005f);
            AssertColor(new Color(albedo, albedo, albedo), GetAlbedo(result, 0.5f), "Albedo");
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(expected[i], actual[i], TextureTolerance, $"{message}: expected {expected} but was {actual}.");
            }
        }

        // Gets the linear color of the albedo before the matcap is applied.
        private static Color GetAlbedo(ToonStandardMaterialWrapper material, float u)
        {
            var color = material.MainColor.linear;
            return material.MainTexture == null ? color : color * SamplePixel(material.MainTexture, u);
        }

        private static Color SamplePixel(Texture texture, float u)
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

        private ToonStandardMaterialWrapper Convert(bool generateTextures = true, string texturesPath = null)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateTextures,
                maxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useMatcap = true;

            Material result = null;
            new ToonStandardGenerator(settings, Texture2D.blackTexture, false).GenerateMaterial(new PoiyomiMaterial(source), UnityEditor.BuildTarget.Android, texturesPath != null, texturesPath ?? string.Empty, (mat) => { result = mat; }).WaitForCompletion();
            Assert.IsNotNull(result, "Generated material should not be null.");
            return new ToonStandardMaterialWrapper(Track(result));
        }

        // Black in the left half and white in the right half of the green channel. Other channels are white.
        private Texture2D CreateGreenMask()
        {
            var texture = Track(new Texture2D(32, 32, TextureFormat.RGBA32, false, true));
            for (var y = 0; y < texture.height; y++)
            {
                for (var x = 0; x < texture.width; x++)
                {
                    texture.SetPixel(x, y, x < texture.width / 2 ? Color.magenta : Color.white);
                }
            }
            texture.Apply();
            return texture;
        }

        private Texture2D CreateSolidTexture(Color color, int size = 4)
        {
            var texture = Track(new Texture2D(size, size, TextureFormat.RGBA32, false, false));
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply();
            return texture;
        }

        private T Track<T>(T obj)
            where T : Object
        {
            objects.Add(obj);
            return obj;
        }
    }
}
