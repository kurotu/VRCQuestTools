// <copyright file="GammaPropertyTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Pins how Unity uploads float properties with the [Gamma] attribute, which metallic conversion relies on
    /// (lilToon and Standard Lite _Metallic are [Gamma], Toon Standard _MetallicStrength is not).
    /// </summary>
    public class GammaPropertyTests
    {
        /// <summary>
        /// Test that a [Gamma] float is linearized before it reaches the shader in linear color space.
        /// </summary>
        [Test]
        public void GammaFloatIsLinearizedInLinearColorSpace()
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear)
            {
                Assert.Ignore("The project is not in linear color space.");
            }

            var shader = Shader.Find("Hidden/VRCQuestTools/Tests/GammaPropertyProbe");
            Assert.IsNotNull(shader, "Probe shader should exist.");

            var material = new Material(shader);
            var rt = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var readable = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true);
            var previous = RenderTexture.active;
            try
            {
                material.SetFloat("_GammaValue", 0.5f);
                material.SetFloat("_PlainValue", 0.5f);
                Graphics.Blit(null, rt, material);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                readable.Apply(false, false);
                var pixel = readable.GetPixel(2, 2);

                Assert.AreEqual(Mathf.GammaToLinearSpace(0.5f), pixel.r, 0.01f, "[Gamma] float should be linearized.");
                Assert.AreEqual(0.5f, pixel.g, 0.01f, "Plain float should be passed as is.");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(readable);
                Object.DestroyImmediate(material);
            }
        }
    }
}
