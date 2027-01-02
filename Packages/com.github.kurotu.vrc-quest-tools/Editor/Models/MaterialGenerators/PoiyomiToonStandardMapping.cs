// <copyright file="PoiyomiToonStandardMapping.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using UnityEngine;
using UnityEngine.Rendering;
using static KRT.VRCQuestTools.Models.ToonStandardGenerator;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Toon Standard mapping for Poiyomi materials.
    /// </summary>
    internal class PoiyomiToonStandardMapping : ToonStandardSourceMapping
    {
        private readonly PoiyomiMaterial poiyomiMaterial;
        private readonly Lazy<(Color Color, float Intensity)> lilToonRimLight;

        /// <summary>
        /// Initializes a new instance of the <see cref="PoiyomiToonStandardMapping"/> class.
        /// </summary>
        /// <param name="material">Poiyomi material.</param>
        /// <param name="settings">Convert settings.</param>
        /// <param name="sharedBlackTexture">Shared black texture to disable emission.</param>
        internal PoiyomiToonStandardMapping(PoiyomiMaterial material, ToonStandardConvertSettings settings, Texture2D sharedBlackTexture)
            : base(settings, sharedBlackTexture)
        {
            this.poiyomiMaterial = material;
            lilToonRimLight = new Lazy<(Color Color, float Intensity)>(() =>
            {
                // The mask option uses only the red channel of the texture. Otherwise, it works in the same way as lilToon.
                var texture = poiyomiMaterial.RimColorTex;
                var maskOnly = poiyomiMaterial.RimMaskOnlyMask;
                var averageTexture = texture != null
                    ? TextureUtility.GetAverageColor(texture, pixel => maskOnly ? new Color(pixel.r, pixel.r, pixel.r) : ScaleRGB(pixel, pixel.a))
                    : Color.white;
                return GetLilToonRimLight(poiyomiMaterial.RimColorLilToon, averageTexture);
            });
        }

        /// <summary>
        /// The Poiyomi feature that provides specular/reflection inputs for the conversion.
        /// </summary>
        private enum SpecularSource
        {
            /// <summary>No specular/reflection feature is enabled.</summary>
            None,

            /// <summary>Mochie BRDF "Reflections &amp; Specular" (_MochieBRDF).</summary>
            Mochie,

            /// <summary>Stylized Reflections, UnityChan mode (_StylizedSpecular, _StylizedReflectionMode==0).</summary>
            StylizedUnityChan,

            /// <summary>Stylized Reflections, lilToon mode (_StylizedSpecular, _StylizedReflectionMode==1).</summary>
            StylizedLilToon,
        }

        /// <inheritdoc/>
        internal override Material ConvertToToonStandard()
        {
            var newMaterial = new ToonStandardMaterialWrapper();
            newMaterial.Name = poiyomiMaterial.Material.name;

            newMaterial.MainTexture = poiyomiMaterial.Material.mainTexture;
            newMaterial.MainTextureScale = poiyomiMaterial.MainTextureScale;
            newMaterial.MainTextureOffset = poiyomiMaterial.MainTextureOffset;
            newMaterial.MainColor = Utils.ColorUtility.LinearToLdr(Utils.ColorUtility.GetLinearColor(poiyomiMaterial.Material, "_Color"));

            // Vertex color: Poiyomi blends vertex color by amount (_MainVertexColoring Range 0-1),
            // but ToonStandard only has a boolean toggle. Enable when blend > 50%.
            // Partial blend amounts and per-channel vertex color (_MainColorAdjustTexture R/G/B/A packing)
            // cannot be reproduced in ToonStandard.
            newMaterial.UseVertexColor = poiyomiMaterial.UseVertexColor;

            if (((INormalMapSource)poiyomiMaterial).UseNormalMap && Settings.useNormalMap)
            {
                newMaterial.UseNormalMap = true;
                newMaterial.NormalMap = poiyomiMaterial.NormalMap;
                newMaterial.NormalMapTextureScale = poiyomiMaterial.NormalMapTextureScale;
                newMaterial.NormalMapTextureOffset = poiyomiMaterial.NormalMapTextureOffset;
                newMaterial.NormalMapScale = poiyomiMaterial.NormalMapScale;
            }

            // NOT SUPPORTED: _DetailNormalMap - Poiyomi's detail normal system (UV selectors,
            // stochastic sampling) differs structurally from ToonStandard's USE_DETAIL_MAPS.
            // ToonStandard does support detail maps, but mapping without a detail albedo/mask would
            // produce incomplete results. Skipped intentionally.

            newMaterial.Culling = poiyomiMaterial.CullMode;
            newMaterial.ShadowRamp = poiyomiMaterial.UseShadow
                ? Settings.fallbackShadowRamp
                : ToonStandardMaterialWrapper.RampTexture.Flat;

            // NOT SUPPORTED: _LightingDetailShadowMaps (detail shadow), _LightingShadowMasks (shadow mask layers)
            // - Poiyomi's detail shadow system uses a packed 4-channel texture with per-channel strength and
            //   blending modes. ToonStandard has no equivalent detail shadow layer.

            // Map Poiyomi's minimum brightness to ToonStandard's MinBrightness (clamped to 0-0.1 range).
            newMaterial.MinBrightness = Mathf.Min(poiyomiMaterial.LightingMinLightBrightness, 0.1f);

            // NOTE: _LightingCapEnabled ("Limit Brightness") maps to ToonStandard's _LimitBrightness.
            // ToonStandard's default is 1 (enabled), which is a safe default. Disabling it is not exposed
            // through ToonStandardMaterialWrapper and is intentionally left at the default.

            if (poiyomiMaterial.UseEmission && Settings.useEmission)
            {
                SetEmissionWithoutTextureGeneration(newMaterial);
            }
            else
            {
                newMaterial.EmissionMap = SharedBlackTexture;
                newMaterial.EmissionColor = Color.black;
            }

            // NOT SUPPORTED: _Decal / _Decal1 / _Decal2 / _Decal3 - ToonStandard has no decal system.
            // NOT SUPPORTED: _EnableOutlines - Outline is a separate shader (ToonStandardOutline) and
            //   cannot be merged into this material conversion.
            // NOT SUPPORTED: _Mode (transparency/fade/cutout) - ToonStandard is Opaque-only.
            //   Non-opaque blend modes (Fade, Transparent, Additive, etc.) have no equivalent.
            // NOT SUPPORTED: Color grading (_Saturation, _MainColorAdjustTexture R/G/B mask, _Value) -
            //   ToonStandard has no color grading post-processing.

            if (((IOcclusionSource)poiyomiMaterial).UseOcclusionMap && Settings.useOcclusion)
            {
                var (aoChannel, aoStrength) = poiyomiMaterial.GetPrimaryAOChannelAndStrength();
                newMaterial.UseOcclusion = true;
                newMaterial.OcclusionMap = poiyomiMaterial.AOMap;
                newMaterial.OcclusionMapTextureScale = poiyomiMaterial.AOMapTextureScale;
                newMaterial.OcclusionMapTextureOffset = poiyomiMaterial.AOMapTextureOffset;
                newMaterial.OcclusionMapChannel = ChannelIndexToMaskChannel(aoChannel);
                newMaterial.OcclusionStrength = aoStrength;
            }

            // Specular/reflections: Stylized Reflections (_StylizedSpecular) take priority over the
            // Mochie BRDF "Reflections & Specular" (_MochieBRDF). The active source is resolved by
            // GetSpecularSource() and read through the unified accessors below.
            if (GetUseSpecular() && Settings.useSpecular)
            {
                var (metallicScale, metallicOffset) = GetSpecularMetallicMapST();
                var (glossScale, glossOffset) = GetSpecularGlossMapST();
                newMaterial.UseSpecular = true;

                var source = GetSpecularSource();
                newMaterial.MetallicMapTextureScale = metallicScale;
                newMaterial.MetallicMapTextureOffset = metallicOffset;
                if (source == SpecularSource.Mochie)
                {
                    SetMochieMetallicWithoutBake(newMaterial);
                }
                else
                {
                    // lilToon _MetallicGlossMap stores metallic in R.
                    newMaterial.MetallicMap = GetSpecularMetallicTexture();
                    newMaterial.MetallicMapChannel = ToonStandardMaterialWrapper.MaskChannel.R;
                    newMaterial.MetallicStrength = GetMetallicStrength();
                }

                // An inverted Mochie map (1 - multiplier * map) cannot be expressed without texture generation,
                // so the map is dropped and treated as white.
                var dropGlossMap = source == SpecularSource.Mochie && poiyomiMaterial.RoughnessMapInvert;
                newMaterial.GlossMap = dropGlossMap ? null : GetSpecularGlossTexture();
                newMaterial.GlossMapTextureScale = glossScale;
                newMaterial.GlossMapTextureOffset = glossOffset;
                newMaterial.GlossMapChannel = ChannelIndexToMaskChannel(GetSpecularGlossChannel());
                newMaterial.GlossStrength = dropGlossMap ? 1.0f - poiyomiMaterial.RoughnessMultiplier : GetGlossStrength();
                newMaterial.Sharpness = GetSharpness();
                newMaterial.Reflectance = GetReflectance();
            }

            // An inverted mask cannot be expressed without texture generation. The matcap is dropped rather than being
            // displayed where the mask hides it.
            var hasInvertedMatcapMask = GetUseMatcapMask() && poiyomiMaterial.MatcapMaskInvert;
            if (GetUseMatcap() && Settings.useMatcap && !hasInvertedMatcapMask)
            {
                newMaterial.UseMatcap = true;
                newMaterial.Matcap = poiyomiMaterial.MatcapTexture;
                newMaterial.MatcapMask = poiyomiMaterial.MatcapMask;
                newMaterial.MatcapMaskTextureScale = poiyomiMaterial.MatcapMaskTextureScale;
                newMaterial.MatcapMaskTextureOffset = poiyomiMaterial.MatcapMaskTextureOffset;
                newMaterial.MatcapMaskChannel = ChannelIndexToMaskChannel(poiyomiMaterial.MatcapMaskChannel);

                // Toon Standard ignores the alpha of the matcap. The original texture is assigned directly, so the whole
                // matcap is weakened by the average alpha to keep colors hidden in the transparent part from standing out.
                newMaterial.MatcapStrength = GetMatcapMaskStrength() * poiyomiMaterial.MatcapTextureAverageAlpha;
                newMaterial.MatcapType = GetMapcapType();

                // The intensity cannot be multiplied to the matcap texture. An additive matcap can be weakened by the
                // strength instead, but not intensified.
                if (newMaterial.MatcapType == ToonStandardMaterialWrapper.MatcapTypeMode.Additive)
                {
                    newMaterial.MatcapStrength *= Mathf.Clamp01(poiyomiMaterial.MatcapIntensity);
                }

                // The main color cannot follow the mask, so the replacement is reproduced only without the mask.
                if (!GetUseMatcapMask())
                {
                    newMaterial.MainColor = DarkenReplacedMainColor(newMaterial.MainColor);
                }

                // ToonStandard provides only one MatCap slot. Poiyomi has two (_MatcapEnable / _Matcap2Enable);
                // PoiyomiMaterial selects the lowest-numbered enabled slot (PoiyomiMaterial.ActiveMatcapSlot),
                // so the other MatCap layer is dropped.
            }

            if (GetUseRimLighting() && Settings.useRimLighting)
            {
                newMaterial.UseRimLighting = true;
                newMaterial.RimColor = GetRimColor();
                newMaterial.RimAlbedoTint = GetRimAlbedoTint();
                newMaterial.RimIntensity = GetRimIntensity();
                newMaterial.RimRange = GetRimRange();
                newMaterial.RimSoftness = GetRimSoftness();
                newMaterial.RimEnvironmental = GetRimEnvironmental();

                // ToonStandard has only one rim slot. Poiyomi has two (_EnableRimLighting / _EnableRim2Lighting);
                // PoiyomiMaterial selects the lowest-numbered enabled slot (PoiyomiMaterial.ActiveRimSlot),
                // so the other rim layer is dropped.
            }

            // NOT SUPPORTED features with no ToonStandard equivalent:
            // - Dissolve / TPS Dissolve
            // - AudioLink effects (emission/rim modulation via AudioLink)
            // - Light Direction Masking for shadows
            // - Vertex Color partial blend (_MainVertexColoring as float) - ToonStandard is boolean only
            // - UV animation / panning (_MainTexPan, _EmissionMapPan, etc.) - no runtime animation support
            // - Panosphere / World Pos / Local Pos UV projections

            newMaterial.MainColor = CompensateMinBrightness(newMaterial.MainColor);

            return newMaterial;
        }

        /// <inheritdoc/>
        internal override Texture[] GetMatcapSourceTextures()
        {
            return poiyomiMaterial.MatcapTexture != null ? new[] { poiyomiMaterial.MatcapTexture } : new Texture[0];
        }

        /// <inheritdoc/>
        internal override Texture[] GetPackedMaskSourceTextures(TexturePack pack)
        {
            return pack.GetMasks()
                .Select(mask => GetMaskTexture(mask.MaskType))
                .Where(texture => texture != null)
                .ToArray();
        }

        /// <inheritdoc/>
        internal override (int MaxTextureSize, TextureFormat Format)? GetMatcapPlatformOverride()
        {
            return TextureUtility.GetBestPlatformOverrideSettings(GetMatcapSourceTextures());
        }

        /// <inheritdoc/>
        internal override (int MaxTextureSize, TextureFormat Format)? GetPackedMaskPlatformOverride(TexturePack pack)
        {
            return TextureUtility.GetBestPlatformOverrideSettings(GetPackedMaskSourceTextures(pack));
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateGlossMap(Action<Texture2D> completion)
        {
            var packed = (Texture2D)GetSpecularGlossTexture();
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(packed);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;
            var (width, height) = TextureUtility.AspectFitReduction(packed.width, packed.height, maxTextureSize);

            var swizzleMat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            swizzleMat.SetTexture("_Texture0", packed);
            swizzleMat.SetFloat("_Texture0Input", GetSpecularGlossChannel());
            swizzleMat.SetFloat("_Texture0Output", 3); // A
            if (GetSpecularSource() == SpecularSource.Mochie && poiyomiMaterial.RoughnessMapInvert)
            {
                // Poiyomi inverts the product of the multiplier and the map; bake 1 - multiplier * map (strength 1).
                swizzleMat.SetFloat("_Texture0Scale", -poiyomiMaterial.RoughnessMultiplier);
                swizzleMat.SetFloat("_Texture0Offset", 1.0f);
            }

            var rt = RenderTexture.GetTemporary(packed.width, packed.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, swizzleMat);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(swizzleMat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMatcap(Action<Texture2D> completion)
        {
            // The intensity can exceed 1. Bright pixels are clamped because the texture cannot hold values above 1.
            var color = ScaleRGB(poiyomiMaterial.MatcapColor, poiyomiMaterial.MatcapIntensity);
            if (!poiyomiMaterial.IsMatcapMultiplicative)
            {
                color = DarkenMatcapByAlbedoMix(color, poiyomiMaterial.MatcapAlbedoMix);
            }

            // The transparent part must have no effect: adding black or multiplying by white keeps the main color.
            var background = poiyomiMaterial.IsMatcapMultiplicative ? Color.white : Color.black;
            return BakeMatcap(poiyomiMaterial.MatcapTexture, color, background, completion);
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMatcapMask(Action<Texture2D> completion)
        {
            var matcapMask = (Texture2D)poiyomiMaterial.MatcapMask;
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(matcapMask);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;
            var (width, height) = TextureUtility.AspectFitReduction(matcapMask.width, matcapMask.height, maxTextureSize);

            var rt = RenderTexture.GetTemporary(matcapMask.width, matcapMask.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var swizzleMat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            swizzleMat.SetTexture("_Texture0", matcapMask);
            swizzleMat.SetFloat("_Texture0Input", poiyomiMaterial.MatcapMaskChannel);
            swizzleMat.SetFloat("_Texture0Output", 0); // R
            if (poiyomiMaterial.MatcapMaskInvert)
            {
                swizzleMat.SetFloat("_Texture0Scale", -1.0f);
                swizzleMat.SetFloat("_Texture0Offset", 1.0f);
            }

            Graphics.Blit(null, rt, swizzleMat);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(swizzleMat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMetallicMap(Action<Texture2D> completion)
        {
            var packed = (Texture2D)GetSpecularMetallicTexture();
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(packed);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;
            var (width, height) = TextureUtility.AspectFitReduction(packed.width, packed.height, maxTextureSize);

            var swizzleMat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            swizzleMat.SetTexture("_Texture0", packed);
            if (GetSpecularSource() == SpecularSource.Mochie)
            {
                poiyomiMaterial.SetUpMetallicMapSwizzle(swizzleMat);
            }
            else
            {
                // lilToon _MetallicGlossMap stores metallic in R.
                swizzleMat.SetFloat("_Texture0Input", 0);
                swizzleMat.SetFloat("_Texture0Output", 0); // R
            }

            var rt = RenderTexture.GetTemporary(packed.width, packed.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, swizzleMat);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(swizzleMat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GeneratePackedMask(TexturePack pack, Action<Texture2D> completion)
        {
            var swizzleMat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            int maxWidth = 0;
            int maxHeight = 0;

            foreach (var (mask, index) in pack.GetMasks().Select((mask, index) => (mask, index)))
            {
                switch (mask.MaskType)
                {
                    case MaskType.None:
                    case MaskType.DetailMask:
                        break;
                    case MaskType.OcculusionMap:
                        ((IOcclusionSource)poiyomiMaterial).GenerateOcclusionMap(true, Settings.maxTextureSize, (tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 1); // G
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                    case MaskType.MetallicMap:
                        GenerateMetallicMap((tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 0);
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                    case MaskType.MatcapMask:
                        GenerateMatcapMask((tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 0);
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                    case MaskType.GlossMap:
                        GenerateGlossMap((tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 3);
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                }
            }

            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(GetPackedMaskSourceTextures(pack));
            var sourceMaxSize = TextureUtility.NormalizeMaxTextureSize(platformOverride?.MaxTextureSize);
            var maskMaxSize = TextureUtility.NormalizeMaxTextureSize((int)Settings.maskMaxTextureSize);
            var mainMaxSize = TextureUtility.NormalizeMaxTextureSize((int)Settings.maxTextureSize);
            var settingsMaxSize = maskMaxSize ?? mainMaxSize;
            var maxTextureSize = TextureUtility.MinDefinedMaxTextureSize(sourceMaxSize, settingsMaxSize);

            var width = Math.Max(1, maxWidth);
            var height = Math.Max(1, maxHeight);
            if (maxTextureSize.HasValue)
            {
                width = Math.Min(width, maxTextureSize.Value);
                height = Math.Min(height, maxTextureSize.Value);
            }

            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, swizzleMat);
            return TextureUtility.RequestReadbackRenderTexture(rt, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(swizzleMat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateShadowRamp(Action<Texture2D> completion)
        {
            var shader = Shader.Find("Hidden/VRCQuestTools/Poiyomi/ShadowRamp");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader not found: Hidden/VRCQuestTools/Poiyomi/ShadowRamp");
            }

            var bakeMat = new Material(poiyomiMaterial.Material);
            bakeMat.parent = null;
            bakeMat.shader = shader;

            var width = 128;
            var height = 16;
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(null, rt, bakeMat);

            return TextureUtility.RequestReadbackRenderTexture(rt, true, false, (tex) =>
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(bakeMat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override CullMode GetCulling()
        {
            return poiyomiMaterial.CullMode;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetGlossMapST()
        {
            return GetSpecularGlossMapST();
        }

        /// <inheritdoc/>
        internal override float GetGlossStrength()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    // Takes "Invert Smoothness" into account; the inverted map is baked with the multiplier.
                    return ((IPhysicalSpecularSource)poiyomiMaterial).Smoothness;
                case SpecularSource.StylizedLilToon:
                    return GetLilToonStyleSpecular().GetGlossStrength();
                case SpecularSource.StylizedUnityChan:
                    // UnityChan toon specular has no PBR smoothness; approximate from highlight size
                    // (larger highlight ≈ rougher ≈ lower gloss).
                    return Mathf.Clamp01(1.0f - poiyomiMaterial.StylizedSpecularSize);
                default:
                    return 1.0f;
            }
        }

        /// <inheritdoc/>
        internal override Color GetMainColor()
        {
            // Called only without an albedo texture, so there is no matcap mask which limits the replacement.
            return Settings.useMatcap
                ? DarkenReplacedMainColor(poiyomiMaterial.Material.color)
                : poiyomiMaterial.Material.color;
        }

        /// <inheritdoc/>
        internal override ToonStandardMaterialWrapper.MatcapTypeMode GetMapcapType()
        {
            return poiyomiMaterial.IsMatcapMultiplicative
                ? ToonStandardMaterialWrapper.MatcapTypeMode.Multiplicative
                : ToonStandardMaterialWrapper.MatcapTypeMode.Additive;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetMatcapMaskST()
        {
            return (poiyomiMaterial.MatcapMaskTextureScale, poiyomiMaterial.MatcapMaskTextureOffset);
        }

        /// <inheritdoc/>
        internal override float GetMatcapMaskStrength()
        {
            return poiyomiMaterial.MatcapStrength;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetMetallicMapST()
        {
            return GetSpecularMetallicMapST();
        }

        /// <inheritdoc/>
        internal override float GetMetallicStrength()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    // Takes "Invert Metallic" and the reflection mask into account; the inverted map is baked with the multiplier.
                    return ((IPhysicalSpecularSource)poiyomiMaterial).MetallicLinear;
                case SpecularSource.StylizedLilToon:
                    // Poiyomi's lilToon-style reflection uses pow(_Metallic, 2.2), while Toon Standard uses _MetallicStrength linearly.
                    return Mathf.Pow(poiyomiMaterial.StylizedMetallic, 2.2f);
                default:
                    // UnityChan toon specular has no metallic.
                    return 0.0f;
            }
        }

        /// <inheritdoc/>
        internal override float GetMinBrightness()
        {
            // Poiyomi _LightingMinLightBrightness is Range(0,1), but ToonStandard _MinBrightness
            // is Range(0, 0.1). Clamp to ToonStandard's upper bound.
            return Mathf.Min(((IMinimumBrightnessSource)poiyomiMaterial).MinimumBrightness, 0.1f);
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetNormalMapST()
        {
            return (poiyomiMaterial.NormalMapTextureScale, poiyomiMaterial.NormalMapTextureOffset);
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetOcculusionMapST()
        {
            return (poiyomiMaterial.AOMapTextureScale, poiyomiMaterial.AOMapTextureOffset);
        }

        /// <inheritdoc/>
        internal override float GetReflectance()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.StylizedLilToon:
                    return GetLilToonStyleSpecular().GetReflectance();
                case SpecularSource.StylizedUnityChan:
                    return Mathf.Clamp01(poiyomiMaterial.StylizedSpecularStrength);
                default:
                    return 0.5f;
            }
        }

        /// <inheritdoc/>
        internal override float GetRimAlbedoTint()
        {
            // Style 2 (LilToon) has explicit albedo tint; other styles have none.
            return poiyomiMaterial.RimStyle == 2 ? poiyomiMaterial.RimMainStrength : 0.0f;
        }

        /// <inheritdoc/>
        internal override Color GetRimColor()
        {
            if (poiyomiMaterial.RimStyle == 2)
            {
                // Style 2 (LilToon) uses separate _RimColor property (HDR).
                return lilToonRimLight.Value.Color;
            }

            // Styles 0 and 1 share _RimLightColor.
            var color = Utils.ColorUtility.LinearToLdr(poiyomiMaterial.RimLightColor);
            color.a = 1.0f;
            return color;
        }

        /// <inheritdoc/>
        internal override bool GetRimEnvironmental()
        {
            switch (poiyomiMaterial.RimStyle)
            {
                case 1:
                    // UTS2 style: _Is_LightColor_RimLight controls scene light mixing.
                    return poiyomiMaterial.RimLightingEnvironmental > 0.5f;
                case 2:
                    // LilToon style: _RimEnableLighting controls scene light mixing (mirrors LilToon mapping).
                    return poiyomiMaterial.RimEnableLighting >= 0.5f;
                default:
                    // Poiyomi style 0: emission-based, not affected by scene lighting.
                    return false;
            }
        }

        /// <inheritdoc/>
        internal override float GetRimIntensity()
        {
            switch (poiyomiMaterial.RimStyle)
            {
                case 1:
                {
                    // UTS2 style: environmental rim with moderate intensity.
                    var intensity = GetRimEnvironmental() ? 0.5f * poiyomiMaterial.RimLightingEnvironmental : 0.5f;
                    return intensity;
                }

                case 2:
                    // LilToon style: mirrors LilToon mapping.
                    return lilToonRimLight.Value.Intensity;
                default:
                    // Poiyomi style 0: map 0-20 emission strength to 0-1.
                    return Mathf.Clamp01(poiyomiMaterial.RimStrength / 20.0f);
            }
        }

        /// <inheritdoc/>
        internal override float GetRimRange()
        {
            switch (poiyomiMaterial.RimStyle)
            {
                case 1:
                    // UTS2 style: _RimLight_Power controls rim width (0-1, smaller = narrower).
                    return poiyomiMaterial.RimLightPower;
                case 2:
                    // LilToon style: Fresnel-based range (mirrors LilToon mapping).
                    return GetLilToonRimShape(poiyomiMaterial.RimBorder, poiyomiMaterial.RimBlur, poiyomiMaterial.RimFresnelPower).Range;
                default:
                    // Poiyomi style 0: direct width mapping.
                    return poiyomiMaterial.RimWidth;
            }
        }

        /// <inheritdoc/>
        internal override float GetRimSoftness()
        {
            switch (poiyomiMaterial.RimStyle)
            {
                case 1:
                    // UTS2 style: feather off = hard edge (0), feather on = moderate soft (0.3).
                    return poiyomiMaterial.RimLightFeatherOff ? 0.0f : 0.3f;
                case 2:
                    // LilToon style: Fresnel-based softness (mirrors LilToon mapping).
                    return GetLilToonRimShape(poiyomiMaterial.RimBorder, poiyomiMaterial.RimBlur, poiyomiMaterial.RimFresnelPower).Softness;
                default:
                    // Poiyomi style 0: invert the lower edge of the rim → softness. Poiyomi 9 sets the lower edge with
                    // _RimSharpness. Poiyomi 10 replaced it with _RimBlur, which its shader subtracts from the rim width:
                    // saturate(lerp(-0.05, 1, _RimWidth) - _RimBlur).
                    var lowerEdge = poiyomiMaterial.HasRimSharpness
                        ? poiyomiMaterial.RimSharpness
                        : Mathf.Clamp01(Mathf.Lerp(-0.05f, 1.0f, poiyomiMaterial.RimWidth) - poiyomiMaterial.RimBlur);
                    return 1.0f - lowerEdge;
            }
        }

        /// <inheritdoc/>
        internal override float GetSharpness()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.StylizedLilToon:
                    return GetLilToonStyleSpecular().GetSharpness();
                case SpecularSource.StylizedUnityChan:
                    return Mathf.Clamp01(1.0f - poiyomiMaterial.StylizedSpecularFeather);
                default:
                    return 0.5f;
            }
        }

        /// <inheritdoc/>
        internal override bool GetUseGlossMap()
        {
            return GetUseSpecular() && GetSpecularGlossTexture() != null;
        }

        /// <inheritdoc/>
        internal override bool GetUseMatcap()
        {
            return poiyomiMaterial.UseMatcap;
        }

        /// <inheritdoc/>
        internal override bool GetUseMatcapMask()
        {
            return poiyomiMaterial.UseMatcap && poiyomiMaterial.MatcapMask != null;
        }

        /// <inheritdoc/>
        internal override bool GetUseMetallicMap()
        {
            return GetUseSpecular() && GetSpecularMetallicTexture() != null;
        }

        /// <inheritdoc/>
        internal override bool GetUseRimLighting()
        {
            return poiyomiMaterial.UseRimLighting;
        }

        /// <inheritdoc/>
        internal override bool GetUseShadowRamp()
        {
            return poiyomiMaterial.UseShadow;
        }

        /// <inheritdoc/>
        internal override bool GetUseSpecular()
        {
            return poiyomiMaterial.UseSpecular || poiyomiMaterial.UseStylizedReflections;
        }

        /// <summary>
        /// Darkens the main color where the matcap replaces it, because Toon Standard adds the matcap to it.
        /// </summary>
        /// <param name="mainColor">Main color in sRGB.</param>
        /// <returns>Main color in sRGB.</returns>
        private Color DarkenReplacedMainColor(Color mainColor)
        {
            var replacement = poiyomiMaterial.MatcapBaseColorReplacement;
            return replacement > 0.0f ? ScaleRGB(mainColor.linear, 1.0f - replacement).gamma : mainColor;
        }

        /// <summary>
        /// Gets the texture which holds the values of the mask.
        /// </summary>
        /// <param name="maskType">Mask type.</param>
        /// <returns>Mask texture, or null if none.</returns>
        private Texture GetMaskTexture(MaskType maskType)
        {
            switch (maskType)
            {
                case MaskType.MetallicMap:
                    return GetSpecularMetallicTexture();
                case MaskType.GlossMap:
                    return GetSpecularGlossTexture();
                case MaskType.MatcapMask:
                    return poiyomiMaterial.MatcapMask;
                case MaskType.OcculusionMap:
                    return poiyomiMaterial.AOMap;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Gets the specular of Stylized Reflections in lilToon mode.
        /// </summary>
        /// <returns>Specular.</returns>
        private LilToonStyleSpecular GetLilToonStyleSpecular()
        {
            var color = poiyomiMaterial.StylizedReflectionColor;
            return new LilToonStyleSpecular
            {
                Smoothness = poiyomiMaterial.StylizedSmoothness,

                // Poiyomi uses pow(_Reflectance, 2.2).
                LinearReflectance = Mathf.Pow(poiyomiMaterial.StylizedReflectance, 2.2f),
                ColorWeight = Utils.ColorUtility.GetRec709Grayscale(color.linear) * color.a,
                ApplySpecular = poiyomiMaterial.StylizedApplySpecular,
                ApplyReflection = poiyomiMaterial.StylizedApplyReflection,
                SpecularToon = poiyomiMaterial.StylizedSpecularToon,
                SpecularBorder = poiyomiMaterial.StylizedSpecularBorder,
                SpecularBlur = poiyomiMaterial.StylizedSpecularBlur,
            };
        }

        /// <summary>
        /// Resolves which Poiyomi feature provides the specular/reflection inputs.
        /// Stylized Reflections (_StylizedSpecular) take priority over the Mochie BRDF (_MochieBRDF).
        /// </summary>
        /// <returns>The active specular source.</returns>
        private SpecularSource GetSpecularSource()
        {
            if (poiyomiMaterial.UseStylizedReflections)
            {
                return poiyomiMaterial.StylizedReflectionMode == 1
                    ? SpecularSource.StylizedLilToon
                    : SpecularSource.StylizedUnityChan;
            }

            if (poiyomiMaterial.UseSpecular)
            {
                return SpecularSource.Mochie;
            }

            return SpecularSource.None;
        }

        private Texture GetSpecularMetallicTexture()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    return ((IPhysicalSpecularSource)poiyomiMaterial).UsePhysicalMetallicMap ? poiyomiMaterial.MetallicMaps : null;
                case SpecularSource.StylizedLilToon:
                    return poiyomiMaterial.StylizedMetallicMap;
                default:
                    // UnityChan toon specular has no metallic map.
                    return null;
            }
        }

        /// <summary>
        /// Sets the metallic of the Mochie BRDF without texture generation.
        /// </summary>
        /// <param name="newMaterial">Material to set metallic.</param>
        private void SetMochieMetallicWithoutBake(ToonStandardMaterialWrapper newMaterial)
        {
            var strength = poiyomiMaterial.MetallicMultiplier;
            var useMetallicMap = poiyomiMaterial.UseMetallicChannel;
            if (poiyomiMaterial.MetallicMapInvert)
            {
                // An inverted map (1 - multiplier * map) cannot be expressed without texture generation,
                // so the map is dropped and treated as white.
                strength = 1.0f - strength;
                useMetallicMap = false;
            }

            var useMaskMap = false;
            if (!poiyomiMaterial.UseReflectionMaskChannel)
            {
                strength *= poiyomiMaterial.ReflectionMaskFactor;
            }
            else if (strength > 0.0f)
            {
                // Only one of the metallic map and the mask can be used as the metallic map, so the closer one to their product is used.
                float factor;
                (useMaskMap, factor) = FitMaskedMetallic(useMetallicMap);
                strength *= factor;
            }

            var useMap = useMetallicMap || useMaskMap;
            var channel = useMaskMap ? poiyomiMaterial.MetallicMapsReflectionMaskChannel : poiyomiMaterial.MetallicMapsMetallicChannel;
            newMaterial.MetallicMap = useMap ? poiyomiMaterial.MetallicMaps : null;
            newMaterial.MetallicMapChannel = useMap ? ChannelIndexToMaskChannel(channel) : ToonStandardMaterialWrapper.MaskChannel.R;
            newMaterial.MetallicStrength = strength;
        }

        /// <summary>
        /// Approximates the metallic map multiplied by the reflection mask of the Mochie BRDF with only one of them (least squares).
        /// </summary>
        /// <param name="useMetallicMap">Whether metallic has a map. Otherwise metallic is treated as 1.</param>
        /// <returns>Whether to use the mask instead of the metallic map, and the factor to multiply to the used one.</returns>
        private (bool UseMaskMap, float Factor) FitMaskedMetallic(bool useMetallicMap)
        {
            var metallicChannel = (int)poiyomiMaterial.MetallicMapsMetallicChannel;
            var maskChannel = (int)poiyomiMaterial.MetallicMapsReflectionMaskChannel;
            var maskStrength = poiyomiMaterial.MochieReflectionStrength;
            var invertMask = poiyomiMaterial.ReflectionMaskInvert;

            // RG is for the metallic map and BA is for the mask: the product multiplied by the map, and the square of the map.
            var average = TextureUtility.GetAverageColor(poiyomiMaterial.MetallicMaps, pixel =>
            {
                var metallic = useMetallicMap ? pixel[metallicChannel] : 1.0f;
                var maskMap = pixel[maskChannel];
                var mask = invertMask ? 1.0f - (maskMap * maskStrength) : maskMap * maskStrength;
                var product = metallic * mask;
                return new Color(product * metallic, metallic * metallic, product * maskMap, maskMap * maskMap);
            });

            var metallicFactor = average.g > 0.0f ? average.r / average.g : 0.0f;
            var maskFactor = average.a > 0.0f ? average.b / average.a : 0.0f;

            // The larger it is, the smaller the squared error is. An inverted mask cannot be expressed by the map.
            var useMaskMap = !invertMask && maskFactor * average.b > (metallicFactor * average.r) + 1e-4f;
            return (useMaskMap, Mathf.Clamp01(useMaskMap ? maskFactor : metallicFactor));
        }

        private (Vector2 Scale, Vector2 Offset) GetSpecularMetallicMapST()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    return (poiyomiMaterial.MetallicMapsTextureScale, poiyomiMaterial.MetallicMapsTextureOffset);
                case SpecularSource.StylizedLilToon:
                    return (poiyomiMaterial.StylizedMetallicMapTextureScale, poiyomiMaterial.StylizedMetallicMapTextureOffset);
                default:
                    return (Vector2.one, Vector2.zero);
            }
        }

        private Texture GetSpecularGlossTexture()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    // Channel 4 means "White", which does not read the map.
                    return poiyomiMaterial.MetallicMapsRoughnessChannel < 4 ? poiyomiMaterial.MetallicMaps : null;
                case SpecularSource.StylizedLilToon:
                    return poiyomiMaterial.StylizedSmoothnessTex;
                case SpecularSource.StylizedUnityChan:
                    // UnityChan toon specular has no PBR gloss map; approximate using the specular mask.
                    return poiyomiMaterial.StylizedHighColorMask;
                default:
                    return null;
            }
        }

        private float GetSpecularGlossChannel()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    return poiyomiMaterial.MetallicMapsRoughnessChannel;
                case SpecularSource.StylizedUnityChan:
                    return poiyomiMaterial.StylizedHighColorMaskChannel;
                default:
                    // lilToon _SmoothnessTex stores smoothness in R.
                    return 0;
            }
        }

        private (Vector2 Scale, Vector2 Offset) GetSpecularGlossMapST()
        {
            switch (GetSpecularSource())
            {
                case SpecularSource.Mochie:
                    return (poiyomiMaterial.MetallicMapsTextureScale, poiyomiMaterial.MetallicMapsTextureOffset);
                case SpecularSource.StylizedLilToon:
                    return (poiyomiMaterial.StylizedSmoothnessTexTextureScale, poiyomiMaterial.StylizedSmoothnessTexTextureOffset);
                case SpecularSource.StylizedUnityChan:
                    return (poiyomiMaterial.StylizedHighColorMaskTextureScale, poiyomiMaterial.StylizedHighColorMaskTextureOffset);
                default:
                    return (Vector2.one, Vector2.zero);
            }
        }

        private static ToonStandardMaterialWrapper.MaskChannel ChannelIndexToMaskChannel(float channelIndex)
        {
            switch ((int)channelIndex)
            {
                case 1: return ToonStandardMaterialWrapper.MaskChannel.G;
                case 2: return ToonStandardMaterialWrapper.MaskChannel.B;
                case 3: return ToonStandardMaterialWrapper.MaskChannel.A;
                default: return ToonStandardMaterialWrapper.MaskChannel.R;
            }
        }

        /// <summary>
        /// Converts the enabled emission channels to the emission map and the color of Toon Standard, which has only one emission
        /// map. Multiple channels are merged when one of their textures, or a color only, represents them almost exactly.
        /// Otherwise, only one channel is converted so that its pattern is kept: the first one which has an emission map or a
        /// mask if any. An emission which cannot be represented without glowing at wrong places is not converted.
        /// </summary>
        private void SetEmissionWithoutTextureGeneration(ToonStandardMaterialWrapper newMaterial)
        {
            var approximation = new EmissionMapApproximation();
            var channels = GetGlowingEmissionChannels(approximation);
            if (channels.Count > 1 && TryFitEmission(newMaterial, approximation, channels, true))
            {
                return;
            }

            // The sort is stable, so the former channel takes priority.
            foreach (var channel in channels.OrderByDescending(HasPattern))
            {
                if (TrySetSingleEmission(newMaterial, approximation, channel) || TryFitEmission(newMaterial, approximation, new List<int> { channel }, false))
                {
                    return;
                }
            }

            newMaterial.EmissionMap = SharedBlackTexture;
            newMaterial.EmissionColor = Color.black;

            bool HasPattern(int channel)
            {
                return poiyomiMaterial.GetEmissionMapByIndex(channel) != null || poiyomiMaterial.GetEmissionMaskByIndex(channel) != null;
            }
        }

        /// <summary>
        /// Gets the enabled emission channels except for ones which hardly glow compared to the others.
        /// </summary>
        /// <returns>Emission channels. At least one channel is returned.</returns>
        private List<int> GetGlowingEmissionChannels(EmissionMapApproximation approximation)
        {
            var channels = poiyomiMaterial.GetEnabledEmissionChannels().ToList();
            if (channels.Count == 1)
            {
                return channels;
            }

            var peaks = channels.Select(channel =>
            {
                var emission = new Color[EmissionMapApproximation.PixelCount];
                AddEmission(approximation, emission, channel, poiyomiMaterial.GetEmissionStrengthByIndex(channel));
                return emission.Max(color => color.maxColorComponent);
            }).ToList();
            return channels.Where((_, i) => peaks[i] > peaks.Max() * EmissionMapApproximation.GlowThreshold).DefaultIfEmpty(channels[0]).ToList();
        }

        /// <summary>
        /// Converts the sum of emission channels by using one of their textures, or a color only.
        /// </summary>
        /// <param name="newMaterial">Material to set the emission.</param>
        /// <param name="approximation">Approximation to sample textures.</param>
        /// <param name="channels">Emission channels.</param>
        /// <param name="exact">Whether to accept only a result which is almost the same as the source.</param>
        /// <returns>False when the emission cannot be represented.</returns>
        private bool TryFitEmission(ToonStandardMaterialWrapper newMaterial, EmissionMapApproximation approximation, IReadOnlyList<int> channels, bool exact)
        {
            // The strength of one channel is kept as it is because it may be animated. Multiple channels have their own.
            var strength = channels.Count == 1 ? poiyomiMaterial.GetEmissionStrengthByIndex(channels[0]) : 1.0f;

            // Collect textures which may represent the emission. The color only comes last.
            var candidates = new List<(Texture Texture, Vector2 Scale, Vector2 Offset, Color[] Pixels)>();
            var emission = new Color[EmissionMapApproximation.PixelCount];
            foreach (var i in channels)
            {
                AddCandidate(poiyomiMaterial.GetEmissionMapByIndex(i), GetEmissionMapTextureScaleByIndex(i), GetEmissionMapTextureOffsetByIndex(i), false);

                // Poiyomi masks by one component of the mask, while Toon Standard multiplies the whole RGB of the emission map.
                // A mask which has other data in the other components would change the hue.
                if (!poiyomiMaterial.GetEmissionMaskInvertByIndex(i))
                {
                    var (maskScale, maskOffset) = poiyomiMaterial.GetEmissionMaskTextureSTByIndex(i);
                    AddCandidate(poiyomiMaterial.GetEmissionMaskByIndex(i), maskScale, maskOffset, true);
                }

                if (poiyomiMaterial.GetEmissionBaseColorAsMapByIndex(i))
                {
                    AddCandidate(poiyomiMaterial.Material.mainTexture, poiyomiMaterial.MainTextureScale, poiyomiMaterial.MainTextureOffset, false);
                }
                AddEmission(approximation, emission, i, strength > 0.0f ? poiyomiMaterial.GetEmissionStrengthByIndex(i) : 1.0f);
            }
            candidates.Add((null, Vector2.one, Vector2.zero, approximation.Sample(null, Vector2.one, Vector2.zero)));

            var pixelsOfCandidates = candidates.Select(c => c.Pixels).ToList();
            var fit = exact ? EmissionMapApproximation.FitExactly(emission, pixelsOfCandidates) : EmissionMapApproximation.Fit(emission, pixelsOfCandidates);
            if (!fit.HasValue)
            {
                return false;
            }

            var (index, fitColor) = fit.Value;
            if (candidates[index].Texture != null)
            {
                newMaterial.EmissionMap = candidates[index].Texture;
                newMaterial.EmissionMapTextureScale = candidates[index].Scale;
                newMaterial.EmissionMapTextureOffset = candidates[index].Offset;
            }
            if (strength > 0.0f)
            {
                fitColor = ScaleRGB(fitColor, 1.0f / strength);
            }
            newMaterial.SetEmission(fitColor, strength);
            return true;

            void AddCandidate(Texture texture, Vector2 scale, Vector2 offset, bool grayscaleOnly)
            {
                if (texture == null || candidates.Any(c => c.Texture == texture && c.Scale == scale && c.Offset == offset))
                {
                    return;
                }

                var pixels = approximation.Sample(texture, scale, offset);
                if (!grayscaleOnly || EmissionMapApproximation.IsGrayscale(pixels))
                {
                    candidates.Add((texture, scale, offset, pixels));
                }
            }
        }

        /// <summary>
        /// Converts one emission channel by using one of its textures. A mask cannot be multiplied to the emission map, so the
        /// area of the mask takes priority over the pattern of the emission map when the channel has both of them.
        /// </summary>
        /// <returns>False when the channel has to be compared with other textures, because it has only a mask, or because the
        /// mask which should be used cannot be an emission map.</returns>
        private bool TrySetSingleEmission(ToonStandardMaterialWrapper newMaterial, EmissionMapApproximation approximation, int channel)
        {
            var map = poiyomiMaterial.GetEmissionMapByIndex(channel);
            var mapST = (Scale: GetEmissionMapTextureScaleByIndex(channel), Offset: GetEmissionMapTextureOffsetByIndex(channel));
            var mask = poiyomiMaterial.GetEmissionMaskByIndex(channel);
            if (map == null && mask != null)
            {
                return false;
            }

            var color = poiyomiMaterial.GetEmissionColorByIndex(channel);
            if (poiyomiMaterial.GetEmissionBaseColorAsMapByIndex(channel))
            {
                color *= GetMainColorTint(poiyomiMaterial.Material, 1.0f);
            }

            var texture = map;
            var textureST = mapST;
            if (map != null && mask != null)
            {
                var maskST = poiyomiMaterial.GetEmissionMaskTextureSTByIndex(channel);
                var (useMask, tint) = ApproximateMaskedEmissionMap(map, mapST, mask, maskST, channel);
                if (useMask)
                {
                    if (!CanUseMaskAsEmissionMap(approximation, mask, maskST, channel))
                    {
                        // Losing the whole emission is worse than a slight leak, so the caller accepts the map with a little
                        // more leak than the above approximation does.
                        return false;
                    }
                    texture = mask;
                    textureST = maskST;
                }
                color *= tint;
            }

            newMaterial.EmissionMap = texture;
            newMaterial.EmissionMapTextureScale = textureST.Scale;
            newMaterial.EmissionMapTextureOffset = textureST.Offset;
            if (texture == null && poiyomiMaterial.GetEmissionBaseColorAsMapByIndex(channel))
            {
                UseMainTextureAsEmissionMap(newMaterial, poiyomiMaterial.Material.mainTexture, poiyomiMaterial.MainTextureScale, poiyomiMaterial.MainTextureOffset);
            }
            newMaterial.SetEmission(color, poiyomiMaterial.GetEmissionStrengthByIndex(channel));
            return true;
        }

        /// <summary>
        /// Gets whether the mask limits the emission as it is when it is used as an emission map. Poiyomi masks by one component
        /// of the mask, while Toon Standard multiplies the whole RGB of the emission map.
        /// </summary>
        private bool CanUseMaskAsEmissionMap(EmissionMapApproximation approximation, Texture mask, (Vector2 Scale, Vector2 Offset) maskST, int channel)
        {
            return !poiyomiMaterial.GetEmissionMaskInvertByIndex(channel)
                && poiyomiMaterial.GetEmissionMaskChannelByIndex(channel) < 3
                && EmissionMapApproximation.IsGrayscale(approximation.Sample(mask, maskST.Scale, maskST.Offset));
        }

        /// <summary>
        /// Chooses the emission map or the mask, by using the mask values which Poiyomi applies to the channel.
        /// </summary>
        private (bool UseMask, Color Color) ApproximateMaskedEmissionMap(Texture map, (Vector2 Scale, Vector2 Offset) mapST, Texture mask, (Vector2 Scale, Vector2 Offset) maskST, int channel)
        {
            var (width, height) = TextureUtility.AspectFitReduction(mask.width, mask.height, 2048);
            var selected = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var grayscale = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var activeRT = RenderTexture.active;
            try
            {
                using (var swizzle = DisposableObject.New(new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"))))
                {
                    swizzle.Object.SetTexture("_Texture0", mask);
                    swizzle.Object.SetFloat("_Texture0Input", Mathf.Clamp(poiyomiMaterial.GetEmissionMaskChannelByIndex(channel), 0, 3));
                    swizzle.Object.SetFloat("_Texture0Output", 0); // R
                    if (poiyomiMaterial.GetEmissionMaskInvertByIndex(channel))
                    {
                        swizzle.Object.SetFloat("_Texture0Scale", -1.0f);
                        swizzle.Object.SetFloat("_Texture0Offset", 1.0f);
                    }
                    Graphics.Blit(null, selected, swizzle.Object);
                }

                using (var swizzle = DisposableObject.New(new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"))))
                {
                    for (var i = 0; i < 3; i++)
                    {
                        swizzle.Object.SetTexture($"_Texture{i}", selected);
                        swizzle.Object.SetFloat($"_Texture{i}Input", 0);
                        swizzle.Object.SetFloat($"_Texture{i}Output", i);
                    }
                    Graphics.Blit(null, grayscale, swizzle.Object);
                }
                grayscale.wrapModeU = mask.wrapModeU;
                grayscale.wrapModeV = mask.wrapModeV;

                // Like the other conversions of Poiyomi, the alpha of the emission map is not used.
                return MaskedEmissionApproximation.Approximate(map, mapST, grayscale, maskST, false);
            }
            finally
            {
                RenderTexture.active = activeRT;
                grayscale.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.ReleaseTemporary(selected);
                RenderTexture.ReleaseTemporary(grayscale);
            }
        }

        /// <summary>
        /// Adds the emission of a channel to the sampled pixels in the same way as the emission map bake.
        /// </summary>
        private void AddEmission(EmissionMapApproximation approximation, Color[] pixels, int channel, float strength)
        {
            var map = approximation.Sample(poiyomiMaterial.GetEmissionMapByIndex(channel), GetEmissionMapTextureScaleByIndex(channel), GetEmissionMapTextureOffsetByIndex(channel));
            var (maskScale, maskOffset) = poiyomiMaterial.GetEmissionMaskTextureSTByIndex(channel);
            var mask = approximation.Sample(poiyomiMaterial.GetEmissionMaskByIndex(channel), maskScale, maskOffset);
            var maskComponent = Mathf.Clamp(poiyomiMaterial.GetEmissionMaskChannelByIndex(channel), 0, 3);
            var maskInvert = poiyomiMaterial.GetEmissionMaskInvertByIndex(channel);

            var color = poiyomiMaterial.GetEmissionColorByIndex(channel) * strength;
            Color[] baseColor = null;
            if (poiyomiMaterial.GetEmissionBaseColorAsMapByIndex(channel))
            {
                baseColor = approximation.Sample(poiyomiMaterial.Material.mainTexture, poiyomiMaterial.MainTextureScale, poiyomiMaterial.MainTextureOffset);
                color *= GetMainColorTint(poiyomiMaterial.Material, 1.0f);
            }

            for (var i = 0; i < pixels.Length; i++)
            {
                var maskValue = maskInvert ? 1.0f - mask[i][maskComponent] : mask[i][maskComponent];
                var value = map[i] * color * maskValue;
                pixels[i] += baseColor != null ? value * baseColor[i] : value;
            }
        }

        private Vector2 GetEmissionMapTextureScaleByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return poiyomiMaterial.EmissionMapTextureScale0;
                case 1:
                    return poiyomiMaterial.EmissionMapTextureScale1;
                case 2:
                    return poiyomiMaterial.EmissionMapTextureScale2;
                case 3:
                    return poiyomiMaterial.EmissionMapTextureScale3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        private Vector2 GetEmissionMapTextureOffsetByIndex(int index)
        {
            switch (index)
            {
                case 0:
                    return poiyomiMaterial.EmissionMapTextureOffset0;
                case 1:
                    return poiyomiMaterial.EmissionMapTextureOffset1;
                case 2:
                    return poiyomiMaterial.EmissionMapTextureOffset2;
                case 3:
                    return poiyomiMaterial.EmissionMapTextureOffset3;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }
    }
}
