// <copyright file="MSMapGenViewModelTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.IO;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.ViewModels
{
    /// <summary>
    /// Tests for <see cref="MSMapGenViewModel"/>.
    /// </summary>
    public class MSMapGenViewModelTests
    {
        private string tempFolder;

        /// <summary>
        /// Creates a temporary folder for generated maps.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            tempFolder = $"Assets/VRCQuestTools-Tests/Temp/{System.Guid.NewGuid():N}";
            Directory.CreateDirectory(tempFolder);
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Deletes the temporary folder.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(tempFolder);
        }

        /// <summary>
        /// The map is generated from either source map alone, or from both, at the size of the larger source.
        /// </summary>
        /// <param name="useMetallic">Whether a metallic map is given.</param>
        /// <param name="useSmoothness">Whether a smoothness map is given.</param>
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void GenerateMetallicSmoothness_WithAvailableMaps(bool useMetallic, bool useSmoothness)
        {
            var gradation = TestUtils.LoadFixtureAssetAtPath<Texture2D>("Textures/linear_gradation.png");
            var model = new MSMapGenViewModel
            {
                metallicMap = useMetallic ? gradation : null,
                smoothnessMap = useSmoothness ? gradation : null,
            };
            var dest = $"{tempFolder}/MetallicSmoothness.png";

            model.GenerateMetallicSmoothness(dest);

            Assert.IsTrue(File.Exists(dest), "The map should be saved.");
            using var generated = DisposableObject.New(new Texture2D(4, 4));
            generated.Object.LoadImage(File.ReadAllBytes(dest));
            Assert.AreEqual(gradation.width, generated.Object.width, "The map should have the size of the source.");
            Assert.AreEqual(gradation.height, generated.Object.height, "The map should have the size of the source.");

            // The gradation varies along the width, so the channel of a given map follows it.
            var left = generated.Object.GetPixelBilinear(0.1f, 0.5f);
            var right = generated.Object.GetPixelBilinear(0.9f, 0.5f);
            if (useMetallic)
            {
                Assert.Greater(Mathf.Abs(right.r - left.r), 0.5f, "Metallic (R) should follow the metallic map.");
            }
            else
            {
                // A missing map reads as 1, as intended for the Metallic Smoothness Map of Standard Lite.
                Assert.AreEqual(1.0f, Mathf.Min(left.r, right.r), 0.01f, "Without a metallic map, metallic (R) should be 1.");
            }
            if (useSmoothness)
            {
                Assert.Greater(Mathf.Abs(right.a - left.a), 0.5f, "Smoothness (A) should follow the smoothness map.");
            }
            else
            {
                Assert.AreEqual(1.0f, Mathf.Min(left.a, right.a), 0.01f, "Without a smoothness map, smoothness (A) should be 1.");
            }
        }
    }
}
