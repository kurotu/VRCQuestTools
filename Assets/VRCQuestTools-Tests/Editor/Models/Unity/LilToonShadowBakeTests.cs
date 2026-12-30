// <copyright file="LilToonShadowBakeTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <summary>
    /// Tests for the shadow colors which the lilToon bake shader bakes into the albedo. lilToon is not required.
    /// </summary>
    public class LilToonShadowBakeTests
    {
        private const float Blur = 0.1f;

        // A border which leaves the flat normal lit, and one which leaves it fully shadowed.
        private const float LitBorder = 0.5f;
        private const float ShadowedBorder = 1.0f;

        // The brightness of the flat normal by the light direction of vqt_common.cginc. It is the center of the blur.
        private static readonly float HalfBorder = new Vector3(-0.5f, 0.5f, 1.05f).normalized.z;

        private static readonly Color Shadow1st = new Color(0.7f, 0.6f, 0.8f, 1.0f);
        private static readonly Color Shadow2nd = new Color(0.5f, 0.4f, 0.6f, 1.0f);
        private static readonly Color Shadow3rd = new Color(0.3f, 0.5f, 0.2f, 1.0f);

        private Material material;

        /// <summary>
        /// Set up a white material whose shadows are all disabled.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            material = new Material(Shader.Find("Hidden/VRCQuestTools/lilToon"));
            material.SetFloat("_UseShadow", 1);
            material.SetFloat("_UseBumpMap", 1);
            material.SetFloat("_ShadowStrength", 1);
            SetShadow("_Shadow", Shadow1st, LitBorder);
            SetShadow("_Shadow2nd", Shadow2nd, LitBorder);
            SetShadow("_Shadow3rd", Shadow3rd, LitBorder);
        }

        /// <summary>
        /// Clean up the material.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(material);
        }

        /// <summary>
        /// Test that a lit surface keeps the albedo.
        /// </summary>
        [Test]
        public void LitSurfaceIsNotShaded()
        {
            AssertBaked(Color.white);
        }

        /// <summary>
        /// Test that the alpha of the 1st shadow color is ignored.
        /// </summary>
        /// <param name="alpha">Alpha of the 1st shadow color.</param>
        [TestCase(0.0f)]
        [TestCase(0.5f)]
        [TestCase(1.0f)]
        public void Shadow1stColorAlphaIsIgnored(float alpha)
        {
            SetShadow("_Shadow", WithAlpha(Shadow1st, alpha), ShadowedBorder);

            AssertBaked(Shadow1st.linear);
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

            AssertBaked(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, alpha));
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

            AssertBaked(Color.Lerp(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, 0.5f), Shadow3rd.linear, alpha));
        }

        /// <summary>
        /// Test the blurred borders. The 1st border blends the shadow with the light, the 2nd border blends the shadow colors.
        /// </summary>
        [Test]
        public void BlurredBordersBlendColors()
        {
            SetShadow("_Shadow", Shadow1st, HalfBorder);
            AssertBaked(Color.Lerp(Color.white, Shadow1st.linear, 0.5f));

            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", Shadow2nd, HalfBorder);
            AssertBaked(Color.Lerp(Shadow1st.linear, Shadow2nd.linear, 0.5f));
        }

        /// <summary>
        /// Test that fully transparent 2nd and 3rd shadow colors do not darken their blurred borders.
        /// </summary>
        [Test]
        public void TransparentShadowColorsDoNotDarkenBlurredBorders()
        {
            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", new Color(0, 0, 0, 0), HalfBorder);
            SetShadow("_Shadow3rd", new Color(0, 0, 0, 0), HalfBorder);

            AssertBaked(Shadow1st.linear);
        }

        /// <summary>
        /// Test that the shadow strength blends the composed shadow color with the light.
        /// </summary>
        [Test]
        public void ShadowStrengthBlendsWithLight()
        {
            SetShadow("_Shadow", Shadow1st, ShadowedBorder);
            SetShadow("_Shadow2nd", Shadow2nd, ShadowedBorder);
            material.SetFloat("_ShadowStrength", 0.4f);

            AssertBaked(Color.Lerp(Color.white, Shadow2nd.linear, 0.4f));
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        private void SetShadow(string prefix, Color color, float border)
        {
            material.SetColor(prefix + "Color", color);
            material.SetFloat(prefix + "Border", border);
            material.SetFloat(prefix + "Blur", Blur);
        }

        private void AssertBaked(Color expected)
        {
            var renderTexture = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var texture = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true);
            var active = RenderTexture.active;
            try
            {
                Graphics.Blit(Texture2D.whiteTexture, renderTexture, material);
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                var actual = texture.GetPixel(1, 1);
                Assert.AreEqual(expected.r, actual.r, 0.005f, $"Expected {expected}, but was {actual}.");
                Assert.AreEqual(expected.g, actual.g, 0.005f, $"Expected {expected}, but was {actual}.");
                Assert.AreEqual(expected.b, actual.b, 0.005f, $"Expected {expected}, but was {actual}.");
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(renderTexture);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
