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

        /// <summary>
        /// The detail of the larger map is kept when the other map is smaller.
        /// </summary>
        [Test]
        public void GenerateMetallicSmoothness_KeepsDetailOfLargerMap()
        {
            // Stripes 8 pixels wide on the smoothness map vanish if the bake renders at the size of a 16 pixel metallic map
            // and scales up. Reading the centers of the stripes keeps the check away from half-texel differences between
            // graphics APIs.
            const int size = 512;
            const int stripe = 8;
            var smoothnessPath = $"{tempFolder}/stripes.png";
            var metallicPath = $"{tempFolder}/small_metallic.png";
            WriteTexture(smoothnessPath, size, x => (x / stripe) % 2 == 0 ? (byte)0 : (byte)255);
            WriteTexture(metallicPath, 16, _ => 128);

            var model = new MSMapGenViewModel
            {
                metallicMap = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicPath),
                smoothnessMap = AssetDatabase.LoadAssetAtPath<Texture2D>(smoothnessPath),
            };
            var dest = $"{tempFolder}/MetallicSmoothness.png";

            model.GenerateMetallicSmoothness(dest);

            using var generated = DisposableObject.New(new Texture2D(4, 4));
            generated.Object.LoadImage(File.ReadAllBytes(dest));
            Assert.AreEqual(size, generated.Object.width, "The map should have the size of the larger source.");
            var dark = generated.Object.GetPixel((size / 2) + (stripe / 2), size / 2).a;
            var bright = generated.Object.GetPixel((size / 2) + stripe + (stripe / 2), size / 2).a;
            Assert.Greater(bright - dark, 0.5f, "Smoothness (A) should keep the stripes of the smoothness map.");
        }

        private static void WriteTexture(string path, int size, System.Func<int, byte> valueAtX)
        {
            using (var texture = DisposableObject.New(new Texture2D(size, size, TextureFormat.RGBA32, false)))
            {
                var pixels = new Color32[size * size];
                for (var i = 0; i < pixels.Length; i++)
                {
                    var value = valueAtX(i % size);
                    pixels[i] = new Color32(value, value, value, 255);
                }
                texture.Object.SetPixels32(pixels);
                texture.Object.Apply();
                File.WriteAllBytes(path, texture.Object.EncodeToPNG());
            }
            AssetDatabase.ImportAsset(path);
        }
    }
}
