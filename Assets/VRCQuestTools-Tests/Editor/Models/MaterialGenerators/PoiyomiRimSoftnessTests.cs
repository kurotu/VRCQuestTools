// <copyright file="PoiyomiRimSoftnessTests.cs" company="kurotu">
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
    /// Tests for the Toon Standard rim softness of the Poiyomi rim style, which Poiyomi 10 changed from _RimSharpness to _RimBlur.
    /// The fixture shaders model the rim properties of each version, so these tests do not need Poiyomi.
    /// </summary>
    public class PoiyomiRimSoftnessTests
    {
        private const string Poiyomi9RimShader = "Hidden/VRCQuestTools/Test/Poiyomi9Rim";
        private const string Poiyomi10RimShader = "Hidden/VRCQuestTools/Test/Poiyomi10Rim";

        /// <summary>
        /// Poiyomi 9 maps _RimSharpness, the lower edge of the rim, to softness, and ignores _RimBlur of the lilToon style.
        /// </summary>
        /// <param name="slot">Rim property prefix.</param>
        [TestCase("Rim")]
        [TestCase("Rim2")]
        public void GetRimSoftness_Poiyomi9_UsesSharpness(string slot)
        {
            using var material = CreateMaterial(Poiyomi9RimShader, slot);
            material.Object.SetFloat($"_{slot}Sharpness", 0.3f);
            material.Object.SetFloat($"_{slot}Blur", 0.9f);

            Assert.AreEqual(0.7f, GetRimSoftness(material.Object), 1e-4f);
        }

        /// <summary>
        /// Poiyomi 10 has no _RimSharpness. The lower edge of the rim is the rim width minus _RimBlur, as in its shader.
        /// </summary>
        /// <param name="slot">Rim property prefix.</param>
        /// <param name="width">Rim width.</param>
        /// <param name="blur">Rim blur.</param>
        /// <param name="expected">Expected softness.</param>
        [TestCase("Rim", 0.8f, 0.54f, 0.75f)]
        [TestCase("Rim2", 0.8f, 0.54f, 0.75f)]
        [TestCase("Rim", 0.8f, 0.0f, 0.21f)]
        [TestCase("Rim", 0.3f, 0.65f, 1.0f)]
        public void GetRimSoftness_Poiyomi10_UsesBlurBelowWidth(string slot, float width, float blur, float expected)
        {
            using var material = CreateMaterial(Poiyomi10RimShader, slot);
            material.Object.SetFloat($"_{slot}Width", width);
            material.Object.SetFloat($"_{slot}Blur", blur);

            Assert.AreEqual(expected, GetRimSoftness(material.Object), 1e-4f);
        }

        private static DisposableObject<Material> CreateMaterial(string shaderName, string slot)
        {
            var shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, $"Test shader {shaderName} should exist.");
            var material = DisposableObject.New(new Material(shader));
            material.Object.SetFloat($"_Enable{slot}Lighting", 1.0f);
            return material;
        }

        private static float GetRimSoftness(Material material)
        {
            var mapping = new PoiyomiToonStandardMapping(new PoiyomiMaterial(material), new ToonStandardConvertSettings(), null);
            return mapping.GetRimSoftness();
        }
    }
}
