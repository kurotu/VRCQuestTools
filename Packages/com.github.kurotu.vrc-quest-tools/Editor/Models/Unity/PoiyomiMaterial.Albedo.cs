// <copyright file="PoiyomiMaterial.Albedo.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Linq;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Albedo source implementation of Poiyomi material.
    /// </content>
    internal partial class PoiyomiMaterial
    {
        /// <inheritdoc/>
        internal override bool RequiresAlbedoTexture(AlbedoBakeRequest request)
        {
            return Material.mainTexture != null || (((IEmissionSource)this).UseEmission && request.FoldEmission) || UsesMatcapMaskForAlbedo(request);
        }

        /// <inheritdoc/>
        internal override Texture[] GetAlbedoSourceTextures(AlbedoBakeRequest request)
        {
            return Material.mainTexture == null
                ? GetAlbedoTexturesWithoutMainTexture(request)
                : base.GetAlbedoSourceTextures(request);
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateAlbedo(AlbedoBakeRequest request, Action<Texture2D> completion)
        {
            var texturesWithoutMainTexture = Material.mainTexture == null ? GetAlbedoTexturesWithoutMainTexture(request) : new Texture[0];
            if (texturesWithoutMainTexture.Length > 0)
            {
                // The baked texture takes the size of the main texture, so bake a copy which has a white texture as large as
                // the textures to bake.
                var whiteTexture = CreateWhiteTexture(texturesWithoutMainTexture.Max(t => t.width), texturesWithoutMainTexture.Max(t => t.height));
                var texturedMat = new PoiyomiMaterial(new Material(Material));
                texturedMat.Material.mainTexture = whiteTexture;
                return texturedMat.GenerateAlbedo(request, (texture) =>
                {
                    UnityEngine.Object.DestroyImmediate(texturedMat.Material);
                    UnityEngine.Object.DestroyImmediate(whiteTexture);
                    completion?.Invoke(texture);
                });
            }

            if (!request.FoldEmission)
            {
                // Bake a copy which excludes what the target renders by itself.
                var bakeMat = new PoiyomiMaterial(new Material(Material));

                // Emission is baked separately into the emission map, so it must not be baked into the
                // main texture. The EnableEmissionN setter no-ops on locked Poiyomi shaders where
                // the toggle property was stripped, which would leave emission enabled after the shader is
                // swapped to the bake shader (Hidden/VRCQuestTools/Poiyomi declares _EnableEmission*),
                // double-counting emission. Write 0 directly to the bake shader's properties instead so the
                // value persists through the swap regardless of whether the source shader is locked.
                bakeMat.Material.SetFloat("_EnableEmission", 0.0f);
                bakeMat.Material.SetFloat("_EnableEmission1", 0.0f);
                bakeMat.Material.SetFloat("_EnableEmission2", 0.0f);
                bakeMat.Material.SetFloat("_EnableEmission3", 0.0f);

                return bakeMat.BakeAlbedo(request, (texture) =>
                {
                    UnityEngine.Object.DestroyImmediate(bakeMat.Material);
                    completion?.Invoke(texture);
                });
            }

            return BakeAlbedo(request, completion);
        }

        /// <inheritdoc/>
        protected override void SetAlbedoBakeProperties(Material baker, AlbedoBakeRequest request)
        {
            if (!request.TargetRendersMatcap)
            {
                return;
            }

            // The target adds the matcap to the albedo, so darken the albedo where the matcap replaces it.
            var mainScale = MainTextureScale;
            var mainOffset = MainTextureOffset;
            var maskScale = MatcapMaskTextureScale;
            var maskOffset = MatcapMaskTextureOffset;
            baker.SetFloat("_VQT_MatcapReplacement", MatcapBaseColorReplacement);
            baker.SetTexture("_VQT_MatcapMask", MatcapMask);
            baker.SetVector("_VQT_MatcapMaskUV", new Vector4(maskScale.x, maskScale.y, maskOffset.x, maskOffset.y));
            baker.SetFloat("_VQT_MatcapMaskChannel", MatcapMaskChannel);
            baker.SetFloat("_VQT_MatcapMaskInvert", MatcapMaskInvert ? 1.0f : 0.0f);
            baker.SetVector("_VQT_MainTexUV", new Vector4(mainScale.x, mainScale.y, mainOffset.x, mainOffset.y));
        }

        /// <summary>
        /// Gets the textures which are baked into the albedo of a material which has no main texture.
        /// </summary>
        private Texture[] GetAlbedoTexturesWithoutMainTexture(AlbedoBakeRequest request)
        {
            var textures = request.FoldEmission ? GetEmissionChannelTextures() : new Texture[0];
            return UsesMatcapMaskForAlbedo(request) ? textures.Prepend(MatcapMask).ToArray() : textures;
        }

        private bool UsesMatcapMaskForAlbedo(AlbedoBakeRequest request)
        {
            return request.TargetRendersMatcap && MatcapMask != null && MatcapBaseColorReplacement > 0.0f;
        }

        private AsyncCallbackRequest BakeAlbedo(AlbedoBakeRequest request, Action<Texture2D> completion)
        {
            return base.GenerateAlbedo(request, completion);
        }
    }
}
