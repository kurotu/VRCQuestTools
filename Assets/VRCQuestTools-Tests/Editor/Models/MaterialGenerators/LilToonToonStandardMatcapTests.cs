// <copyright file="LilToonToonStandardMatcapTests.cs" company="kurotu">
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
    /// Tests for the blend modes of lilToon matcap to Toon Standard conversion.
    /// </summary>
    public class LilToonToonStandardMatcapTests
    {
        // Block compression changes solid colors slightly.
        private const float TextureTolerance = 0.02f;

        private readonly List<Object> objects = new List<Object>();
        private Material source;

        /// <summary>
        /// Creates a lilToon material whose matcap replaces the main color.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            TestUtils.AssertIgnoreOnMissingShader("lilToon");
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");

            var version = AssetUtility.LilToonVersion;
            if (version < new SemVer(1, 10, 0) || version >= new SemVer(3, 0, 0))
            {
                Assert.Ignore($"lilToon version {version} is not supported.");
            }

            // A cached bake of the same material would hide what the bake produces now.
            CacheManager.Texture.Clear();

            source = Track(new Material(Shader.Find("lilToon")));
            source.SetFloat("_UseMatCap", 1.0f);
            source.SetFloat("_MatCapBlendMode", 0.0f);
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
        /// Test that the main color remains only as much as the matcap leaves it.
        /// </summary>
        /// <param name="generateTextures">Whether to generate textures.</param>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        /// <param name="blend">Matcap blend.</param>
        /// <param name="alpha">Alpha of the matcap color.</param>
        /// <param name="strength">Expected strength of the matcap.</param>
        [TestCase(true, true, 1.0f, 1.0f, 1.0f)]
        [TestCase(true, true, 0.5f, 1.0f, 0.5f)]
        [TestCase(true, true, 0.5f, 0.5f, 0.25f)]
        [TestCase(true, false, 1.0f, 1.0f, 1.0f)]
        [TestCase(true, false, 0.5f, 0.5f, 0.25f)]
        [TestCase(false, true, 0.5f, 0.5f, 0.25f)]
        [TestCase(false, false, 0.5f, 0.5f, 0.25f)]
        public void Normal_ReplacesMainColor(bool generateTextures, bool hasMainTexture, float blend, float alpha, float strength)
        {
            source.mainTexture = hasMainTexture ? CreateSolidTexture(Color.white) : null;
            source.SetFloat("_MatCapBlend", blend);
            source.SetColor("_MatCapColor", new Color(1.0f, 1.0f, 1.0f, alpha));

            var result = Convert(generateTextures);

            var rest = 1.0f - strength;
            Assert.AreEqual(ToonStandardMaterialWrapper.MatcapTypeMode.Additive, result.MatcapType);
            Assert.AreEqual(strength, result.MatcapStrength, 0.001f);
            AssertColor(new Color(rest, rest, rest), GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the main color is hidden only where the mask displays the matcap.
        /// </summary>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void Normal_Masked_HidesMainColorInMask(bool hasMainTexture)
        {
            source.mainTexture = hasMainTexture ? CreateSolidTexture(Color.white, 32) : null;
            source.SetTexture("_MatCapBlendMask", CreateMask());

            var result = Convert();

            AssertColor(Color.white, GetAlbedo(result, 0.25f), "Albedo out of the mask");
            AssertColor(Color.black, GetAlbedo(result, 0.75f), "Albedo in the mask");
        }

        /// <summary>
        /// Test that the detail map hides the main color only in the mask without texture generation.
        /// </summary>
        /// <param name="blend">Matcap blend.</param>
        /// <param name="mainStrength">Main color strength.</param>
        /// <param name="expected">Expected brightness of the main color in the mask.</param>
        [TestCase(1.0f, 0.0f, 0.0f)]
        [TestCase(0.5f, 0.0f, 0.5f)]
        [TestCase(1.0f, 0.5f, 0.25f)]
        [TestCase(0.5f, 1.0f, 0.75f)]
        public void Normal_Masked_NonBake_HidesMainColorInMask(float blend, float mainStrength, float expected)
        {
            var gray = Mathf.LinearToGammaSpace(0.5f);
            var mask = CreateMask();
            source.mainTexture = CreateSolidTexture(Color.white);
            source.mainTextureScale = new Vector2(2.0f, 3.0f);
            source.mainTextureOffset = new Vector2(0.1f, 0.2f);
            source.SetFloat("_MatCapBlend", blend);
            source.SetFloat("_MatCapMainStrength", mainStrength);
            source.SetTexture("_MatCapTex", CreateSolidTexture(new Color(gray, gray, gray)));
            source.SetTexture("_MatCapBlendMask", mask);
            source.SetTextureScale("_MatCapBlendMask", new Vector2(0.5f, 0.25f));

            var result = Convert(false);

            AssertColor(Color.white, GetAlbedo(result, 0.5f), "Albedo");
            Assert.IsTrue(result.UseDetail);
            Assert.AreEqual(ToonStandardMaterialWrapper.DetailMapMode.Multiply, result.DetailMode);
            Assert.AreEqual(mask, result.DetailMask);
            Assert.AreEqual(result.MatcapMaskChannel, result.DetailMaskChannel);
            Assert.AreEqual(new Vector2(1.0f, 0.75f), result.DetailMaskTextureScale);
            Assert.AreEqual(result.MatcapMaskTextureScale, result.DetailMaskTextureScale);
            Assert.AreEqual(result.MatcapMaskTextureOffset, result.DetailMaskTextureOffset);
            AssertColor(new Color(expected, expected, expected), SamplePixel(result.DetailTexture, 0.5f), "Detail texture");
        }

        /// <summary>
        /// Test that the detail map is not used when the matcap does not replace the main color in a mask.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="hasMask">Whether the matcap has a mask.</param>
        /// <param name="convertMatcap">Whether the conversion supports matcap.</param>
        [TestCase(0, false, true)]
        [TestCase(0, true, false)]
        [TestCase(1, true, true)]
        [TestCase(2, true, true)]
        [TestCase(3, true, true)]
        public void NoMaskedReplacement_NonBake_DoesNotUseDetail(int blendMode, bool hasMask, bool convertMatcap)
        {
            source.SetFloat("_MatCapBlendMode", blendMode);
            source.SetTexture("_MatCapBlendMask", hasMask ? CreateMask() : null);

            Assert.IsFalse(Convert(false, convertMatcap).UseDetail);
        }

        /// <summary>
        /// Test that the texture for the detail map is saved as an asset in manual conversion.
        /// </summary>
        [Test]
        public void Normal_Masked_NonBake_SavedAsPng()
        {
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatCapBlend", 0.5f);
            source.SetTexture("_MatCapBlendMask", CreateMask());

            var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "VRCQuestToolsMatcapTest"));
            try
            {
                var texture = Convert(false, texturesPath: folder).DetailTexture;

                Assert.IsTrue(AssetDatabase.Contains(texture), "Detail texture should be saved as an asset.");
                AssertColor(new Color(0.5f, 0.5f, 0.5f), SamplePixel(texture, 0.5f), "Detail texture");
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        /// <summary>
        /// Test that other blend modes and a disabled matcap do not darken the main color.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="useSourceMatcap">Whether the source uses matcap.</param>
        /// <param name="convertMatcap">Whether the conversion supports matcap.</param>
        [TestCase(0, false, true)]
        [TestCase(0, true, false)]
        [TestCase(1, true, true)]
        [TestCase(2, true, true)]
        [TestCase(3, true, true)]
        public void NoReplacement_KeepsMainColor(int blendMode, bool useSourceMatcap, bool convertMatcap)
        {
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_UseMatCap", useSourceMatcap ? 1.0f : 0.0f);
            source.SetFloat("_MatCapBlendMode", blendMode);

            AssertColor(Color.white, GetAlbedo(Convert(useMatcap: convertMatcap), 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the main color strength moves the matcap into the main color gradually.
        /// </summary>
        /// <param name="generateTextures">Whether to generate textures.</param>
        /// <param name="mainStrength">Main color strength.</param>
        [Test]
        public void Normal_MainStrength_MovesMatcapToMainColor([Values(true, false)] bool generateTextures, [Values(0.0f, 0.49f, 0.51f, 1.0f)] float mainStrength)
        {
            // The average color of the matcap is the same as its color.
            var gray = Mathf.LinearToGammaSpace(0.5f);
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatCapMainStrength", mainStrength);
            source.SetTexture("_MatCapTex", CreateSolidTexture(new Color(gray, gray, gray)));

            var result = Convert(generateTextures);

            var albedo = 0.5f * mainStrength;
            Assert.AreEqual(ToonStandardMaterialWrapper.MatcapTypeMode.Additive, result.MatcapType);
            Assert.AreEqual(1.0f - mainStrength, result.MatcapStrength, 0.001f);
            AssertColor(new Color(albedo, albedo, albedo), GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that a transparent matcap texture weakens the matcap and leaves the main color.
        /// </summary>
        /// <param name="mainStrength">Main color strength.</param>
        /// <param name="albedo">Expected brightness of the albedo.</param>
        [TestCase(0.0f, 0.75f)]
        [TestCase(1.0f, 0.875f)]
        public void Normal_TransparentTexture_LeavesMainColor(float mainStrength, float albedo)
        {
            var gray = Mathf.LinearToGammaSpace(0.5f);
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatCapMainStrength", mainStrength);
            source.SetTexture("_MatCapTex", CreateSolidTexture(new Color(gray, gray, gray, 0.25f)));

            var result = Convert();

            AssertColor(new Color(0.125f, 0.125f, 0.125f), SamplePixel(result.Matcap, 0.5f), "Matcap");
            AssertColor(new Color(albedo, albedo, albedo), GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the transparent part of the matcap texture has no effect in the generated matcap. Adding black or
        /// multiplying by white keeps the main color.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="alpha">Alpha of the matcap texture.</param>
        /// <param name="expected">Expected brightness of the generated matcap.</param>
        [TestCase(1, 1.0f, 0.5f)]
        [TestCase(1, 0.5f, 0.25f)]
        [TestCase(1, 0.0f, 0.0f)]
        [TestCase(2, 1.0f, 0.5f)]
        [TestCase(2, 0.5f, 0.25f)]
        [TestCase(2, 0.0f, 0.0f)]
        [TestCase(3, 1.0f, 0.5f)]
        [TestCase(3, 0.5f, 0.75f)]
        [TestCase(3, 0.0f, 1.0f)]
        public void TransparentTexture_HasNoEffect(int blendMode, float alpha, float expected)
        {
            var gray = Mathf.LinearToGammaSpace(0.5f);
            source.mainTexture = CreateSolidTexture(Color.white);
            source.SetFloat("_MatCapBlendMode", blendMode);
            source.SetTexture("_MatCapTex", CreateSolidTexture(new Color(gray, gray, gray, alpha)));

            var result = Convert();

            Assert.AreEqual(1.0f, result.MatcapStrength, 0.001f);
            AssertColor(new Color(expected, expected, expected), SamplePixel(result.Matcap, 0.5f), "Matcap");
            AssertColor(Color.white, GetAlbedo(result, 0.5f), "Albedo");
        }

        /// <summary>
        /// Test that the transparent part has no effect after the generated matcap is saved as a PNG asset, whose importer
        /// spreads the color of the opaque part into transparent pixels.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="expected">Expected brightness of the transparent part.</param>
        [TestCase(0, 0.0f)]
        [TestCase(1, 0.0f)]
        [TestCase(2, 0.0f)]
        [TestCase(3, 1.0f)]
        public void TransparentTexture_SavedAsPng_HasNoEffect(int blendMode, float expected)
        {
            // Transparent in the left half and opaque in the right half.
            var gray = Mathf.LinearToGammaSpace(0.5f);
            var texture = CreateSolidTexture(new Color(gray, gray, gray, 1.0f), 32);
            texture.SetPixels(0, 0, 16, 32, Enumerable.Repeat(new Color(gray, gray, gray, 0.0f), 16 * 32).ToArray());
            texture.Apply();
            source.SetFloat("_MatCapBlendMode", blendMode);
            source.SetTexture("_MatCapTex", texture);

            var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "VRCQuestToolsMatcapTest"));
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
        /// Test that the average alpha of the matcap texture weakens the matcap without texture generation.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Normal, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="alpha">Alpha of the matcap texture.</param>
        [Test]
        public void TransparentTexture_NonBake_WeakensMatcap([Values(0, 1, 2, 3)] int blendMode, [Values(0.0f, 0.25f, 1.0f)] float alpha)
        {
            source.SetFloat("_MatCapBlendMode", blendMode);
            source.SetFloat("_MatCapBlend", 0.5f);
            source.SetTexture("_MatCapTex", CreateSolidTexture(new Color(1.0f, 1.0f, 1.0f, alpha)));

            Assert.AreEqual(0.5f * alpha, Convert(false).MatcapStrength, 0.005f);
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

        private ToonStandardMaterialWrapper Convert(bool generateTextures = true, bool useMatcap = true, string texturesPath = null)
        {
            var settings = new ToonStandardConvertSettings
            {
                generateQuestTextures = generateTextures,
                maxTextureSize = TextureSizeLimit.Max256x256,
            };
            settings.SetAllFeatures(false);
            settings.useMatcap = useMatcap;

            Material result = null;
            new ToonStandardGenerator(settings, Texture2D.blackTexture, false).GenerateMaterial(new LilToonMaterial(source), UnityEditor.BuildTarget.Android, texturesPath != null, texturesPath ?? string.Empty, (mat) => { result = mat; }).WaitForCompletion();
            Assert.IsNotNull(result, "Generated material should not be null.");
            return new ToonStandardMaterialWrapper(Track(result));
        }

        // Black in the left half and white in the right half.
        private Texture2D CreateMask()
        {
            var texture = Track(new Texture2D(32, 32, TextureFormat.RGBA32, false, true));
            for (var y = 0; y < texture.height; y++)
            {
                for (var x = 0; x < texture.width; x++)
                {
                    texture.SetPixel(x, y, x < texture.width / 2 ? Color.black : Color.white);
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
