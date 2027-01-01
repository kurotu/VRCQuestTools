// <copyright file="PoiyomiMaterial.Emission.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Emission source implementation of Poiyomi material.
    /// </content>
    internal partial class PoiyomiMaterial : IEmissionSource
    {
        /// <inheritdoc/>
        bool IEmissionSource.UseEmission => UseEmission;

        /// <inheritdoc/>
        /// <remarks>Two or more enabled channels are combined by the bake even without textures, because a single color
        /// cannot represent them (lilToon conversion does the same for its two emission layers).</remarks>
        bool IEmissionSource.UseEmissionMap =>
            IsEmissionChannelTexturized(EnableEmission0, EmissionMap0, EmissionMask0, EmissionBaseColorAsMap0)
                || IsEmissionChannelTexturized(EnableEmission1, EmissionMap1, EmissionMask1, EmissionBaseColorAsMap1)
                || IsEmissionChannelTexturized(EnableEmission2, EmissionMap2, EmissionMask2, EmissionBaseColorAsMap2)
                || IsEmissionChannelTexturized(EnableEmission3, EmissionMap3, EmissionMask3, EmissionBaseColorAsMap3)
                || GetEnabledEmissionChannels().Skip(1).Any();

        /// <inheritdoc/>
        Color IEmissionSource.EmissionColor
        {
            get
            {
                var enabledChannels = GetEnabledEmissionChannels().ToList();
                if (enabledChannels.Count > 1)
                {
                    return Color.white;
                }

                return enabledChannels.Count == 1
                    ? GetEmissionColorByIndex(enabledChannels[0])
                    : Color.black;
            }
        }

        /// <inheritdoc/>
        float IEmissionSource.EmissionStrength
        {
            get
            {
                var channels = GetEnabledEmissionChannels().ToArray();
                if (channels.Length != 1)
                {
                    return 1.0f;
                }

                return GetEmissionStrengthByIndex(channels[0]);
            }
        }

        /// <inheritdoc/>
        float IEmissionSource.EmissionMapIntensity =>
            GetEnabledEmissionChannels()
                .Select(i => GetEmissionColorByIndex(i) * GetEmissionStrengthByIndex(i))
                .Aggregate(Color.black, (sum, color) => sum + color)
                .maxColorComponent;

        /// <inheritdoc/>
        TextureUV IEmissionSource.EmissionMapUV => TextureUV.MeshUV0Identity;

        /// <inheritdoc/>
        AsyncCallbackRequest IEmissionSource.GenerateEmissionMap(AlbedoBakeRequest albedo, TextureSizeLimit maxTextureSize, float whiteIntensity, Action<Texture2D> completion)
        {
            Texture2D main = null;
            ((IAlbedoSource)this).GenerateAlbedo(albedo, (tex) =>
            {
                main = tex;
            }).WaitForCompletion();

            var shader = Shader.Find("Hidden/VRCQuestTools/Poiyomi/Emission");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader not found: Hidden/VRCQuestTools/Poiyomi/Emission");
            }

            var bakeMat = new Material(shader);
            bakeMat.parent = null;
            bakeMat.SetTexture("_VQT_AlbedoTex", main);

            // The bake renders mesh UV0, as the baked emission map is used, while Base Color as Map samples the albedo on
            // the main texture UV.
            bakeMat.SetTextureScale("_VQT_AlbedoTex", MainTextureScale);
            bakeMat.SetTextureOffset("_VQT_AlbedoTex", MainTextureOffset);
            SetEmissionBakeProperties(bakeMat);
            bakeMat.SetFloat("_VQT_WhiteIntensity", whiteIntensity);

            var (sourceWidth, sourceHeight) = GetEmissionSourceSize(main);
            var platformOverride = ((IEmissionSource)this).GetEmissionMapPlatformOverride();
            var maxSize = platformOverride?.MaxTextureSize ?? (int)maxTextureSize;
            var (targetWidth, targetHeight) = TextureUtility.AspectFitReduction(sourceWidth, sourceHeight, maxSize);

            var rt = RenderTexture.GetTemporary(targetWidth, targetHeight, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(null, rt, bakeMat);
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
            // The main texture represents the emission only when no emission texture does.
            var textures = GetEmissionChannelTextures();
            if (GetEnabledEmissionChannels().Any(GetEmissionBaseColorAsMapByIndex) && Material.mainTexture != null)
            {
                return textures.Append(Material.mainTexture).ToArray();
            }
            return textures;
        }

        /// <inheritdoc/>
        (int MaxTextureSize, TextureFormat Format)? IEmissionSource.GetEmissionMapPlatformOverride()
        {
            // Disabled channels are not baked, so their textures must not limit the bake or its compression.
            return TextureUtility.GetBestPlatformOverrideSettings(GetEmissionChannelTextures());
        }

        /// <summary>
        /// Enumerates the enabled emission channels in ascending order.
        /// </summary>
        /// <returns>Enabled emission channel indices (0-3).</returns>
        internal IEnumerable<int> GetEnabledEmissionChannels()
        {
            if (EnableEmission0)
            {
                yield return 0;
            }

            if (EnableEmission1)
            {
                yield return 1;
            }

            if (EnableEmission2)
            {
                yield return 2;
            }

            if (EnableEmission3)
            {
                yield return 3;
            }
        }

        /// <summary>
        /// Gets the emission map of the emission channel.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Emission map.</returns>
        internal Texture GetEmissionMapByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return EmissionMap0;
                case 1:
                    return EmissionMap1;
                case 2:
                    return EmissionMap2;
                case 3:
                    return EmissionMap3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets the emission color of the emission channel.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Emission color as a material color (sRGB, may be HDR).</returns>
        internal Color GetEmissionColorByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return EmissionColor0;
                case 1:
                    return EmissionColor1;
                case 2:
                    return EmissionColor2;
                case 3:
                    return EmissionColor3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets the emission strength of the emission channel. It is 0 when the channel never glows because an invert is
        /// enabled without a mask, which Poiyomi treats as an inverted white mask.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Emission strength.</returns>
        internal float GetEmissionStrengthByIndex(int index)
        {
            if (GetEmissionMaskInvertByIndex(index) && GetEmissionMaskByIndex(index) == null)
            {
                return 0.0f;
            }

            switch (index)
            {
                case 0:
                    return EmissionStrength0;
                case 1:
                    return EmissionStrength1;
                case 2:
                    return EmissionStrength2;
                case 3:
                    return EmissionStrength3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets whether the emission channel multiplies the base color (Base Color as Map).
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>True when the channel uses Base Color as Map.</returns>
        internal bool GetEmissionBaseColorAsMapByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return EmissionBaseColorAsMap0;
                case 1:
                    return EmissionBaseColorAsMap1;
                case 2:
                    return EmissionBaseColorAsMap2;
                case 3:
                    return EmissionBaseColorAsMap3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets the emission mask of the emission channel.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Emission mask.</returns>
        internal Texture GetEmissionMaskByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return EmissionMask0;
                case 1:
                    return EmissionMask1;
                case 2:
                    return EmissionMask2;
                case 3:
                    return EmissionMask3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets the tiling and offset of the emission mask of the emission channel.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Scale and offset.</returns>
        internal (Vector2 Scale, Vector2 Offset) GetEmissionMaskTextureSTByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return (EmissionMaskTextureScale0, EmissionMaskTextureOffset0);
                case 1:
                    return (EmissionMaskTextureScale1, EmissionMaskTextureOffset1);
                case 2:
                    return (EmissionMaskTextureScale2, EmissionMaskTextureOffset2);
                case 3:
                    return (EmissionMaskTextureScale3, EmissionMaskTextureOffset3);
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets the component of the emission mask which the emission channel reads (0: R, 1: G, 2: B, 3: A).
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>Mask component index.</returns>
        internal int GetEmissionMaskChannelByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return Mathf.RoundToInt(EmissionMaskChannel0);
                case 1:
                    return Mathf.RoundToInt(EmissionMaskChannel1);
                case 2:
                    return Mathf.RoundToInt(EmissionMaskChannel2);
                case 3:
                    return Mathf.RoundToInt(EmissionMaskChannel3);
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>
        /// Gets whether the emission mask of the emission channel is inverted.
        /// </summary>
        /// <param name="index">Emission channel index (0-3).</param>
        /// <returns>True when the mask is inverted.</returns>
        internal bool GetEmissionMaskInvertByIndex(int index)
        {
            if (index < 0 || index > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return GetFloatProperty(index == 0 ? "_EmissionMaskInvert" : $"_EmissionMaskInvert{index}") > 0.5f;
        }

        private static bool IsEmissionChannelTexturized(bool enabled, Texture map, Texture mask, bool baseColorAsMap)
            => enabled && (map != null || mask != null || baseColorAsMap);

        /// <summary>
        /// Gets the emission maps of the enabled emission channels, followed by their masks.
        /// </summary>
        /// <returns>Emission textures without null.</returns>
        private Texture[] GetEmissionChannelTextures()
        {
            var channels = GetEnabledEmissionChannels().ToArray();
            return channels.Select(GetEmissionMapByIndex)
                .Concat(channels.Select(GetEmissionMaskByIndex))
                .Where(t => t != null)
                .ToArray();
        }

        private void SetEmissionBakeProperties(Material bakeMat)
        {
            bakeMat.SetFloat("_EnableEmission", EnableEmission0 ? 1.0f : 0.0f);
            bakeMat.SetTexture("_EmissionMap", EmissionMap0);
            bakeMat.SetTextureScale("_EmissionMap", EmissionMapTextureScale0);
            bakeMat.SetTextureOffset("_EmissionMap", EmissionMapTextureOffset0);
            Utils.ColorUtility.SetLinearColor(bakeMat, "_EmissionColor", EmissionColor0);
            bakeMat.SetTexture("_EmissionMask", EmissionMask0);
            bakeMat.SetTextureScale("_EmissionMask", EmissionMaskTextureScale0);
            bakeMat.SetTextureOffset("_EmissionMask", EmissionMaskTextureOffset0);
            bakeMat.SetFloat("_EmissionMaskChannel", EmissionMaskChannel0);
            bakeMat.SetFloat("_EmissionMaskInvert", GetEmissionMaskInvertByIndex(0) ? 1.0f : 0.0f);
            bakeMat.SetFloat("_EmissionStrength", EmissionStrength0);
            bakeMat.SetFloat("_EmissionBaseColorAsMap", EmissionBaseColorAsMap0 ? 1.0f : 0.0f);

            bakeMat.SetFloat("_EnableEmission1", EnableEmission1 ? 1.0f : 0.0f);
            bakeMat.SetTexture("_EmissionMap1", EmissionMap1);
            bakeMat.SetTextureScale("_EmissionMap1", EmissionMapTextureScale1);
            bakeMat.SetTextureOffset("_EmissionMap1", EmissionMapTextureOffset1);
            Utils.ColorUtility.SetLinearColor(bakeMat, "_EmissionColor1", EmissionColor1);
            bakeMat.SetTexture("_EmissionMask1", EmissionMask1);
            bakeMat.SetTextureScale("_EmissionMask1", EmissionMaskTextureScale1);
            bakeMat.SetTextureOffset("_EmissionMask1", EmissionMaskTextureOffset1);
            bakeMat.SetFloat("_EmissionMaskChannel1", EmissionMaskChannel1);
            bakeMat.SetFloat("_EmissionMaskInvert1", GetEmissionMaskInvertByIndex(1) ? 1.0f : 0.0f);
            bakeMat.SetFloat("_EmissionStrength1", EmissionStrength1);
            bakeMat.SetFloat("_EmissionBaseColorAsMap1", EmissionBaseColorAsMap1 ? 1.0f : 0.0f);

            bakeMat.SetFloat("_EnableEmission2", EnableEmission2 ? 1.0f : 0.0f);
            bakeMat.SetTexture("_EmissionMap2", EmissionMap2);
            bakeMat.SetTextureScale("_EmissionMap2", EmissionMapTextureScale2);
            bakeMat.SetTextureOffset("_EmissionMap2", EmissionMapTextureOffset2);
            Utils.ColorUtility.SetLinearColor(bakeMat, "_EmissionColor2", EmissionColor2);
            bakeMat.SetTexture("_EmissionMask2", EmissionMask2);
            bakeMat.SetTextureScale("_EmissionMask2", EmissionMaskTextureScale2);
            bakeMat.SetTextureOffset("_EmissionMask2", EmissionMaskTextureOffset2);
            bakeMat.SetFloat("_EmissionMaskChannel2", EmissionMaskChannel2);
            bakeMat.SetFloat("_EmissionMaskInvert2", GetEmissionMaskInvertByIndex(2) ? 1.0f : 0.0f);
            bakeMat.SetFloat("_EmissionStrength2", EmissionStrength2);
            bakeMat.SetFloat("_EmissionBaseColorAsMap2", EmissionBaseColorAsMap2 ? 1.0f : 0.0f);

            bakeMat.SetFloat("_EnableEmission3", EnableEmission3 ? 1.0f : 0.0f);
            bakeMat.SetTexture("_EmissionMap3", EmissionMap3);
            bakeMat.SetTextureScale("_EmissionMap3", EmissionMapTextureScale3);
            bakeMat.SetTextureOffset("_EmissionMap3", EmissionMapTextureOffset3);
            Utils.ColorUtility.SetLinearColor(bakeMat, "_EmissionColor3", EmissionColor3);
            bakeMat.SetTexture("_EmissionMask3", EmissionMask3);
            bakeMat.SetTextureScale("_EmissionMask3", EmissionMaskTextureScale3);
            bakeMat.SetTextureOffset("_EmissionMask3", EmissionMaskTextureOffset3);
            bakeMat.SetFloat("_EmissionMaskChannel3", EmissionMaskChannel3);
            bakeMat.SetFloat("_EmissionMaskInvert3", GetEmissionMaskInvertByIndex(3) ? 1.0f : 0.0f);
            bakeMat.SetFloat("_EmissionStrength3", EmissionStrength3);
            bakeMat.SetFloat("_EmissionBaseColorAsMap3", EmissionBaseColorAsMap3 ? 1.0f : 0.0f);
        }

        private (int Width, int Height) GetEmissionSourceSize(Texture albedo)
        {
            var width = 4;
            var height = 4;

            foreach (var idx in GetEnabledEmissionChannels())
            {
                // A channel with Base Color as Map samples the baked albedo, so keep its detail.
                if (albedo && GetEmissionBaseColorAsMapByIndex(idx))
                {
                    width = Mathf.Max(width, albedo.width);
                    height = Mathf.Max(height, albedo.height);
                }

                var map = GetEmissionMapByIndex(idx);
                if (map)
                {
                    width = Mathf.Max(width, map.width);
                    height = Mathf.Max(height, map.height);
                }

                var mask = GetEmissionMaskByIndex(idx);
                if (mask)
                {
                    width = Mathf.Max(width, mask.width);
                    height = Mathf.Max(height, mask.height);
                }
            }

            return (width, height);
        }
    }
}
