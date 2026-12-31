// <copyright file="PoiyomiShadowBakeTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <summary>
    /// Tests for the shadow colors of the lighting type "Multilayer Math" which the Poiyomi bake shaders output: the albedo
    /// with the shadow of the normal map, and the shadow ramp. Poiyomi is not required.
    /// </summary>
    public class PoiyomiShadowBakeTests
    {
        private const float Blur = 0.1f;

        // A border which leaves the flat normal lit, and one which leaves it fully shadowed.
        private const float LitBorder = 0.5f;
        private const float ShadowedBorder = 1.0f;

        // The brightness of the flat normal by the light direction of vqt_common.cginc. It is the center of the blur.
        private static readonly float FlatNormalLight = new Vector3(-0.5f, 0.5f, 1.05f).normalized.z;

        private static readonly Color Shadow1st = new Color(0.7f, 0.6f, 0.8f, 1.0f);
        private static readonly Color Shadow2nd = new Color(0.5f, 0.4f, 0.6f, 1.0f);
        private static readonly Color Shadow3rd = new Color(0.3f, 0.5f, 0.2f, 1.0f);

        private Material albedoMaterial;
        private Material rampMaterial;

        /// <summary>
        /// Set up white materials whose shadows are all disabled. No texture is set.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            albedoMaterial = new Material(Shader.Find("Hidden/VRCQuestTools/Poiyomi"));
            rampMaterial = new Material(Shader.Find("Hidden/VRCQuestTools/Poiyomi/ShadowRamp"));
            SetFloat("_ShadingEnabled", 1);
            SetFloat("_LightingMode", 1);
            SetFloat("_ShadowStrength", 1);

            // The default border color tints the blur of the 1st shadow even when the border range is 0.
            SetColor("_ShadowBorderColor", Color.clear);
            SetShadow("_Shadow", Shadow1st, LitBorder);
            SetShadow("_Shadow2nd", Shadow2nd, LitBorder);
            SetShadow("_Shadow3rd", Shadow3rd, LitBorder);
        }

        /// <summary>
        /// Clean up the materials.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(albedoMaterial);
            Object.DestroyImmediate(rampMaterial);
        }

        /// <summary>
        /// Test that a lit surface is not shaded.
        /// </summary>
        [Test]
        public void LitSurfaceIsNotShaded()
        {
            AssertShadow(Color.white);
        }

        /// <summary>
        /// Test that the alpha of the 1st shadow color only enables the color.
        /// </summary>
        [Test]
        public void Shadow1stColorAlphaOnlyEnablesColor()
        {
            SetShadow("_Shadow", WithAlpha(Shadow1st, 1.0f), ShadowedBorder);
            AssertShadow(Shadow1st.linear);

            SetShadow("_Shadow", WithAlpha(Shadow1st, 0.5f), ShadowedBorder);
            AssertShadow(Shadow1st.linear);

            SetShadow("_Shadow", WithAlpha(Shadow1st, 0.0f), ShadowedBorder);
            AssertShadow(Color.white);
        }

        /// <summary>
        /// Test that the 2nd shadow color replaces the 1st shadow color by its alpha.
        /// </summary>
        /// <param name="alpha">Alpha of the 2nd shadow color.</param>
        [TestCase(0.0f)]
        [TestCase(0.5f)]
        [TestCase(1.0f)]
        public void Shadow2ndColorReplacesShadow1stColor(float alpha)
        {
            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", WithAlpha(Shadow2nd, alpha), ShadowedBorder);

            AssertShadow(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, alpha));
        }

        /// <summary>
        /// Test that the 3rd shadow color replaces the 1st and 2nd shadow colors by its alpha.
        /// </summary>
        /// <param name="alpha">Alpha of the 3rd shadow color.</param>
        [TestCase(0.0f)]
        [TestCase(0.5f)]
        [TestCase(1.0f)]
        public void Shadow3rdColorReplacesOtherShadowColors(float alpha)
        {
            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", WithAlpha(Shadow2nd, 0.5f), ShadowedBorder);
            SetShadow("_Shadow3rd", WithAlpha(Shadow3rd, alpha), ShadowedBorder);

            AssertShadow(Color.Lerp(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, 0.5f), Shadow3rd.linear, alpha));
        }

        /// <summary>
        /// Test the blurred borders. The 1st border blends the shadow with the light, the 2nd border blends the shadow colors.
        /// </summary>
        [Test]
        public void BlurredBordersBlendColors()
        {
            SetShadow("_Shadow", Shadow1st, FlatNormalLight);
            SetShadow("_Shadow2nd", Shadow2nd, ShadowedBorder);
            AssertShadow(Color.Lerp(Color.white, Shadow2nd.linear, 0.5f));

            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", Shadow2nd, FlatNormalLight);
            AssertShadow(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, 0.5f));
        }

        /// <summary>
        /// Test that the border is a smooth step only when "Non Linear Lightmap" is enabled.
        /// </summary>
        [Test]
        public void NonLinearLightmapSmoothsBorder()
        {
            // 1/4 of the blur is lit.
            SetShadow("_Shadow", Shadow1st, FlatNormalLight + (Blur / 4));

            SetFloat("_LightingMulitlayerNonLinear", 0);
            AssertShadow(Color.Lerp(Shadow1st.linear, Color.white, 0.25f));

            SetFloat("_LightingMulitlayerNonLinear", 1);
            AssertShadow(Color.Lerp(Shadow1st.linear, Color.white, Mathf.SmoothStep(0, 1, 0.25f)));
        }

        /// <summary>
        /// Test that the border color tints the range next to the border.
        /// </summary>
        [Test]
        public void BorderColorTintsBorderRange()
        {
            // The flat normal is in the shadow, at the center of the border range.
            const float Range = 0.2f;
            SetShadow("_Shadow", Shadow1st, FlatNormalLight + (Range / 2));
            SetFloat("_ShadowBlur", 0);
            SetFloat("_ShadowBorderRange", Range);
            SetColor("_ShadowBorderColor", new Color(1, 0, 0, 0.8f));

            var shadow = Shadow1st.linear;
            AssertShadow(new Color(Mathf.Lerp(shadow.r, 1, 0.5f * 0.8f), shadow.g, shadow.b));
        }

        /// <summary>
        /// Test that the shadow strength blends the composed shadow color with the light.
        /// </summary>
        [Test]
        public void ShadowStrengthBlendsWithLight()
        {
            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", Shadow2nd, ShadowedBorder);
            SetFloat("_ShadowStrength", 0.4f);

            AssertShadow(Color.Lerp(Color.white, Shadow2nd.linear, 0.4f));
        }

        /// <summary>
        /// Test that the shadow strength mask is applied to the albedo only when the map type is Strength.
        /// </summary>
        [Test]
        public void ShadowStrengthMaskBlendsWithLight()
        {
            var mask = CreateTexture(new Color(0.4f, 1, 1, 1));
            try
            {
                SetShadow("_Shadow", Shadow1st, ShadowedBorder);
                albedoMaterial.SetTexture("_ShadowStrengthMask", mask);

                albedoMaterial.SetFloat("_ShadowMaskType", 0);
                AssertAlbedo(Color.Lerp(Color.white, Shadow1st.linear, 0.4f));

                albedoMaterial.SetFloat("_ShadowMaskType", 1);
                AssertAlbedo(Shadow1st.linear);
            }
            finally
            {
                Object.DestroyImmediate(mask);
            }
        }

        /// <summary>
        /// Test that the alpha of the color texture blends the texture with white in the albedo.
        /// </summary>
        /// <param name="alpha">Alpha of the color texture.</param>
        [TestCase(0.0f)]
        [TestCase(0.5f)]
        [TestCase(1.0f)]
        public void ColorTextureIsBlendedByAlpha(float alpha)
        {
            var textureColor = new Color(0.2f, 0.4f, 0.8f, alpha);
            var texture = CreateTexture(textureColor);
            var blended = Color.Lerp(Color.white, textureColor, alpha);
            try
            {
                SetShadow("_Shadow", Shadow1st, ShadowedBorder);
                albedoMaterial.SetTexture("_ShadowColorTex", texture);
                AssertAlbedo(Shadow1st.linear * blended);

                SetShadow("_Shadow2nd", Shadow2nd, ShadowedBorder);
                albedoMaterial.SetTexture("_Shadow2ndColorTex", texture);
                AssertAlbedo(Shadow2nd.linear * blended);

                SetShadow("_Shadow3rd", Shadow3rd, ShadowedBorder);
                albedoMaterial.SetTexture("_Shadow3rdColorTex", texture);
                AssertAlbedo(Shadow3rd.linear * blended);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        private static Texture2D CreateTexture(Color linearColor)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            texture.SetPixel(0, 0, linearColor);
            texture.Apply();
            return texture;
        }

        private static void AssertRendered(Color expected, Material material, int width, int x)
        {
            var renderTexture = RenderTexture.GetTemporary(width, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var texture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var active = RenderTexture.active;
            try
            {
                Graphics.Blit(Texture2D.whiteTexture, renderTexture, material);
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(x, 0, 1, 1), 0, 0);
                var actual = texture.GetPixel(0, 0);
                var message = $"{material.shader.name}: Expected {expected}, but was {actual}.";
                Assert.AreEqual(expected.r, actual.r, 0.005f, message);
                Assert.AreEqual(expected.g, actual.g, 0.005f, message);
                Assert.AreEqual(expected.b, actual.b, 0.005f, message);
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(renderTexture);
                Object.DestroyImmediate(texture);
            }
        }

        private void SetShadow(string prefix, Color color, float border)
        {
            SetColor(prefix + "Color", color);
            SetFloat(prefix + "Border", border);
            SetFloat(prefix + "Blur", Blur);
        }

        private void SetColor(string name, Color value)
        {
            albedoMaterial.SetColor(name, value);
            rampMaterial.SetColor(name, value);
        }

        private void SetFloat(string name, float value)
        {
            albedoMaterial.SetFloat(name, value);
            rampMaterial.SetFloat(name, value);
        }

        private void AssertShadow(Color expected)
        {
            AssertAlbedo(expected);

            // The ramp has the brightness on its X axis. Read the brightness of the flat normal.
            const int Width = 2048;
            AssertRendered(expected, rampMaterial, Width, Mathf.FloorToInt(FlatNormalLight * Width));
        }

        private void AssertAlbedo(Color expected)
        {
            AssertRendered(expected, albedoMaterial, 1, 0);
        }
    }
}
