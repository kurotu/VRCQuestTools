// <copyright file="LilToonMaterial.Emission.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Emission source implementation of lilToon material.
    /// </content>
    internal partial class LilToonMaterial : IEmissionSource
    {
        /// <summary>
        /// Value of the emission blend mode properties which multiplies what is below the layer.
        /// </summary>
        private const int EmissionBlendModeMultiply = 3;

        /// <inheritdoc/>
        bool IEmissionSource.UseEmission => EmitsLight1st || EmitsLight2nd;

        /// <inheritdoc/>
        bool IEmissionSource.UseEmissionMap
        {
            get
            {
                // A layer which multiplies the main color varies over the surface even without its own textures.
                if (UseEmission && (EmissionMap != null || EmissionBlendMask != null || EmissionBlend < 1.0f || EmissionMainStrength > 0.0f))
                {
                    return true;
                }
                if (UseEmission2nd && (Emission2ndMap != null || Emission2ndBlendMask != null || Emission2ndBlend < 1.0f || Emission2ndMainStrength > 0.0f))
                {
                    return true;
                }
                return UseEmission && UseEmission2nd;
            }
        }

        /// <inheritdoc/>
        Color IEmissionSource.EmissionColor
        {
            get
            {
                if (UseEmission && UseEmission2nd)
                {
                    return Color.white;
                }
                if (UseEmission)
                {
                    return EmissionColor;
                }
                if (UseEmission2nd)
                {
                    return Emission2ndColor;
                }
                return Color.black;
            }
        }

        /// <inheritdoc/>
        float IEmissionSource.EmissionStrength
        {
            get
            {
                // A single layer which is not baked is applied by its blend times the alpha of its color. Two layers are
                // always baked, and the bake applies both.
                if (UseEmission && UseEmission2nd)
                {
                    return 1.0f;
                }
                if (UseEmission)
                {
                    return EmissionBlend * EmissionColor.a;
                }
                if (UseEmission2nd)
                {
                    return Emission2ndBlend * Emission2ndColor.a;
                }
                return 1.0f;
            }
        }

        /// <inheritdoc/>
        float IEmissionSource.EmissionMapIntensity
        {
            get
            {
                // The maps, the masks and the alpha only darken the layers, and no blend mode noticeably exceeds the sum of the
                // layers unless the sum already exceeds the intensity which any target can represent.
                var sum = Color.black;
                if (UseEmission)
                {
                    sum += EmissionColor * EmissionBlend;
                }
                if (UseEmission2nd)
                {
                    sum += Emission2ndColor * Emission2ndBlend;
                }
                return sum.maxColorComponent;
            }
        }

        /// <inheritdoc/>
        TextureUV IEmissionSource.EmissionMapUV => TextureUV.MeshUV0Identity;

        /// <summary>
        /// Gets a value indicating whether the 1st emission is enabled and emits light by itself. A layer which multiplies what
        /// is below it only darkens it.
        /// </summary>
        internal bool EmitsLight1st => UseEmission && Mathf.RoundToInt(Material.GetFloat("_EmissionBlendMode")) != EmissionBlendModeMultiply;

        /// <summary>
        /// Gets a value indicating whether the 2nd emission is enabled and emits light by itself. A layer which multiplies what
        /// is below it only darkens it.
        /// </summary>
        internal bool EmitsLight2nd => UseEmission2nd && Mathf.RoundToInt(Material.GetFloat("_Emission2ndBlendMode")) != EmissionBlendModeMultiply;

        /// <summary>
        /// Gets a value indicating whether an enabled emission layer multiplies the main color.
        /// </summary>
        private bool UseMainColorInEmission => (UseEmission && EmissionMainStrength > 0.0f) || (UseEmission2nd && Emission2ndMainStrength > 0.0f);

        /// <inheritdoc/>
        AsyncCallbackRequest IEmissionSource.GenerateEmissionMap(AlbedoBakeRequest albedo, TextureSizeLimit maxTextureSize, float whiteIntensity, Action<Texture2D> completion)
        {
            Texture2D main = null;
            var mTask = ((IAlbedoSource)this).GenerateAlbedo(albedo, (tex) =>
            {
                main = tex;
            });
            mTask.WaitForCompletion();

            var bakeMat = new Material(Material);
            bakeMat.parent = null;
            bakeMat.shader = Shader.Find("Hidden/VRCQuestTools/lilToon/Emission");
            Utils.ColorUtility.CopyLinearColors(Material, bakeMat);
            bakeMat.SetTexture("_VQT_AlbedoTex", main);
            bakeMat.SetFloat("_VQT_WhiteIntensity", whiteIntensity);

            // The bake renders mesh UV0, as the baked emission map is used. lilToon samples the albedo and the blend masks
            // on the main texture UV, so apply the main texture tiling to them. The emission maps keep their own tiling.
            var mainST = (MainTextureScale, MainTextureOffset);
            bakeMat.SetTextureScale("_VQT_AlbedoTex", MainTextureScale);
            bakeMat.SetTextureOffset("_VQT_AlbedoTex", MainTextureOffset);
            var (maskScale, maskOffset) = new TextureUV(TextureUVBasis.MainUV, EmissionBlendMaskTextureScale, EmissionBlendMaskTextureOffset).ToMeshUV0Tiling(mainST);
            bakeMat.SetTextureScale("_EmissionBlendMask", maskScale);
            bakeMat.SetTextureOffset("_EmissionBlendMask", maskOffset);
            var (mask2ndScale, mask2ndOffset) = new TextureUV(TextureUVBasis.MainUV, Emission2ndBlendMaskTextureScale, Emission2ndBlendMaskTextureOffset).ToMeshUV0Tiling(mainST);
            bakeMat.SetTextureScale("_Emission2ndBlendMask", mask2ndScale);
            bakeMat.SetTextureOffset("_Emission2ndBlendMask", mask2ndOffset);

            // Disabled layers are not baked, so their textures must not size or limit the bake.
            var layerTextures = new List<Texture>(4);
            if (UseEmission)
            {
                layerTextures.Add(EmissionMap);
                layerTextures.Add(EmissionBlendMask);
            }
            if (UseEmission2nd)
            {
                layerTextures.Add(Emission2ndMap);
                layerTextures.Add(Emission2ndBlendMask);
            }

            var sourceWidth = 4;
            var sourceHeight = 4;
            foreach (var texture in layerTextures)
            {
                if (texture)
                {
                    sourceWidth = Mathf.Max(sourceWidth, texture.width);
                    sourceHeight = Mathf.Max(sourceHeight, texture.height);
                }
            }

            // A layer which multiplies the main color samples the baked albedo, so keep its detail.
            if (main && UseMainColorInEmission)
            {
                sourceWidth = Mathf.Max(sourceWidth, main.width);
                sourceHeight = Mathf.Max(sourceHeight, main.height);
            }

            // Check platform override settings from source textures used in emission shader
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(layerTextures.ToArray());
            var maxSize = platformOverride?.MaxTextureSize ?? (int)maxTextureSize;

            var (targetWidth, targetHeight) = TextureUtility.AspectFitReduction(sourceWidth, sourceHeight, maxSize);
            var rt = RenderTexture.GetTemporary(targetWidth, targetHeight, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(EmissionMap, rt, bakeMat);
            return TextureUtility.RequestReadbackRenderTexture(rt, true, false, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(bakeMat);
                if (main != null)
                {
                    UnityEngine.Object.DestroyImmediate(main);
                }
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        Texture[] IEmissionSource.GetEmissionMapSourceTextures()
        {
            // The blend masks and the main texture represent the emission only when no emission map does.
            var textures = new List<Texture>(GetEmissionColorTextures());

            if (UseEmission && EmissionBlendMask != null)
            {
                textures.Add(EmissionBlendMask);
            }

            if (UseEmission2nd && Emission2ndBlendMask != null)
            {
                textures.Add(Emission2ndBlendMask);
            }

            if (UseMainColorInEmission && Material.mainTexture != null)
            {
                textures.Add(Material.mainTexture);
            }

            return textures.ToArray();
        }

        /// <inheritdoc/>
        (int MaxTextureSize, TextureFormat Format)? IEmissionSource.GetEmissionMapPlatformOverride()
        {
            // Only use color textures
            return TextureUtility.GetBestPlatformOverrideSettings(GetEmissionColorTextures());
        }

        /// <summary>
        /// Gets the emission maps of the enabled emission layers.
        /// </summary>
        /// <returns>Emission maps without null.</returns>
        private Texture[] GetEmissionColorTextures()
        {
            var textures = new List<Texture>(2);

            if (UseEmission && EmissionMap != null)
            {
                textures.Add(EmissionMap);
            }

            if (UseEmission2nd && Emission2ndMap != null)
            {
                textures.Add(Emission2ndMap);
            }

            return textures.ToArray();
        }
    }
}
