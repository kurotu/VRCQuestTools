// <copyright file="LilToonStyleRimTests.cs" company="kurotu">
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
    /// Tests for the conversion of the lilToon rim light to Toon Standard. The lilToon rim style of Poiyomi shares the
    /// conversion with lilToon, and has a fixture shader, so these tests need neither lilToon nor Poiyomi.
    /// </summary>
    public class LilToonStyleRimTests
    {
        private const string PoiyomiRimShader = "Hidden/VRCQuestTools/Test/Poiyomi10Rim";

        /// <summary>
        /// The rim of Toon Standard has a shape close to lilToon.
        /// </summary>
        /// <param name="border">Border.</param>
        /// <param name="blur">Blur.</param>
        /// <param name="power">Fresnel power.</param>
        [TestCase(0.5f, 0.65f, 3.5f)]
        [TestCase(0.5f, 0.1f, 3.5f)]
        [TestCase(0.5f, 1.0f, 3.5f)]
        [TestCase(0.8f, 0.2f, 3.5f)]
        [TestCase(0.2f, 0.8f, 5.0f)]
        [TestCase(0.5f, 1.0f, 1.0f)]
        [TestCase(0.5f, 0.0f, 3.5f)]
        public void GetRimShape_MatchesLilToon(float border, float blur, float power)
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimBorder", border);
            material.Object.SetFloat("_RimBlur", blur);
            material.Object.SetFloat("_RimFresnelPower", power);

            var mapping = CreateMapping(material);
            var range = mapping.GetRimRange();
            var softness = mapping.GetRimSoftness();
            Assert.Greater(softness, 0.0f, "smoothstep is undefined when the softness is 0.");

            const int samples = 1000;
            var squaredError = 0.0f;
            for (var i = 0; i <= samples; i++)
            {
                var x = (float)i / samples; // 1 - NdotV
                squaredError += Mathf.Pow(LilToonRim(x, border, blur, power) - ToonStandardRim(x, range, softness), 2);
            }
            Assert.Less(Mathf.Sqrt(squaredError / samples), 0.1f, "The shape should be close to lilToon.");
            Assert.AreEqual(LilToonRim(1.0f, border, blur, power), ToonStandardRim(1.0f, range, softness), 0.01f, "The edge should have the same brightness.");
        }

        /// <summary>
        /// The rim range and softness stay in the range of the Toon Standard properties.
        /// </summary>
        /// <param name="border">Border.</param>
        /// <param name="blur">Blur.</param>
        /// <param name="power">Fresnel power.</param>
        [TestCase(0.0f, 0.0f, 3.5f)]
        [TestCase(1.0f, 0.0f, 3.5f)]
        [TestCase(0.0f, 1.0f, 0.01f)]
        [TestCase(1.0f, 1.0f, 0.01f)]
        [TestCase(0.5f, 1.0f, 50.0f)]
        public void GetRimShape_ExtremeValues_StayInRange(float border, float blur, float power)
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimBorder", border);
            material.Object.SetFloat("_RimBlur", blur);
            material.Object.SetFloat("_RimFresnelPower", power);

            var mapping = CreateMapping(material);
            Assert.That(mapping.GetRimRange(), Is.InRange(0.0f, 1.0f));
            Assert.That(mapping.GetRimSoftness(), Is.InRange(0.01f, 1.0f));
        }

        /// <summary>
        /// The brightness of the rim matches the source up to 1, and brighter rims are limited to 1.
        /// </summary>
        /// <param name="linearRed">Linear red of the rim color.</param>
        /// <param name="alpha">Alpha of the rim color.</param>
        /// <param name="expected">Expected linear red added at the edge.</param>
        [TestCase(0.5f, 1.0f, 0.5f)]
        [TestCase(1.0f, 1.0f, 1.0f)]
        [TestCase(1.0f, 0.5f, 0.5f)]
        [TestCase(2.0f, 0.25f, 0.5f)]
        [TestCase(2.0f, 1.0f, 1.0f)]
        public void GetRimBrightness_MatchesSourceUpToOne(float linearRed, float alpha, float expected)
        {
            using var material = CreateMaterial("Rim");
            var color = new Color(linearRed, linearRed * 0.5f, 0.0f, 1.0f).gamma;
            color.a = alpha;
            material.Object.SetColor("_RimColor", color);

            var mapping = CreateMapping(material);
            var rim = mapping.GetRimColor().linear * mapping.GetRimIntensity();
            Assert.LessOrEqual(mapping.GetRimIntensity(), 1.0f);
            Assert.AreEqual(expected, rim.r, 0.005f);
            Assert.AreEqual(expected * 0.5f, rim.g, 0.005f, "The hue should be kept.");
        }

        /// <summary>
        /// Partial lighting selects whether the rim is affected by the lighting, and does not weaken the rim.
        /// </summary>
        /// <param name="enableLighting">Enable Lighting of lilToon.</param>
        /// <param name="expected">Expected environmental.</param>
        [TestCase(0.0f, false)]
        [TestCase(0.1f, false)]
        [TestCase(0.5f, true)]
        [TestCase(1.0f, true)]
        public void GetRimEnvironmental_PartialLighting_KeepsIntensity(float enableLighting, bool expected)
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimEnableLighting", enableLighting);

            var mapping = CreateMapping(material);
            Assert.AreEqual(expected, mapping.GetRimEnvironmental());
            Assert.AreEqual(1.0f, mapping.GetRimIntensity(), 0.001f);
        }

        /// <summary>
        /// The rim is weakened by the average of the rim texture, because Toon Standard has no rim texture.
        /// </summary>
        /// <param name="slot">Rim property prefix.</param>
        /// <param name="maskOnly">Whether only the red channel is used.</param>
        /// <param name="expectedGreen">Expected linear green.</param>
        [TestCase("Rim", false, 0.0f)]
        [TestCase("Rim2", false, 0.0f)]
        [TestCase("Rim", true, 0.25f)]
        [TestCase("Rim2", true, 0.25f)]
        public void GetRimBrightness_Texture_MultipliesAverage(string slot, bool maskOnly, float expectedGreen)
        {
            // A quarter of the texture is red, and the rest is black.
            using var texture = DisposableObject.New(new Texture2D(128, 128));
            for (var y = 0; y < 128; y++)
            {
                for (var x = 0; x < 128; x++)
                {
                    texture.Object.SetPixel(x, y, x < 64 && y < 64 ? Color.red : Color.black);
                }
            }
            texture.Object.Apply();

            using var material = CreateMaterial(slot);
            material.Object.SetTexture($"_{slot}ColorTex", texture.Object);
            material.Object.SetFloat($"_{slot}MaskOnlyMask", maskOnly ? 1.0f : 0.0f);

            var mapping = CreateMapping(material);
            var rim = mapping.GetRimColor().linear * mapping.GetRimIntensity();
            Assert.AreEqual(0.25f, rim.r, 0.01f);
            Assert.AreEqual(expectedGreen, rim.g, 0.01f);
        }

        /// <summary>
        /// A black rim texture hides the rim.
        /// </summary>
        [Test]
        public void GetRimIntensity_BlackTexture_IsZero()
        {
            using var texture = DisposableObject.New(TextureUtility.CreateColorTexture(new Color32(0, 0, 0, 255)));
            texture.Object.Apply();
            using var material = CreateMaterial("Rim");
            material.Object.SetTexture("_RimColorTex", texture.Object);

            Assert.AreEqual(0.0f, CreateMapping(material).GetRimIntensity());
        }

        /// <summary>
        /// Only a rim with the Multiply blend mode is not converted, because Toon Standard can only add the rim.
        /// </summary>
        /// <param name="blendMode">Blend mode (0: Replace, 1: Add, 2: Screen, 3: Multiply).</param>
        /// <param name="expected">Expected use of the rim.</param>
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        public void GetUseRimLighting_BlendMode_SkipsMultiply(int blendMode, bool expected)
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimBlendMode", blendMode);

            Assert.AreEqual(expected, CreateMapping(material).GetUseRimLighting());
        }

        /// <summary>
        /// The 2nd rim is converted when the 1st rim is multiplied.
        /// </summary>
        [Test]
        public void GetUseRimLighting_MultiplyInFirstSlot_UsesSecondSlot()
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimBlendMode", 3);
            material.Object.SetFloat("_EnableRim2Lighting", 1);
            material.Object.SetFloat("_Rim2Style", 2);
            material.Object.SetColor("_Rim2Color", Color.red);

            var mapping = CreateMapping(material);
            Assert.IsTrue(mapping.GetUseRimLighting());
            Assert.AreEqual(Color.red, mapping.GetRimColor());
        }

        /// <summary>
        /// The other rim styles have no blend mode, so a value left in the material is ignored.
        /// </summary>
        [Test]
        public void GetUseRimLighting_OtherStyle_IgnoresBlendMode()
        {
            using var material = CreateMaterial("Rim");
            material.Object.SetFloat("_RimStyle", 0);
            material.Object.SetFloat("_RimBlendMode", 3);

            Assert.IsTrue(CreateMapping(material).GetUseRimLighting());
        }

        private static DisposableObject<Material> CreateMaterial(string slot)
        {
            var shader = Shader.Find(PoiyomiRimShader);
            Assert.IsNotNull(shader, $"Test shader {PoiyomiRimShader} should exist.");
            var material = DisposableObject.New(new Material(shader));
            material.Object.SetFloat($"_Enable{slot}Lighting", 1.0f);
            material.Object.SetFloat($"_{slot}Style", 2.0f);
            return material;
        }

        private static ToonStandardSourceMapping CreateMapping(DisposableObject<Material> material)
        {
            return new PoiyomiToonStandardMapping(new PoiyomiMaterial(material.Object), new ToonStandardConvertSettings(), null);
        }

        private static float LilToonRim(float x, float border, float blur, float power)
        {
            var min = Mathf.Clamp01(border - (blur * 0.5f));
            var max = Mathf.Clamp01(border + (blur * 0.5f));
            return Mathf.Clamp01((Mathf.Pow(x, power) - min) / Mathf.Max(max - min, 0.0001f));
        }

        private static float ToonStandardRim(float x, float range, float softness)
        {
            var center = 1.0f - range;
            return Mathf.SmoothStep(0.0f, 1.0f, (x - (center - softness)) / (2.0f * softness));
        }
    }
}
