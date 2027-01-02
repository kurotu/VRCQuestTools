// <copyright file="LilToonMaterial.Occlusion.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Occlusion source implementation of lilToon material.
    /// </content>
    internal partial class LilToonMaterial : IOcclusionSource
    {
        /// <inheritdoc/>
        bool IOcclusionSource.UseOcclusionMap => UseShadow && AOMap != null;

        /// <inheritdoc/>
        /// <remarks>lilToon samples _ShadowBorderMask with the main texture UV and ignores its own tiling and offset.</remarks>
        TextureUV IOcclusionSource.OcclusionMapUV => TextureUV.MainUVIdentity;

        /// <inheritdoc/>
        /// <remarks>Shadow colors and strength are baked into the generated map.</remarks>
        float IOcclusionSource.OcclusionStrength => 1.0f;

        /// <inheritdoc/>
        /// <remarks>_ShadowStrengthMask and shadow color textures are not considered.</remarks>
        AsyncCallbackRequest IOcclusionSource.GenerateOcclusionMap(bool targetRendersShadowTint, TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            var aoMap = AOMap;

            // Check platform override settings from source texture
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(aoMap);
            var maxSize = platformOverride?.MaxTextureSize ?? (int)maxTextureSize;

            var (width, height) = TextureUtility.AspectFitReduction(aoMap.width, aoMap.height, maxSize);

            var rt = RenderTexture.GetTemporary(aoMap.width, aoMap.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            BakeOcclusion(rt, !targetRendersShadowTint);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);
            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        Texture[] IOcclusionSource.GetOcclusionMapSourceTextures()
        {
            return AOMap != null ? new[] { AOMap } : new Texture[0];
        }

        /// <inheritdoc/>
        (int MaxTextureSize, TextureFormat Format)? IOcclusionSource.GetOcclusionMapPlatformOverride()
        {
            return TextureUtility.GetBestPlatformOverrideSettings(((IOcclusionSource)this).GetOcclusionMapSourceTextures());
        }

        /// <summary>
        /// Gets the strength k with which <c>lerp(1, AO map, k)</c> is the closest to the generated occlusion map.
        /// It is for assigning the original AO map to the material without generating a texture.
        /// </summary>
        /// <returns>Strength for the G channel of the original AO map.</returns>
        internal float GetOriginalOcclusionMapStrength()
        {
            // Shadows are not proportional to the AO map, so bake them for the original pixels and average the results.
            var aoMap = AOMap;
            var (width, height) = TextureUtility.AspectFitReduction(aoMap.width, aoMap.height, 64);
            var rt = RenderTexture.GetTemporary(aoMap.width, aoMap.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var readable = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            var prev = RenderTexture.active;
            var numerator = 0.0f;
            var denominator = 0.0f;
            try
            {
                BakeOcclusion(rt, false);
                TextureUtility.DownscaleBlit(rt, false, rt2);
                RenderTexture.active = rt2;
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                foreach (var pixel in readable.GetPixels())
                {
                    numerator += pixel.r;
                    denominator += pixel.b;
                }
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(readable);
            }
            return denominator > 0.0f ? Mathf.Clamp01(numerator / denominator) : 1.0f;
        }

        private void BakeOcclusion(RenderTexture destination, bool includeShadowTint)
        {
            // Contrast (_ShadowMainStrength) multiplies the shadow color by the main color.
            if (!includeShadowTint || ShadowMainStrength <= 0.0f)
            {
                BlitOcclusion(destination, null);
                return;
            }

            using var main = DisposableObject.New(BakeMain());
            var width = Mathf.Min(main.Object.width, destination.width);
            var height = Mathf.Min(main.Object.height, destination.height);
            var albedo = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                TextureUtility.DownscaleBlit(main.Object, true, albedo);
                BlitOcclusion(destination, albedo);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(albedo);
            }
        }

        private void BlitOcclusion(RenderTexture destination, RenderTexture shadowTint)
        {
            using var bakeMat = DisposableObject.New(new Material(Material)
            {
                parent = null,
                shader = Shader.Find("Hidden/VRCQuestTools/lilToon/Occlusion"),
            });
            if (shadowTint)
            {
                bakeMat.Object.SetTexture("_VQT_AlbedoTex", shadowTint);
                bakeMat.Object.SetFloat("_VQT_IncludeShadowTint", 1.0f);
            }
            Graphics.Blit(null, destination, bakeMat.Object);
        }
    }
}
