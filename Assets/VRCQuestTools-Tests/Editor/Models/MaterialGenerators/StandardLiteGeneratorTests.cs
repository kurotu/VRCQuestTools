// <copyright file="StandardLiteGeneratorTests.cs" company="kurotu">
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
    /// Tests for Standard Lite conversion.
    /// </summary>
    public class StandardLiteGeneratorTests
    {
        private static readonly Color ShadowColor = new Color(0.8f, 0.7f, 0.6f, 1.0f);

        /// <summary>
        /// Test that lilToon secondary textures are reported with the UV basis lilToon samples them with.
        /// </summary>
        [Test]
        public void LilToonMaterial_ReportsMainUVBasis()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetTextureScale("_BumpMap", new Vector2(2, 2));
            sourceMaterial.Object.SetTextureScale("_ShadowBorderMask", new Vector2(3, 3));
            sourceMaterial.Object.SetTextureScale("_MetallicGlossMap", new Vector2(4, 4));
            sourceMaterial.Object.SetTextureScale("_SmoothnessTex", new Vector2(5, 5));

            var lilMat = new LilToonMaterial(sourceMaterial.Object);
            var normalMapUV = ((INormalMapSource)lilMat).NormalMapUV;
            var occlusionMapUV = ((IOcclusionSource)lilMat).OcclusionMapUV;
            var metallicMapUV = ((IPhysicalSpecularSource)lilMat).PhysicalMetallicMapUV;
            var smoothnessMapUV = ((IPhysicalSpecularSource)lilMat).PhysicalSmoothnessMapUV;

            Assert.AreEqual(TextureUVBasis.MainUV, normalMapUV.Basis);
            Assert.AreEqual(new Vector2(2, 2), normalMapUV.Scale);
            Assert.AreEqual(TextureUVBasis.MainUV, occlusionMapUV.Basis);
            Assert.AreEqual(Vector2.one, occlusionMapUV.Scale, "lilToon ignores the AO map tiling.");
            Assert.AreEqual(TextureUVBasis.MainUV, metallicMapUV.Basis);
            Assert.AreEqual(new Vector2(4, 4), metallicMapUV.Scale);
            Assert.AreEqual(TextureUVBasis.MainUV, smoothnessMapUV.Basis);
            Assert.AreEqual(new Vector2(5, 5), smoothnessMapUV.Scale);
            Assert.AreEqual(TextureUVBasis.MeshUV0, ((IEmissionSource)lilMat).EmissionMapUV.Basis);
        }

        /// <summary>
        /// Test conversion without texture generation.
        /// </summary>
        [Test]
        public void GenerateMaterial_WithoutQuestTextures_CreatesStandardLiteMaterial()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var mainTexture = DisposableObject.New(new Texture2D(16, 16));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.SetTextureScale("_MainTex", new Vector2(2, 3));
            sourceMaterial.Object.SetTextureOffset("_MainTex", new Vector2(0.5f, 0.25f));

            var settings = new StandardLiteConvertSettings
            {
                generateQuestTextures = false,
            };
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.AreEqual(StandardLiteMaterialWrapper.ShaderName, result.Object.shader.name);
            Assert.AreEqual(mainTexture.Object, wrapper.Albedo);
            Assert.AreEqual(new Vector2(2, 3), wrapper.AlbedoTextureScale);
            Assert.AreEqual(new Vector2(0.5f, 0.25f), wrapper.AlbedoTextureOffset);
            Assert.IsFalse(result.Object.IsKeywordEnabled("DISABLE_VERTEX_COLORING"), "The fragment-only keyword garbles Standard Lite rendering.");
            Assert.IsFalse(wrapper.Emission);
        }

        /// <summary>
        /// Test that constant emission is kept without texture generation.
        /// </summary>
        [Test]
        public void GenerateMaterial_WithoutQuestTextures_KeepsConstantEmission()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            var emissionColor = new Color(0.5f, 0.25f, 0.0f, 1.0f);
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseEmission", 1);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetColor("_EmissionColor", emissionColor);

            var settings = new StandardLiteConvertSettings
            {
                generateQuestTextures = false,
            };
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsTrue(wrapper.Emission, "Constant color emission should be kept.");
            Assert.AreEqual(emissionColor.r, wrapper.EmissionColor.linear.r, 1e-3f);
            Assert.AreEqual(emissionColor.g, wrapper.EmissionColor.linear.g, 1e-3f);
            Assert.AreEqual(sourceMaterial.Object.color, wrapper.AlbedoColor);
        }

        /// <summary>
        /// Test that the source's minimum brightness, which Standard Lite does not have, changes neither emission nor albedo.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void GenerateMaterial_MinimumBrightnessWithoutEmission_DoesNotUseEmission(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var mainTexture = DisposableObject.New(new Texture2D(16, 16));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.SetFloat("_LightMinLimit", 0.2f);
            sourceMaterial.Object.SetFloat("_UseEmission", 0);

            var settings = CreateSettings();
            settings.generateQuestTextures = generateQuestTextures;
            settings.useEmission = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsNotNull(wrapper.Albedo);
            Assert.AreEqual(Color.white, wrapper.AlbedoColor);
            Assert.IsFalse(wrapper.Emission);
            Assert.IsNull(wrapper.EmissionMap);
        }

        /// <summary>
        /// Test that the emission map is baked into its own texture.
        /// </summary>
        [Test]
        public void GenerateMaterial_EmissionMap_BakesEmission()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var mainTexture = DisposableObject.New(new Texture2D(16, 16));
            using var emissionMap = DisposableObject.New(new Texture2D(16, 16));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.SetFloat("_UseEmission", 1);
            sourceMaterial.Object.SetTexture("_EmissionMap", emissionMap.Object);

            var settings = CreateSettings();
            settings.useEmission = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsTrue(wrapper.Emission);
            Assert.IsNotNull(wrapper.EmissionMap);
            Assert.AreNotSame(wrapper.Albedo, wrapper.EmissionMap, "Emission should be baked into its own texture.");
            Assert.AreEqual(Color.white, wrapper.EmissionColor);
            Assert.AreEqual(Color.white, wrapper.AlbedoColor);
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, result.Object.globalIlluminationFlags, "Emission GI should be Realtime so that the SDK ShaderGUI keeps _EMISSION for animated emission.");
        }

        /// <summary>
        /// Test that emission stays enabled for a black emission color, so that it can be animated from black.
        /// </summary>
        /// <param name="generateQuestTextures">Whether to generate textures.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void GenerateMaterial_BlackEmissionColor_KeepsEmissionEnabled(bool generateQuestTextures)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseEmission", 1);
            sourceMaterial.Object.SetTexture("_EmissionMap", null);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.black);

            var settings = CreateSettings();
            settings.generateQuestTextures = generateQuestTextures;
            settings.useEmission = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsTrue(wrapper.Emission);
            Assert.AreEqual(Color.black, wrapper.EmissionColor);
        }

        /// <summary>
        /// Test that metallic, occlusion and smoothness are packed into one texture as Standard Lite expects,
        /// and that Reflection Color, which only tints lilToon's specular, is not baked into them.
        /// </summary>
        [Test]
        public void GenerateMaterial_SpecularAndOcclusion_PacksMetallicOcclusionSmoothness()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var metallicMap = DisposableObject.New(CreateLinearTexture(0.5f));
            using var smoothnessMap = DisposableObject.New(CreateLinearTexture(0.25f));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetColor("_ReflectionColor", new Color(0.2f, 0.2f, 0.2f, 0.5f));
            sourceMaterial.Object.SetFloat("_Metallic", 0.7f);
            sourceMaterial.Object.SetFloat("_Smoothness", 0.4f);
            sourceMaterial.Object.SetTexture("_MetallicGlossMap", metallicMap.Object);
            sourceMaterial.Object.SetTexture("_SmoothnessTex", smoothnessMap.Object);
            sourceMaterial.Object.SetFloat("_UseShadow", 1);
            sourceMaterial.Object.SetTexture("_ShadowBorderMask", Texture2D.whiteTexture);

            // Scale 0 and offset 1 remap every AO value to white regardless of color space conversion.
            sourceMaterial.Object.SetVector("_ShadowAOShift", new Vector4(0.0f, 1.0f, 1.0f, 0.0f));

            var settings = CreateSettings();
            settings.useSpecular = true;
            settings.useOcclusion = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            // lilToon's and Standard Lite's _Metallic are both [Gamma] properties, so the value is kept.
            Assert.AreEqual(0.7f, wrapper.Metallic, 1e-4f);
            Assert.AreEqual(0.4f, wrapper.Smoothness, 1e-5f);
            Assert.IsNotNull(wrapper.MetallicSmoothnessMap);
            Assert.AreSame(wrapper.MetallicSmoothnessMap, wrapper.OcclusionMap, "One texture should serve both slots.");

            var sample = SampleCenterPixel((Texture2D)wrapper.MetallicSmoothnessMap);
            Assert.AreEqual(0.5f, sample.r, 0.05f, "R should be the metallic map.");
            Assert.GreaterOrEqual(sample.g, 0.99f, "G should be occlusion.");
            Assert.AreEqual(0.25f, sample.a, 0.05f, "A should be the smoothness map.");
        }

        /// <summary>
        /// Test that lilToon's shadow contrast, which multiplies the shadow color by the main color, does not make the
        /// occlusion black, because Standard Lite has no shadow tint.
        /// </summary>
        /// <param name="contrast">Shadow contrast.</param>
        /// <param name="hasMainTexture">Whether the source has a main texture.</param>
        [Test]
        public void GenerateMaterial_ShadowContrast_OcclusionIncludesMainColor([Values(0.5f, 1.0f)] float contrast, [Values] bool hasMainTexture)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(CreateShadowMaterial(Texture2D.blackTexture, contrast));
            var mainColor = new Color(0.9f, 0.6f, 0.3f, 1.0f);
            sourceMaterial.Object.color = mainColor;
            sourceMaterial.Object.mainTexture = hasMainTexture ? Texture2D.whiteTexture : null;

            // Emission is folded into the albedo when it is not converted, but lilToon does not tint shadows with it.
            sourceMaterial.Object.SetFloat("_UseEmission", 1);
            sourceMaterial.Object.SetColor("_EmissionColor", Color.white);

            var settings = CreateSettings();
            settings.useOcclusion = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            // Ratio of the brightness of the shadow to the main color.
            var albedo = mainColor.linear;
            var shadow = ShadowColor.linear * Color.Lerp(Color.white, albedo, contrast);
            var expected = Utils.ColorUtility.GetRec709Grayscale(shadow * albedo) / Utils.ColorUtility.GetRec709Grayscale(albedo);
            Assert.AreEqual(1.0f, wrapper.OcclusionStrength);
            Assert.AreEqual(expected, SampleCenterPixel((Texture2D)wrapper.OcclusionMap).g, 0.02f);
        }

        /// <summary>
        /// Test that the main color in the occlusion is aligned with the main texture, whose tiling Standard Lite applies to every
        /// texture, and that black pixels do not break it.
        /// </summary>
        [Test]
        public void GenerateMaterial_ShadowContrast_OcclusionAlignsWithMainTexture()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            // Left half black, right half white.
            const int size = 64;
            using var mainTexture = DisposableObject.New(new Texture2D(size, size, TextureFormat.RGBA32, false));
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    mainTexture.Object.SetPixel(x, y, x < size / 2 ? Color.black : Color.white);
                }
            }
            mainTexture.Object.Apply();

            using var aoMap = DisposableObject.New(new Texture2D(size / 2, size / 2, TextureFormat.RGBA32, false, true));
            aoMap.Object.SetPixels(new Color[size / 2 * size / 2]);
            aoMap.Object.Apply();

            using var sourceMaterial = DisposableObject.New(CreateShadowMaterial(aoMap.Object, 1.0f));
            sourceMaterial.Object.mainTexture = mainTexture.Object;
            sourceMaterial.Object.mainTextureScale = new Vector2(2, 2);

            var settings = CreateSettings();
            settings.useOcclusion = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var occlusionMap = (Texture2D)new StandardLiteMaterialWrapper(result.Object).OcclusionMap;

            Assert.AreEqual(0.0f, SamplePixel(occlusionMap, occlusionMap.width / 4, occlusionMap.height / 2).g, 0.02f, "Black albedo.");
            Assert.AreEqual(Utils.ColorUtility.GetRec709Grayscale(ShadowColor.linear), SamplePixel(occlusionMap, occlusionMap.width * 3 / 4, occlusionMap.height / 2).g, 0.02f, "White albedo.");
        }

        /// <summary>
        /// Test that a map with its own tiling is resampled into the main texture's UV space, which Standard Lite samples every texture with.
        /// </summary>
        [Test]
        public void GenerateMaterial_TiledMetallicMap_RemapsToMainTextureSpace()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            // Left half 0, right half 1. The halves are wide enough to sample pixels whose filter footprint and compression
            // block do not reach the edges, because anisotropic filtering at the edges depends on the graphics driver.
            const int size = 64;
            using var metallicMap = DisposableObject.New(new Texture2D(size, size, TextureFormat.RGBA32, false, true));
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var v = x < size / 2 ? 0.0f : 1.0f;
                    pixels[(y * size) + x] = new Color(v, v, v, v);
                }
            }
            metallicMap.Object.SetPixels(pixels);
            metallicMap.Object.Apply();

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetTexture("_MetallicGlossMap", metallicMap.Object);
            sourceMaterial.Object.SetTextureScale("_MetallicGlossMap", new Vector2(2, 1));

            var settings = CreateSettings();
            settings.useSpecular = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsNotNull(wrapper.MetallicSmoothnessMap);
            Assert.AreEqual(Vector2.one, wrapper.AlbedoTextureScale);
            var packed = (Texture2D)wrapper.MetallicSmoothnessMap;
            Assert.AreEqual(size, packed.width);

            // lilToon samples the map at u * 2, so the half at u = 0.25-0.5 reads the right half of the map.
            Assert.AreEqual(1.0f, SamplePixel(packed, size * 3 / 8, size / 2).r, 0.05f);
            Assert.AreEqual(0.0f, SamplePixel(packed, size * 5 / 8, size / 2).r, 0.05f);
        }

        /// <summary>
        /// Test that lilToon's Apply Specular and Apply Reflection decide Standard Lite's highlights and reflections.
        /// </summary>
        /// <param name="applySpecular">lilToon _ApplySpecular.</param>
        /// <param name="applyReflection">lilToon _ApplyReflection.</param>
        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        public void GenerateMaterial_ApplyFlags_ControlHighlightsAndReflections(int applySpecular, int applyReflection)
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetFloat("_ApplySpecular", applySpecular);
            sourceMaterial.Object.SetFloat("_ApplyReflection", applyReflection);

            var settings = CreateSettings();
            settings.useSpecular = true;
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.AreEqual(applySpecular == 1, wrapper.SpecularHighlights);
            Assert.AreEqual(applyReflection == 1, wrapper.GlossyReflections);
            Assert.AreEqual(applySpecular != 1, result.Object.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF"));
            Assert.AreEqual(applyReflection != 1, result.Object.IsKeywordEnabled("_GLOSSYREFLECTIONS_OFF"));
            Assert.IsNull(wrapper.MetallicSmoothnessMap, "No map should be generated without metallic and smoothness textures.");
        }

        /// <summary>
        /// Test that disabled features are not converted.
        /// </summary>
        [Test]
        public void GenerateMaterial_FeaturesDisabled_SkipsMaps()
        {
            if (!IsLilToonTestEnvironmentAvailable())
            {
                return;
            }

            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("lilToon")));
            sourceMaterial.Object.SetFloat("_UseReflection", 1);
            sourceMaterial.Object.SetFloat("_UseShadow", 1);
            sourceMaterial.Object.SetTexture("_ShadowBorderMask", Texture2D.whiteTexture);

            var settings = CreateSettings();
            using var result = DisposableObject.New(GenerateMaterial(sourceMaterial.Object, settings));
            var wrapper = new StandardLiteMaterialWrapper(result.Object);

            Assert.IsNull(wrapper.MetallicSmoothnessMap);
            Assert.IsNull(wrapper.OcclusionMap);
            Assert.AreEqual(0.0f, wrapper.Metallic);
            Assert.AreEqual(0.0f, wrapper.Smoothness);
            Assert.IsFalse(wrapper.SpecularHighlights);
            Assert.IsFalse(wrapper.GlossyReflections);
        }

        /// <summary>
        /// Test that materials without source feature interfaces are converted with their albedo only.
        /// </summary>
        [Test]
        public void GenerateMaterial_UnsupportedShader_ConvertsAlbedo()
        {
            using var mainTexture = DisposableObject.New(new Texture2D(16, 16));
            using var sourceMaterial = DisposableObject.New(new Material(Shader.Find("Standard")));
            sourceMaterial.Object.mainTexture = mainTexture.Object;

            var settings = CreateSettings();
            settings.useEmission = true;

            var wrapper = new MaterialWrapperBuilder().Build(sourceMaterial.Object);
            Material resultMat = null;
            new StandardLiteGenerator(settings).GenerateMaterial(wrapper, UnityEditor.BuildTarget.Android, false, string.Empty, (m) => resultMat = m).WaitForCompletion();
            using var result = DisposableObject.New(resultMat);
            var resultWrapper = new StandardLiteMaterialWrapper(resultMat);

            Assert.AreEqual(StandardLiteMaterialWrapper.ShaderName, resultMat.shader.name);
            Assert.IsNotNull(resultWrapper.Albedo);
            Assert.IsFalse(resultWrapper.Emission);
        }

        private static StandardLiteConvertSettings CreateSettings()
        {
            return new StandardLiteConvertSettings
            {
                generateQuestTextures = true,
                maxTextureSize = TextureSizeLimit.NoLimit,
                maskMaxTextureSize = TextureSizeLimit.NoLimit,
                useNormalMap = false,
                useEmission = false,
                useOcclusion = false,
                useSpecular = false,
            };
        }

        /// <summary>
        /// Creates a lilToon material which is fully lit without the AO map, so the occlusion is the brightness of the shadow.
        /// </summary>
        private static Material CreateShadowMaterial(Texture2D aoMap, float contrast)
        {
            var material = new Material(Shader.Find("lilToon"));
            material.SetFloat("_UseShadow", 1);
            material.SetTexture("_ShadowBorderMask", aoMap);
            material.SetFloat("_ShadowMainStrength", contrast);
            material.SetFloat("_ShadowBorder", 0.2f);
            material.SetFloat("_Shadow2ndBorder", 0.1f);
            material.SetColor("_ShadowColor", ShadowColor);
            material.SetColor("_Shadow2ndColor", ShadowColor);
            material.SetColor("_Shadow3rdColor", new Color(0, 0, 0, 0));
            material.SetColor("_ShadowBorderColor", Color.black);
            return material;
        }

        private static Texture2D CreateLinearTexture(float value)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            var pixels = new Color[4 * 4];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color(value, value, value, value);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Material GenerateMaterial(Material sourceMaterial, StandardLiteConvertSettings settings)
        {
            var lilMat = new LilToonMaterial(sourceMaterial);
            Material resultMat = null;
            new StandardLiteGenerator(settings).GenerateMaterial(lilMat, UnityEditor.BuildTarget.Android, false, string.Empty, (mat) =>
            {
                resultMat = mat;
            }).WaitForCompletion();
            Assert.IsNotNull(resultMat, "Generated material should not be null.");
            Assert.AreEqual(StandardLiteMaterialWrapper.ShaderName, resultMat.shader.name);
            return resultMat;
        }

        private static bool IsLilToonTestEnvironmentAvailable()
        {
            if (!AssetUtility.IsLilToonImported())
            {
                Assert.Ignore("lilToon is not installed.");
                return false;
            }

            var lilToonVersion = AssetUtility.LilToonVersion;
            if (lilToonVersion < new SemVer(1, 10, 0) || lilToonVersion >= new SemVer(3, 0, 0))
            {
                Assert.Ignore($"lilToon version {lilToonVersion} is not supported.");
                return false;
            }

            if (Shader.Find(StandardLiteMaterialWrapper.ShaderName) == null)
            {
                Assert.Ignore("Standard Lite shader not available.");
                return false;
            }

            if (Shader.Find("lilToon") == null)
            {
                Assert.Ignore("lilToon shader not available.");
                return false;
            }

            return true;
        }

        private static Color SampleCenterPixel(Texture2D texture)
        {
            return SamplePixel(texture, texture.width / 2, texture.height / 2);
        }

        private static Color SamplePixel(Texture2D texture, int x, int y)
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
                    return readable.GetPixel(x, y);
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
