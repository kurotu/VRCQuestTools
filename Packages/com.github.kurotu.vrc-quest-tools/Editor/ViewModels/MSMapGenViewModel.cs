// <copyright file="MSMapGenViewModel.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KRT.VRCQuestTools.ViewModels
{
    /// <summary>
    /// ViewModel for MSMapGenWindow.
    /// </summary>
    [Serializable]
    internal class MSMapGenViewModel
    {
        /// <summary>
        /// Source metallic map.
        /// </summary>
        public Texture2D metallicMap;

        /// <summary>
        /// Source smoothness / roughness map.
        /// </summary>
        public Texture2D smoothnessMap;

        /// <summary>
        /// Should invert smoothness map.
        /// </summary>
        public bool invertSmoothness;

        /// <summary>
        /// Gets a value indicating whether a window shows a generate button.
        /// </summary>
        internal bool DisableGenerateButton => (smoothnessMap == null) && (metallicMap == null);

        /// <summary>
        /// Generate and save MSMap.
        /// </summary>
        /// <param name="destPath">File path to save.</param>
        internal void GenerateMetallicSmoothness(string destPath)
        {
            using (var baker = DisposableObject.New(new Material(Shader.Find("Hidden/VRCQuestTools/MetallicSmoothnes"))))
            using (var metallic = DisposableObject.New(TextureUtility.LoadUncompressedTexture(metallicMap)))
            using (var smoothness = DisposableObject.New(TextureUtility.LoadUncompressedTexture(smoothnessMap)))
            {
                var width = Math.Max(metallic.Object?.width ?? 4, smoothness.Object?.width ?? 4);
                var height = Math.Max(metallic.Object?.height ?? 4, smoothness.Object?.height ?? 4);

                baker.Object.SetTexture("_MetallicMap", metallic.Object);
                baker.Object.SetInt("_InvertMetallic", 0);
                baker.Object.SetTexture("_SmoothnessMap", smoothness.Object);
                baker.Object.SetInt("_InvertSmoothness", invertSmoothness ? 1 : 0);

                // The bake renders at the size of its input texture before resizing to the output size. The shader samples
                // both maps by itself, so give it the larger map, which also exists when the other one is missing.
                var input = metallic.Object == null ? smoothness.Object
                    : smoothness.Object == null ? metallic.Object
                    : (metallic.Object.width * metallic.Object.height >= smoothness.Object.width * smoothness.Object.height ? metallic.Object : smoothness.Object);
                var request = TextureUtility.BakeTexture(input, false, width, height, false, baker.Object, (outTexture) =>
                {
                    TextureUtility.SaveUncompressedTexture(destPath, outTexture, null, false);
                });
                request.WaitForCompletion();
            }
        }
    }
}
