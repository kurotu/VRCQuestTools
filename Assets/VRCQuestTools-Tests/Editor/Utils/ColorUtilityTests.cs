// <copyright file="ColorUtilityTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Tests for <see cref="ColorUtility"/>.
    /// </summary>
    public class ColorUtilityTests
    {
        // Outputs the color property selected by _Index, as the shader receives it.
        private const string ShaderSource = @"
Shader ""Hidden/VRCQuestTools-Tests/ColorProperties""
{
    Properties
    {
        _Plain (""Plain"", Color) = (1,1,1,1)
        [HDR] _Hdr (""HDR"", Color) = (1,1,1,1)
        [HDR][Gamma] _HdrGamma (""HDR Gamma"", Color) = (1,1,1,1)
        _Index (""Index"", Float) = 0
    }
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include ""UnityCG.cginc""
            float4 _Plain;
            float4 _Hdr;
            float4 _HdrGamma;
            float _Index;
            float4 frag (v2f_img i) : SV_Target
            {
                return _Index == 0 ? _Plain : _Index == 1 ? _Hdr : _HdrGamma;
            }
            ENDCG
        }
    }
}";

        private Shader shader;
        private Material material;

        /// <summary>
        /// Creates the material.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            shader = ShaderUtil.CreateShaderAsset(ShaderSource, true);
            material = new Material(shader);
        }

        /// <summary>
        /// Destroys the material.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(shader);
        }

        /// <summary>
        /// Test that GetLinearColor returns the value which the shader receives.
        /// </summary>
        /// <param name="index">Index of the property in the shader.</param>
        /// <param name="propertyName">Property name.</param>
        [TestCase(0, "_Plain")]
        [TestCase(1, "_Hdr")]
        [TestCase(2, "_HdrGamma")]
        public void GetLinearColor_ReturnsShaderValue(int index, string propertyName)
        {
            material.SetColor(propertyName, new Color(2.0f, 0.5f, 0.1f, 0.5f));

            AssertColor(RenderProperty(index), ColorUtility.GetLinearColor(material, propertyName));
        }

        /// <summary>
        /// Test that the shader receives the value which is passed to SetLinearColor.
        /// </summary>
        /// <param name="index">Index of the property in the shader.</param>
        /// <param name="propertyName">Property name.</param>
        [TestCase(0, "_Plain")]
        [TestCase(1, "_Hdr")]
        [TestCase(2, "_HdrGamma")]
        public void SetLinearColor_ShaderReceivesValue(int index, string propertyName)
        {
            var color = new Color(2.0f, 0.5f, 0.1f, 0.5f);
            ColorUtility.SetLinearColor(material, propertyName, color);

            AssertColor(color, RenderProperty(index));
        }

        private static void AssertColor(Color expected, Color actual)
        {
            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual(expected[i], actual[i], 0.005f, $"Expected {expected} but was {actual}.");
            }
        }

        private Color RenderProperty(int index)
        {
            material.SetFloat("_Index", index);
            var rt = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var readable = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true);
            try
            {
                Graphics.Blit(null, rt, material);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                return readable.GetPixel(2, 2);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(readable);
            }
        }
    }
}
