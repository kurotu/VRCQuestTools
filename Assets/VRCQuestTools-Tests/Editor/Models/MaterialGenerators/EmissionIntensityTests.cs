// <copyright file="EmissionIntensityTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Tests that the converted materials emit the light which the source materials emit. Every color is compared in linear
    /// space, as the shaders receive it.
    /// </summary>
    public class EmissionIntensityTests
    {
        private const string PoiyomiShaderName = ".poiyomi/Poiyomi Toon";
        private const float Tolerance = 0.03f;

        private readonly List<Object> disposables = new List<Object>();

        /// <summary>
        /// Emission patterns of the source.
        /// </summary>
        public enum Bake
        {
            /// <summary>
            /// Untextured emission converted with texture generation, which needs no emission map.
            /// </summary>
            Constant,

            /// <summary>
            /// Textured emission converted with texture generation, which bakes an emission map.
            /// </summary>
            EmissionMap,

            /// <summary>
            /// Untextured emission converted without texture generation.
            /// </summary>
            NoTextureGeneration,
        }

        /// <summary>
        /// Clears the texture cache so that every case runs the texture bakes.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            CacheManager.Texture.Clear();
        }

        /// <summary>
        /// Destroys the objects which the test made.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var obj in disposables)
            {
                if (obj != null && !AssetDatabase.Contains(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            disposables.Clear();
        }

        /// <summary>
        /// Test that Toon Standard keeps the emission of lilToon up to intensity 2.
        /// </summary>
        /// <param name="bake">Emission pattern.</param>
        /// <param name="r">Red of the source.</param>
        [Test]
        public void LilToon_ToonStandard(
            [Values] Bake bake,
            [Values(0.5f, 1.0f, 1.5f, 4.0f)] float r)
        {
            IgnoreIfLilToonIsUnavailable();
            var color = new Color(r, r * 0.25f, 0.0f, 1.0f);
            var source = CreateLilToon(color, bake == Bake.EmissionMap ? CreateTexture(Color.white) : null);

            var emission = GetToonStandardEmission(Convert(source, CreateToonStandardSettings(bake != Bake.NoTextureGeneration)));

            AssertEmission(color * Mathf.Min(1.0f, 2.0f / r), emission);
        }

        /// <summary>
        /// Test that Standard Lite keeps the emission of lilToon up to intensity 1.
        /// </summary>
        /// <param name="bake">Emission pattern.</param>
        /// <param name="r">Red of the source.</param>
        [Test]
        public void LilToon_StandardLite(
            [Values] Bake bake,
            [Values(0.5f, 1.0f, 4.0f)] float r)
        {
            IgnoreIfLilToonIsUnavailable();
            var color = new Color(r, r * 0.25f, 0.0f, 1.0f);
            var source = CreateLilToon(color, bake == Bake.EmissionMap ? CreateTexture(Color.white) : null);

            var emission = GetStandardLiteEmission(Convert(source, new StandardLiteConvertSettings { generateQuestTextures = bake != Bake.NoTextureGeneration }));

            AssertEmission(color * Mathf.Min(1.0f, 1.0f / r), emission);
        }

        /// <summary>
        /// Test that a dark emission map brightened by an HDR color stays bright.
        /// </summary>
        [Test]
        public void LilToon_DarkEmissionMapWithHdrColor()
        {
            IgnoreIfLilToonIsUnavailable();
            var dark = new Color(0.4f, 0.2f, 0.1f, 1.0f);
            var source = CreateLilToon(new Color(5.0f, 5.0f, 5.0f, 1.0f), CreateTexture(dark));
            var expected = dark.linear * 5.0f;

            AssertEmission(expected, GetToonStandardEmission(Convert(source, CreateToonStandardSettings(true))), "Toon Standard");
            AssertEmission(expected, GetStandardLiteEmission(Convert(source, new StandardLiteConvertSettings())), "Standard Lite");
        }

        /// <summary>
        /// Test that the ratio of two emission layers which are baked into one emission map is kept.
        /// </summary>
        [Test]
        public void LilToon_TwoLayersKeepRatio()
        {
            IgnoreIfLilToonIsUnavailable();
            var source = CreateLilToon(new Color(1.6f, 0.4f, 0.0f, 1.0f), CreateTexture(Color.white));
            source.SetFloat("_UseEmission2nd", 1);
            source.SetColor("_Emission2ndColor", new Color(0.0f, 0.2f, 0.4f, 1.0f));

            var emission = GetToonStandardEmission(Convert(source, CreateToonStandardSettings(true)));

            AssertEmission(new Color(1.6f, 0.6f, 0.4f), emission);
        }

        /// <summary>
        /// Test that the alpha of the 2nd emission weakens it, in an emission map and in the main texture.
        /// </summary>
        /// <param name="colorAlpha">Alpha of the 2nd emission color.</param>
        /// <param name="maskAlpha">Alpha of the 2nd emission mask.</param>
        [TestCase(0.5f, 1.0f)]
        [TestCase(1.0f, 0.5f)]
        [TestCase(0.0f, 1.0f)]
        public void LilToon_Emission2ndAlpha(float colorAlpha, float maskAlpha)
        {
            IgnoreIfLilToonIsUnavailable();
            var color1st = new Color(0.4f, 0.0f, 0.0f, 1.0f);
            var color2nd = new Color(0.2f, 0.4f, 0.8f, colorAlpha);
            var source = CreateLilToon(color1st, CreateTexture(Color.white));
            source.color = Color.black;
            source.SetFloat("_UseEmission2nd", 1);
            source.SetColor("_Emission2ndColor", color2nd);
            source.SetTexture("_Emission2ndBlendMask", CreateTexture(new Color(1.0f, 1.0f, 1.0f, maskAlpha)));
            var expected = color1st + (color2nd * colorAlpha * maskAlpha);

            AssertEmission(expected, GetToonStandardEmission(Convert(source, CreateToonStandardSettings(true))), "Toon Standard");
            AssertEmission(expected, SampleLinear(Convert(source, new ToonLitConvertSettings { generateQuestTextures = true, mainTextureBrightness = 1.0f }).mainTexture), "Toon Lit");
        }

        /// <summary>
        /// Test that the blend of an emission layer is how much the layer covers what is below it, in every blend mode.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: normal, 1: add, 2: screen, 3: multiply).</param>
        /// <param name="blend">Blend of the layer.</param>
        [Test]
        public void LilToon_EmissionBlend(
            [Values(0, 1, 2, 3)] int blendMode,
            [Values(0.0f, 0.5f, 1.0f)] float blend)
        {
            IgnoreIfLilToonIsUnavailable();
            var below = new Color(0.6f, 0.4f, 0.1f, 1.0f);
            var color = new Color(0.1f, 0.5f, 0.3f, 1.0f);
            var blendedColors = new[] { color, below + color, below + color - (below * color), below * color };
            var expected = Color.Lerp(below, blendedColors[blendMode], blend);
            var toonLit = new ToonLitConvertSettings { generateQuestTextures = true, mainTextureBrightness = 1.0f };

            // The 1st emission covers the main color. Only Toon Lit can represent it, because the others add the emission.
            var source = CreateLilToon(color, null);
            source.mainTexture = CreateTexture(below.gamma);
            source.SetFloat("_EmissionBlendMode", blendMode);
            source.SetFloat("_EmissionBlend", blend);
            AssertEmission(expected, SampleLinear(Convert(source, toonLit).mainTexture), "1st, Toon Lit");

            // The 2nd emission covers the 1st emission.
            source = CreateLilToon(below, null);
            source.color = Color.black;
            source.SetFloat("_UseEmission2nd", 1);
            source.SetColor("_Emission2ndColor", color);
            source.SetFloat("_Emission2ndBlendMode", blendMode);
            source.SetFloat("_Emission2ndBlend", blend);
            source.SetFloat("_Emission2ndMainStrength", 0.0f);
            AssertEmission(expected, SampleLinear(Convert(source, toonLit).mainTexture), "2nd, Toon Lit");
            AssertEmission(expected, GetToonStandardEmission(Convert(source, CreateToonStandardSettings(true))), "2nd, Toon Standard");
            AssertEmission(expected, GetStandardLiteEmission(Convert(source, new StandardLiteConvertSettings())), "2nd, Standard Lite");
        }

        /// <summary>
        /// Test that an emission layer which multiplies the main color does not glow, and darkens the main texture.
        /// </summary>
        /// <param name="layer">Name of the emission layer in the shader properties.</param>
        /// <param name="hasMainTexture">Whether the main color comes from the main texture.</param>
        /// <param name="generateTextures">Whether to generate textures.</param>
        [Test]
        public void LilToon_MultiplyEmissionDoesNotGlow(
            [Values("Emission", "Emission2nd")] string layer,
            [Values] bool hasMainTexture,
            [Values] bool generateTextures)
        {
            IgnoreIfLilToonIsUnavailable();
            var mainColor = new Color(0.6f, 0.4f, 0.1f, 1.0f);
            var color = new Color(0.1f, 0.5f, 0.3f, 1.0f);
            var source = CreateLilToon(Color.black, null);
            if (hasMainTexture)
            {
                source.mainTexture = CreateTexture(mainColor.gamma);
            }
            else
            {
                source.color = mainColor.gamma;
            }
            source.SetFloat("_UseEmission", 0);
            source.SetFloat($"_Use{layer}", 1);
            source.SetColor($"_{layer}Color", color);
            source.SetFloat($"_{layer}BlendMode", 3);
            source.SetFloat($"_{layer}MainStrength", 0.0f);

            var toonStandard = Convert(source, CreateToonStandardSettings(generateTextures));
            AssertEmission(Color.black, GetToonStandardEmission(toonStandard), "Toon Standard");

            var standardLite = Convert(source, new StandardLiteConvertSettings { generateQuestTextures = generateTextures });
            Assert.IsFalse(new StandardLiteMaterialWrapper(standardLite).Emission);
            if (generateTextures)
            {
                AssertEmission(mainColor * color, SampleLinear(toonStandard.mainTexture), "Toon Standard main texture");
                AssertEmission(mainColor * color, SampleLinear(standardLite.mainTexture), "Standard Lite main texture");
            }
        }

        /// <summary>
        /// Test that the main color of a material without a main texture keeps its brightness when it is baked.
        /// </summary>
        /// <param name="useEmission">Whether the source has a black emission.</param>
        [Test]
        public void LilToon_ToonLit_KeepsMainColorWithoutMainTexture([Values] bool useEmission)
        {
            IgnoreIfLilToonIsUnavailable();
            var mainColor = new Color(0.6f, 0.4f, 0.1f, 1.0f);
            var source = CreateLilToon(Color.black, null);
            source.color = mainColor.gamma;
            source.SetFloat("_UseEmission", useEmission ? 1 : 0);

            AssertEmission(mainColor, SampleLinear(Convert(source, new ToonLitConvertSettings { generateQuestTextures = true, mainTextureBrightness = 1.0f }).mainTexture));
        }

        /// <summary>
        /// Test that the 2nd emission is used without texture generation when the 1st emission does not glow.
        /// </summary>
        [Test]
        public void LilToon_NoTextureGeneration_SkipsMultiplyEmission()
        {
            IgnoreIfLilToonIsUnavailable();
            var color2nd = new Color(0.1f, 0.5f, 0.3f, 1.0f);
            var source = CreateLilToon(Color.white, null);
            source.SetFloat("_EmissionBlendMode", 3);
            source.SetFloat("_UseEmission2nd", 1);
            source.SetColor("_Emission2ndColor", color2nd);
            source.SetFloat("_Emission2ndMainStrength", 0.0f);

            AssertEmission(color2nd, GetToonStandardEmission(Convert(source, CreateToonStandardSettings(false))));
        }

        /// <summary>
        /// Test that the alpha of the main texture does not weaken an emission which multiplies the main color.
        /// </summary>
        /// <param name="layer">Name of the emission layer in the shader properties.</param>
        /// <param name="mainStrength">Main color strength of the emission.</param>
        [Test]
        public void LilToon_EmissionIgnoresMainTextureAlpha(
            [Values("Emission", "Emission2nd")] string layer,
            [Values(0.5f, 1.0f)] float mainStrength)
        {
            IgnoreIfLilToonIsUnavailable();
            var mainColor = new Color(0.5f, 0.5f, 0.5f, 0.3f);
            var source = CreateLilToon(Color.black, null);
            source.mainTexture = CreateTexture(mainColor);
            source.SetFloat("_UseEmission", 0);
            source.SetFloat($"_Use{layer}", 1);
            source.SetColor($"_{layer}Color", Color.white);
            source.SetFloat($"_{layer}MainStrength", mainStrength);
            var expected = Color.Lerp(Color.white, mainColor.linear, mainStrength);

            AssertEmission(expected, GetToonStandardEmission(Convert(source, CreateToonStandardSettings(true))), "Toon Standard");
            AssertEmission(mainColor.linear + expected, SampleLinear(Convert(source, new ToonLitConvertSettings { generateQuestTextures = true, mainTextureBrightness = 1.0f }).mainTexture), "Toon Lit");
        }

        /// <summary>
        /// Test that an emission color multiplied by the main color is multiplied in linear space.
        /// </summary>
        [Test]
        public void LilToon_NoTextureGeneration_MainColorTintsHdrEmission()
        {
            IgnoreIfLilToonIsUnavailable();
            var mainColor = new Color(1.0f, 0.5f, 0.25f, 1.0f);
            var source = CreateLilToon(new Color(1.5f, 1.5f, 1.5f, 1.0f), null);
            source.color = mainColor;
            source.SetFloat("_EmissionMainStrength", 1.0f);

            var emission = GetToonStandardEmission(Convert(source, CreateToonStandardSettings(false)));

            AssertEmission(mainColor.linear * 1.5f, emission);
        }

        /// <summary>
        /// Test that Toon Standard keeps the emission of Poiyomi up to intensity 2, and Standard Lite keeps it up to 1.
        /// </summary>
        /// <param name="bake">Emission pattern.</param>
        /// <param name="r">Red of the source color.</param>
        /// <param name="strength">Emission strength of the source.</param>
        [Test]
        public void Poiyomi(
            [Values] Bake bake,
            [Values(0.5f, 1.5f)] float r,
            [Values(1.0f, 3.0f)] float strength)
        {
            if (!AssetUtility.IsPoiyomiImported())
            {
                Assert.Ignore("Poiyomi is not installed.");
            }
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
            var color = new Color(r, r * 0.25f, 0.0f, 1.0f);
            var source = Track(new Material(Shader.Find(PoiyomiShaderName)));
            source.SetFloat("_EnableEmission", 1);
            source.SetColor("_EmissionColor", color);
            source.SetFloat("_EmissionStrength", strength);
            source.SetTexture("_EmissionMap", bake == Bake.EmissionMap ? CreateTexture(Color.white) : null);
            var generateTextures = bake != Bake.NoTextureGeneration;
            var intensity = r * strength;

            var toonStandard = GetToonStandardEmission(Convert(source, CreateToonStandardSettings(generateTextures)));
            AssertEmission(color * strength * Mathf.Min(1.0f, 2.0f / intensity), toonStandard, "Toon Standard");

            var standardLite = GetStandardLiteEmission(Convert(source, new StandardLiteConvertSettings { generateQuestTextures = generateTextures }));
            AssertEmission(color * strength * Mathf.Min(1.0f, 1.0f / intensity), standardLite, "Standard Lite");
        }

        /// <summary>
        /// Test that the emission color of Unity Standard, which has no [HDR] attribute, is linearized when it is baked into
        /// the main texture.
        /// </summary>
        [Test]
        public void Standard_ToonLit()
        {
            var color = new Color(0.5f, 0.25f, 0.0f, 1.0f);
            var source = Track(new Material(Shader.Find("Standard")));
            source.color = Color.black;
            source.EnableKeyword("_EMISSION");
            source.SetColor("_EmissionColor", color);

            var result = Convert(source, new ToonLitConvertSettings { generateQuestTextures = true, mainTextureBrightness = 1.0f });

            AssertEmission(color.linear, SampleLinear(result.mainTexture));
        }

        /// <summary>
        /// Test that the emission color of the standard particle shader, which has no [HDR] attribute, is linearized when it is
        /// baked into the main texture. Without an emission map, the emission color applies to the whole particle. Opaque
        /// materials are converted to Toon Lit, the others to the additive particle shader.
        /// </summary>
        /// <param name="srcBlend">Source blend mode.</param>
        /// <param name="dstBlend">Destination blend mode.</param>
        /// <param name="hasEmissionMap">Whether the emission map is set.</param>
        [TestCase(BlendMode.SrcAlpha, BlendMode.One, true, TestName = "StandardParticle_Additive")]
        [TestCase(BlendMode.SrcAlpha, BlendMode.One, false, TestName = "StandardParticle_Additive_NoEmissionMap")]
        [TestCase(BlendMode.One, BlendMode.Zero, true, TestName = "StandardParticle_Opaque")]
        [TestCase(BlendMode.One, BlendMode.Zero, false, TestName = "StandardParticle_Opaque_NoEmissionMap")]
        public void StandardParticle(BlendMode srcBlend, BlendMode dstBlend, bool hasEmissionMap)
        {
            var color = new Color(0.5f, 0.25f, 0.0f, 1.0f);
            var source = CreateStandardParticle(srcBlend, dstBlend, color, hasEmissionMap ? CreateTexture(Color.white) : null);
            source.EnableKeyword("_EMISSION");

            AssertEmission(color.linear, BakeParticle(source));
        }

        /// <summary>
        /// Test that the emission color and map which remain in a standard particle material are not baked when its emission is
        /// turned off.
        /// </summary>
        /// <param name="hasEmissionMap">Whether the emission map is set.</param>
        [Test]
        public void StandardParticle_EmissionDisabled([Values] bool hasEmissionMap)
        {
            var source = CreateStandardParticle(BlendMode.SrcAlpha, BlendMode.One, Color.white, hasEmissionMap ? CreateTexture(Color.white) : null);
            source.DisableKeyword("_EMISSION");

            AssertEmission(Color.black, BakeParticle(source));
        }

        private static void IgnoreIfLilToonIsUnavailable()
        {
            var version = AssetUtility.LilToonVersion;
            if (!AssetUtility.IsLilToonImported() || Shader.Find("lilToon") == null || version < new SemVer(1, 10, 0) || version >= new SemVer(3, 0, 0))
            {
                Assert.Ignore("Supported lilToon is not installed.");
            }
            TestUtils.AssertIgnoreOnMissingShader("VRChat/Mobile/Toon Standard");
        }

        private static ToonStandardConvertSettings CreateToonStandardSettings(bool generateTextures)
        {
            var settings = new ToonStandardConvertSettings { generateQuestTextures = generateTextures };
            settings.LoadDefaultAssets();
            return settings;
        }

        private static Color GetToonStandardEmission(Material material)
        {
            var wrapper = new ToonStandardMaterialWrapper(material);
            Assert.LessOrEqual(wrapper.EmissionColor.maxColorComponent, 1.0f + 1e-4f, "The color picker of the emission color cannot show an HDR color.");
            Assert.LessOrEqual(wrapper.EmissionStrength, 2.0f, "The emission strength should be in the range of the shader.");
            return SampleLinear(wrapper.EmissionMap) * wrapper.EmissionColor.linear * wrapper.EmissionStrength;
        }

        private static Color GetStandardLiteEmission(Material material)
        {
            var wrapper = new StandardLiteMaterialWrapper(material);
            Assert.IsTrue(wrapper.Emission);
            Assert.LessOrEqual(wrapper.EmissionColor.maxColorComponent, 1.0f + 1e-4f, "The color picker of the emission color cannot show an HDR color.");
            return SampleLinear(wrapper.EmissionMap) * wrapper.EmissionColor.linear;
        }

        private static Color SampleLinear(Texture texture)
        {
            if (texture == null)
            {
                return Color.white;
            }
            var rt = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var readable = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true);
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                return readable.GetPixel(1, 1);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(readable);
            }
        }

        private static void AssertEmission(Color expected, Color actual, string message = "")
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(expected[i], actual[i], Tolerance, $"{message} component {i}: expected {expected}, actual {actual}");
            }
        }

        private T Track<T>(T obj)
            where T : Object
        {
            disposables.Add(obj);
            return obj;
        }

        private Material CreateStandardParticle(BlendMode srcBlend, BlendMode dstBlend, Color emissionColor, Texture emissionMap)
        {
            var material = Track(new Material(Shader.Find("Particles/Standard Unlit")));
            material.color = Color.black;
            material.mainTexture = CreateTexture(Color.white);
            material.SetFloat("_SrcBlend", (float)srcBlend);
            material.SetFloat("_DstBlend", (float)dstBlend);
            material.SetTexture("_EmissionMap", emissionMap);
            material.SetColor("_EmissionColor", emissionColor);
            return material;
        }

        private Color BakeParticle(Material source)
        {
            Texture2D result = null;
            new ParticleMaterial(source).GenerateParticleImage(16, (texture) => result = Track(texture)).WaitForCompletion();
            return SampleLinear(result);
        }

        private Material CreateLilToon(Color emissionColor, Texture emissionMap)
        {
            var material = Track(new Material(Shader.Find("lilToon")));
            material.SetFloat("_UseEmission", 1);
            material.SetTexture("_EmissionMap", emissionMap);
            material.SetColor("_EmissionColor", emissionColor);
            material.SetFloat("_EmissionMainStrength", 0.0f);
            return material;
        }

        private Texture2D CreateTexture(Color color)
        {
            var texture = Track(new Texture2D(16, 16));
            var pixels = new Color[16 * 16];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Material Convert(Material source, IMaterialConvertSettings settings)
        {
            var wrapper = new MaterialWrapperBuilder().Build(source);
            var target = EditorUserBuildSettings.activeBuildTarget;
            Material result = null;
            IMaterialGenerator generator;
            switch (settings)
            {
                case ToonStandardConvertSettings toonStandard:
                    generator = new ToonStandardGenerator(toonStandard, Texture2D.blackTexture, false);
                    break;
                case StandardLiteConvertSettings standardLite:
                    generator = new StandardLiteGenerator(standardLite);
                    break;
                default:
                    generator = new ToonLitGenerator((IToonLitConvertSettings)settings);
                    break;
            }
            generator.GenerateMaterial(wrapper, target, false, string.Empty, (mat) => result = mat).WaitForCompletion();
            Assert.IsNotNull(result);
            Track(result);
            foreach (var name in result.GetTexturePropertyNames())
            {
                var texture = result.GetTexture(name);
                if (texture != null && texture != Texture2D.blackTexture)
                {
                    Track(texture);
                }
            }
            return result;
        }
    }
}
