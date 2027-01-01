// <copyright file="SourceTextureBakes.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Texture bakes shared by source material implementations.
    /// </summary>
    internal static class SourceTextureBakes
    {
        /// <summary>
        /// Copies a channel of a texture to another channel as <c>saturate(value * scale + offset)</c>. Other channels are 1.
        /// </summary>
        /// <param name="source">Source texture.</param>
        /// <param name="inputChannel">Input channel (0: R, 1: G, 2: B, 3: A).</param>
        /// <param name="outputChannel">Output channel (0: R, 1: G, 2: B, 3: A).</param>
        /// <param name="scale">Scale applied to the value.</param>
        /// <param name="offset">Offset applied to the value.</param>
        /// <param name="maxTextureSize">Max texture size. 0 or less means no limit.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal static AsyncCallbackRequest BakeChannel(Texture source, int inputChannel, int outputChannel, float scale, float offset, int maxTextureSize, Action<Texture2D> completion)
        {
            return Swizzle(
                source,
                (mat) =>
                {
                    mat.SetFloat("_Texture0Input", inputChannel);
                    mat.SetFloat("_Texture0Output", outputChannel);
                    mat.SetFloat("_Texture0Scale", scale);
                    mat.SetFloat("_Texture0Offset", offset);
                },
                maxTextureSize,
                completion);
        }

        /// <summary>
        /// Bakes a texture with the swizzle shader.
        /// </summary>
        /// <param name="source">Source texture, which is set to the first texture of the swizzle material.</param>
        /// <param name="setUp">Sets the other properties of the swizzle material.</param>
        /// <param name="maxTextureSize">Max texture size. 0 or less means no limit.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal static AsyncCallbackRequest Swizzle(Texture source, Action<Material> setUp, int maxTextureSize, Action<Texture2D> completion)
        {
            var (width, height) = TextureUtility.AspectFitReduction(source.width, source.height, maxTextureSize);
            var mat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            mat.SetTexture("_Texture0", source);
            setUp(mat);

            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, mat);
            return TextureUtility.RequestReadbackRenderTexture(rt, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(mat);
                completion?.Invoke(tex);
            });
        }
    }
}
