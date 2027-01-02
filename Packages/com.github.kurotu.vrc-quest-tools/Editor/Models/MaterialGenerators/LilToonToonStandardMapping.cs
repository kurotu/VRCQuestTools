// <copyright file="LilToonToonStandardMapping.cs" company="kurotu">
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
    /// Toon Standard mapping for LilToon materials.
    /// </summary>
    internal class LilToonToonStandardMapping : ToonStandardSourceMapping
    {
        private readonly LilToonMaterial lilMaterial;
        private readonly Lazy<(Color Color, float Intensity)> rimLight;

        /// <summary>
        /// Initializes a new instance of the <see cref="LilToonToonStandardMapping"/> class.
        /// </summary>
        /// <param name="material">LilToon material.</param>
        /// <param name="settings">Convert settings.</param>
        /// <param name="sharedBlackTexture">Shared black texture to disable emission.</param>
        internal LilToonToonStandardMapping(LilToonMaterial material, ToonStandardConvertSettings settings, Texture2D sharedBlackTexture)
            : base(settings, sharedBlackTexture)
        {
            this.lilMaterial = material;
            rimLight = new Lazy<(Color Color, float Intensity)>(() =>
            {
                var texture = lilMaterial.RimColorTex;
                var averageTexture = texture != null ? TextureUtility.GetAverageColor(texture, pixel => ScaleRGB(pixel, pixel.a)) : Color.white;
                return GetLilToonRimLight(lilMaterial.RimLightColor, averageTexture);
            });
        }

        /// <summary>
        /// Gets the main texture's tiling and offset. lilToon samples most secondary textures on the main texture UV,
        /// while Toon Standard samples every texture on mesh UV0, so their tiling is composed with this.
        /// </summary>
        private (Vector2 Scale, Vector2 Offset) MainTextureST => ((IAlbedoSource)lilMaterial).MainTextureST;

        private bool IsToonHighlight => lilMaterial.ApplySpecular && lilMaterial.SpecularToon;

        /// <summary>
        /// Gets the brightness of the reflection color. ReflectionColor is authored in sRGB (gamma) space in the Inspector;
        /// linearize before computing luminance so it matches how lilToon composes it in the shader.
        /// </summary>
        private float ReflectionColorWeight => Utils.ColorUtility.GetRec709Grayscale(lilMaterial.ReflectionColor.linear) * lilMaterial.ReflectionColor.a;

        /// <inheritdoc/>
        internal override Material ConvertToToonStandard()
        {
            var newMaterial = new ToonStandardMaterialWrapper();

            newMaterial.Name = lilMaterial.Material.name;

            newMaterial.MainTexture = lilMaterial.Material.mainTexture;
            newMaterial.MainTextureScale = lilMaterial.MainTextureScale;
            newMaterial.MainTextureOffset = lilMaterial.MainTextureOffset;
            newMaterial.MainColor = Utils.ColorUtility.LinearToLdr(Utils.ColorUtility.GetLinearColor(lilMaterial.Material, "_Color"));

            if (((INormalMapSource)lilMaterial).UseNormalMap && Settings.useNormalMap)
            {
                newMaterial.UseNormalMap = true;
                newMaterial.NormalMap = lilMaterial.NormalMap;
                (newMaterial.NormalMapTextureScale, newMaterial.NormalMapTextureOffset) = GetNormalMapST();
                newMaterial.NormalMapScale = lilMaterial.NormalMapScale;
            }

            newMaterial.Culling = lilMaterial.CullMode;

            if (lilMaterial.UseShadow)
            {
                newMaterial.ShadowRamp = Settings.fallbackShadowRamp;
            }
            else
            {
                newMaterial.ShadowRamp = ToonStandardMaterialWrapper.RampTexture.Flat;
            }

            newMaterial.MinBrightness = lilMaterial.LightMinLimit;

            if (((IEmissionSource)lilMaterial).UseEmission && Settings.useEmission)
            {
                // Toon Standard has one emission slot without texture generation; the 1st emission takes priority unless
                // it only darkens the main color.
                var use1st = lilMaterial.EmitsLight1st;
                if (use1st)
                {
                    newMaterial.EmissionMap = lilMaterial.EmissionMap;
                    newMaterial.EmissionMapTextureScale = lilMaterial.EmissionMapTextureScale;
                    newMaterial.EmissionMapTextureOffset = lilMaterial.EmissionMapTextureOffset;
                }
                else
                {
                    newMaterial.EmissionMap = lilMaterial.Emission2ndMap;
                    newMaterial.EmissionMapTextureScale = lilMaterial.Emission2ndMapTextureScale;
                    newMaterial.EmissionMapTextureOffset = lilMaterial.Emission2ndMapTextureOffset;
                }

                // Toon Standard multiplies only one emission map, so a layer without an emission map takes the texture which
                // shapes its emission: the blend mask, which limits where the layer glows, or else the main texture when the
                // layer mostly multiplies the main color. A partial main color strength is approximated by whichever of the
                // main color and the plain emission color is closer. When the main texture is not the emission map, the
                // main color still tints the emission by the main color strength. When the layer has both an emission map and a
                // blend mask, one of them is used so that the emission does not glow outside of the mask.
                var layerMap = use1st ? lilMaterial.EmissionMap : lilMaterial.Emission2ndMap;
                var blendMask = use1st ? lilMaterial.EmissionBlendMask : lilMaterial.Emission2ndBlendMask;
                var mainStrength = use1st ? lilMaterial.EmissionMainStrength : lilMaterial.Emission2ndMainStrength;
                var layerUVMode = use1st ? lilMaterial.EmissionMapUVMode : lilMaterial.Emission2ndMapUVMode;

                // The mask does not follow the main texture tiling, like lilToon in the Editor.
                var maskST = use1st
                    ? (Scale: lilMaterial.EmissionBlendMaskTextureScale, Offset: lilMaterial.EmissionBlendMaskTextureOffset)
                    : (Scale: lilMaterial.Emission2ndBlendMaskTextureScale, Offset: lilMaterial.Emission2ndBlendMaskTextureOffset);
                var useBlendMask = layerMap == null && blendMask != null;
                var textureTint = Color.white;
                if (layerMap != null && blendMask != null)
                {
                    // Scrolling and rotating textures are compared at the first frame, like the texture generation. Toon Standard
                    // cannot rotate textures, so the position of a texture which has an angle from the start is unknown.
                    var suffix = use1st ? string.Empty : "2nd";
                    var isMapRotated = Mathf.Abs(lilMaterial.Material.GetVector($"_Emission{suffix}Map_ScrollRotate").z) > 0.001f;
                    var isMaskRotated = Mathf.Abs(lilMaterial.Material.GetVector($"_Emission{suffix}BlendMask_ScrollRotate").z) > 0.001f;
                    (Vector2, Vector2)? mapST = null;
                    if (layerUVMode == 0 && !isMapRotated)
                    {
                        mapST = (newMaterial.EmissionMapTextureScale, newMaterial.EmissionMapTextureOffset);
                    }
                    (Vector2, Vector2)? comparedMaskST = null;
                    if (!isMaskRotated)
                    {
                        comparedMaskST = maskST;
                    }
                    (useBlendMask, textureTint) = MaskedEmissionApproximation.Approximate(layerMap, mapST, blendMask, comparedMaskST);
                }

                Color mainTint;
                if (layerMap == null && blendMask == null && mainStrength >= 0.5f)
                {
                    UseMainTextureAsEmissionMap(newMaterial, lilMaterial.Material.mainTexture, lilMaterial.MainTextureScale, lilMaterial.MainTextureOffset);
                    mainTint = GetMainColorTint(lilMaterial.Material, 1.0f);
                }
                else
                {
                    if (useBlendMask)
                    {
                        newMaterial.EmissionMap = blendMask;
                        newMaterial.EmissionMapTextureScale = maskST.Scale;
                        newMaterial.EmissionMapTextureOffset = maskST.Offset;
                    }
                    mainTint = GetMainColorTint(lilMaterial.Material, mainStrength);
                }

                // lilToon applies the layer by its blend times the alpha of its color.
                var layerColor = use1st ? lilMaterial.EmissionColor : lilMaterial.Emission2ndColor;
                var layerBlend = use1st ? lilMaterial.EmissionBlend : lilMaterial.Emission2ndBlend;
                newMaterial.SetEmission(layerColor * mainTint * textureTint, layerBlend * layerColor.a);

                // The emission map keeps its own UV set, while the blend mask and the main texture use UV0 like the main
                // texture. Toon Standard has UV0 and UV1 only, so UV2, UV3 and rim UV stay at UV0.
                newMaterial.EmissionUVMap = layerMap != null && !useBlendMask && layerUVMode == 1 ? ToonStandardMaterialWrapper.UVMapMode.UV1 : ToonStandardMaterialWrapper.UVMapMode.UV0;
            }
            else
            {
                newMaterial.EmissionMap = SharedBlackTexture;
                newMaterial.EmissionColor = Color.black;
            }

            if (lilMaterial.UseShadow && lilMaterial.AOMap != null && Settings.useOcclusion)
            {
                newMaterial.UseOcclusion = true;

                // The original texture is assigned directly, so only the strength is adjusted to the shadow.
                newMaterial.OcclusionMap = lilMaterial.AOMap;
                (newMaterial.OcclusionMapTextureScale, newMaterial.OcclusionMapTextureOffset) = GetOcculusionMapST();
                newMaterial.OcclusionStrength = lilMaterial.GetOriginalOcclusionMapStrength();
            }

            if (lilMaterial.UseReflection && Settings.useSpecular)
            {
                newMaterial.UseSpecular = true;
                newMaterial.MetallicMap = lilMaterial.MetallicMap;
                (newMaterial.MetallicMapTextureScale, newMaterial.MetallicMapTextureOffset) = GetMetallicMapST();
                newMaterial.MetallicStrength = GetMetallicStrength();

                newMaterial.GlossMap = lilMaterial.SmoothnessTex;
                (newMaterial.GlossMapTextureScale, newMaterial.GlossMapTextureOffset) = GetGlossMapST();
                newMaterial.GlossStrength = GetGlossStrength();
                newMaterial.Sharpness = GetSharpness();
                newMaterial.Reflectance = GetReflectance();
            }

            if (lilMaterial.UseMatCap && Settings.useMatcap)
            {
                newMaterial.UseMatcap = true;
                newMaterial.Matcap = lilMaterial.MatCapTex;
                newMaterial.MatcapMask = lilMaterial.MatCapMask;
                (newMaterial.MatcapMaskTextureScale, newMaterial.MatcapMaskTextureOffset) = GetMatcapMaskST();

                // Toon Standard ignores the alpha of the matcap. The original texture is assigned directly, so the whole
                // matcap is weakened by the average alpha to keep colors hidden in the transparent part from standing out.
                newMaterial.MatcapStrength = GetMatcapMaskStrength() * TextureUtility.GetMatcapAverageColor(lilMaterial.MatCapTex).a;
                newMaterial.MatcapType = GetMapcapType();

                // The main color cannot follow the mask, so the replacement is reproduced only without the mask.
                if (!GetUseMatcapMask())
                {
                    newMaterial.MainColor = ScaleReplacedMainColor(newMaterial.MainColor);
                }
            }

            if (GetUseRimLighting() && Settings.useRimLighting)
            {
                newMaterial.UseRimLighting = true;
                newMaterial.RimColor = GetRimColor();
                newMaterial.RimAlbedoTint = GetRimAlbedoTint();
                newMaterial.RimRange = GetRimRange();
                newMaterial.RimSoftness = GetRimSoftness();
                newMaterial.RimEnvironmental = GetRimEnvironmental();
                newMaterial.RimIntensity = GetRimIntensity();
            }

            newMaterial.MainColor = CompensateMinBrightness(newMaterial.MainColor);

            return newMaterial;
        }

        /// <inheritdoc/>
        internal override Texture[] GetMatcapSourceTextures()
        {
            return lilMaterial.MatCapTex != null ? new[] { lilMaterial.MatCapTex } : new Texture[0];
        }

        /// <inheritdoc/>
        internal override Texture[] GetPackedMaskSourceTextures(TexturePack pack)
        {
            var textures = new List<Texture>();
            foreach (var mask in pack.GetMasks())
            {
                var texture = GetMaskTexture(mask.MaskType);
                if (texture != null)
                {
                    textures.Add(texture);
                }

                // The reflection color is multiplied to metallic and gloss.
                if ((mask.MaskType == MaskType.MetallicMap || mask.MaskType == MaskType.GlossMap) && lilMaterial.ReflectionColorTex != null)
                {
                    textures.Add(lilMaterial.ReflectionColorTex);
                }
            }
            return textures.ToArray();
        }

        /// <summary>
        /// Gets the platform override settings for matcap textures.
        /// </summary>
        /// <returns>Platform override settings, or null if none.</returns>
        internal override (int MaxTextureSize, TextureFormat Format)? GetMatcapPlatformOverride()
        {
            return TextureUtility.GetBestPlatformOverrideSettings(GetMatcapSourceTextures());
        }

        /// <summary>
        /// Gets the platform override settings for packed mask textures.
        /// </summary>
        /// <param name="pack">The texture pack for which to get overrides.</param>
        /// <returns>Platform override settings, or null if none.</returns>
        internal override (int MaxTextureSize, TextureFormat Format)? GetPackedMaskPlatformOverride(TexturePack pack)
        {
            // Only use the mask textures. The reflection color texture is a color texture.
            return TextureUtility.GetBestPlatformOverrideSettings(pack.GetMasks().Select(mask => GetMaskTexture(mask.MaskType)).ToArray());
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateGlossMap(Action<Texture2D> completion)
        {
            var gloss = (Texture2D)lilMaterial.SmoothnessTex;
            var reflectionColorTex = (Texture2D)lilMaterial.ReflectionColorTex;
            var reflectionColorTexWidth = reflectionColorTex ? reflectionColorTex.width : 4;
            var reflectionColorTexHeight = reflectionColorTex ? reflectionColorTex.height : 4;
            var sourceWidth = Math.Max(gloss ? gloss.width : 4, reflectionColorTexWidth);
            var sourceHeight = Math.Max(gloss ? gloss.height : 4, reflectionColorTexHeight);

            // Check platform override settings from source textures
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(gloss, reflectionColorTex);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;

            var (targetWidth, targetHeight) = TextureUtility.AspectFitReduction(sourceWidth, sourceHeight, maxTextureSize);

            var alphaGlossMap = RenderTexture.GetTemporary(sourceWidth, sourceHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            mat.SetTexture("_Texture0", gloss);
            mat.SetFloat("_Texture0Input", 0); // R
            mat.SetFloat("_Texture0Output", 3); // A
            Graphics.Blit(null, alphaGlossMap, mat);

            // ReflectionColor is authored in sRGB (gamma) space in the Inspector; linearize before
            // computing luminance so it matches how lilToon composes it in the shader
            // (same treatment as the shadow colors of the occlusion).
            // The toon highlight reflects the color in GetSpecular() because a lower gloss erases the highlight.
            var reflectionColorGrayscale = IsToonHighlight ? 1.0f : ReflectionColorWeight;
            var reflectionGrayscaleTex = RenderTexture.GetTemporary(reflectionColorTexWidth, reflectionColorTexHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat0 = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            mat0.SetTexture("_Texture0", reflectionColorTex);
            mat0.SetFloat("_Texture0Input", 4); // Grayscale
            mat0.SetFloat("_Texture0Output", 3); // A
            mat0.SetFloat("_Texture0Scale", reflectionColorGrayscale); // Bake ReflectionColor tint (Float property avoids Color gamma auto-conversion)
            Graphics.Blit(null, reflectionGrayscaleTex, mat0);

            var rt1 = RenderTexture.GetTemporary(sourceWidth, sourceHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat1 = new Material(Shader.Find("Hidden/VRCQuestTools/Multiply"));
            mat1.SetTexture("_Texture0", alphaGlossMap);
            mat1.SetTexture("_Texture1", reflectionGrayscaleTex);
            Graphics.Blit(null, rt1, mat1);

            var rt2 = RenderTexture.GetTemporary(targetWidth, targetHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt1, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(alphaGlossMap);
                RenderTexture.ReleaseTemporary(reflectionGrayscaleTex);
                RenderTexture.ReleaseTemporary(rt1);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(mat);
                UnityEngine.Object.DestroyImmediate(mat0);
                UnityEngine.Object.DestroyImmediate(mat1);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMatcap(Action<Texture2D> completion)
        {
            var color = lilMaterial.MatCapColor;
            if (lilMaterial.MatCapBlendingMode == LilToonMaterial.MatCapBlendMode.Add || lilMaterial.MatCapBlendingMode == LilToonMaterial.MatCapBlendMode.Screen)
            {
                color = DarkenMatcapByAlbedoMix(color, lilMaterial.MatCapMainStrength);
            }

            // The transparent part must have no effect: adding black or multiplying by white keeps the main color.
            var background = GetMapcapType() == ToonStandardMaterialWrapper.MatcapTypeMode.Multiplicative ? Color.white : Color.black;
            return BakeMatcap(lilMaterial.MatCapTex, color, background, completion);
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMatcapMask(Action<Texture2D> completion)
        {
            var matcapMask = (Texture2D)lilMaterial.MatCapMask;

            // Check platform override settings from source texture
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(matcapMask);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;

            var (width, height) = TextureUtility.AspectFitReduction(matcapMask.width, matcapMask.height, maxTextureSize);

            var rt = RenderTexture.GetTemporary(matcapMask.width, matcapMask.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            mat.SetTexture("_Texture0", matcapMask);
            mat.SetFloat("_Texture0Input", 4); // Grayscale
            mat.SetFloat("_Texture0Output", 0); // R

            Graphics.Blit(null, rt, mat);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(mat);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateMetallicMap(Action<Texture2D> completion)
        {
            var metallic = (Texture2D)lilMaterial.MetallicMap;
            var metallicWidth = metallic ? metallic.width : 4;
            var metallicHeight = metallic ? metallic.height : 4;
            var reflectionColorTex = (Texture2D)lilMaterial.ReflectionColorTex;
            var reflectionColorWidth = reflectionColorTex ? reflectionColorTex.width : 4;
            var reflectionColorHeight = reflectionColorTex ? reflectionColorTex.height : 4;

            var originalWidth = Math.Max(metallicWidth, reflectionColorWidth);
            var originalHeight = Math.Max(metallicHeight, reflectionColorHeight);

            // Check platform override settings from source textures
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(metallic, reflectionColorTex);
            var maxTextureSize = platformOverride?.MaxTextureSize ?? (int)Settings.maxTextureSize;

            var (width, height) = TextureUtility.AspectFitReduction(originalWidth, originalHeight, maxTextureSize);

            // ReflectionColor is authored in sRGB (gamma) space in the Inspector; linearize before
            // computing luminance so it matches how lilToon composes it in the shader
            // (same treatment as the shadow colors of the occlusion).
            var reflectionColor = lilMaterial.ReflectionColor;
            var reflectionGrayscale = Utils.ColorUtility.GetRec709Grayscale(reflectionColor.linear) * reflectionColor.a;
            var reflectionGrayscaleTex = RenderTexture.GetTemporary(reflectionColorWidth, reflectionColorHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat0 = new Material(Shader.Find("Hidden/VRCQuestTools/Swizzle"));
            mat0.SetTexture("_Texture0", reflectionColorTex);
            mat0.SetFloat("_Texture0Input", 4); // Grayscale
            mat0.SetFloat("_Texture0Output", 0); // R
            mat0.SetFloat("_Texture0Scale", reflectionGrayscale); // Bake ReflectionColor tint (Float property avoids Color gamma auto-conversion)
            Graphics.Blit(null, reflectionGrayscaleTex, mat0);

            var rt = RenderTexture.GetTemporary(originalWidth, originalHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var mat = new Material(Shader.Find("Hidden/VRCQuestTools/Multiply"));
            mat.SetTexture("_Texture0", reflectionGrayscaleTex);
            mat.SetTexture("_Texture1", metallic);
            Graphics.Blit(null, rt, mat);

            var rt2 = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            TextureUtility.DownscaleBlit(rt, false, rt2);

            return TextureUtility.RequestReadbackRenderTexture(rt2, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(reflectionGrayscaleTex);
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(rt2);
                UnityEngine.Object.DestroyImmediate(mat0);
                UnityEngine.Object.DestroyImmediate(mat);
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
                        break;
                    case MaskType.DetailMask:
                        break;
                    case MaskType.MetallicMap:
                        GenerateMetallicMap((tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 0); // R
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
                                swizzleMat.SetFloat($"_Texture{index}Input", 0); // R
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                    case MaskType.OcculusionMap:
                        ((IOcclusionSource)lilMaterial).GenerateOcclusionMap(true, Settings.maxTextureSize, (tex) =>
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
                    case MaskType.GlossMap:
                        GenerateGlossMap((tex) =>
                        {
                            if (tex)
                            {
                                swizzleMat.SetTexture($"_Texture{index}", tex);
                                swizzleMat.SetFloat($"_Texture{index}Input", 3); // A
                                swizzleMat.SetFloat($"_Texture{index}Output", (int)mask.Channel);
                                maxHeight = Math.Max(maxHeight, tex.height);
                                maxWidth = Math.Max(maxWidth, tex.width);
                            }
                        }).WaitForCompletion();
                        break;
                }
            }

            // Check platform override settings from source textures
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
            var material = new Material(lilMaterial.Material);
            material.parent = null;

            if (AssetUtility.CanLilToonBakeShadowRamp())
            {
                material.shader = AssetUtility.GetLilToon2Ramp();
            }
            else
            {
                throw new InvalidOperationException("lilToon 1.10.0 or later is required to bake shadow ramp.");
            }

            // lilToon's baker ignores _ShadowMainStrength. The part which depends on the main color is GetShadowTint.
            if (lilMaterial.ShadowMainStrength > 0.0f)
            {
                foreach (var property in new[] { "_ShadowColor", "_Shadow2ndColor", "_Shadow3rdColor" })
                {
                    material.SetColor(property, ScaleRGB(material.GetColor(property).linear, 1.0f - lilMaterial.ShadowMainStrength).gamma);
                }
            }

            var width = 128;
            var height = 16;
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(null, rt, material);

            return TextureUtility.RequestReadbackRenderTexture(rt, true, false, (tex) =>
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(material);
                completion?.Invoke(tex);
            });
        }

        /// <inheritdoc/>
        internal override CullMode GetCulling()
        {
            return lilMaterial.CullMode;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetGlossMapST()
        {
            return ((IPhysicalSpecularSource)lilMaterial).PhysicalSmoothnessMapUV.ToMeshUV0Tiling(MainTextureST);
        }

        /// <inheritdoc/>
        internal override float GetGlossStrength()
        {
            return GetSpecular().GetGlossStrength();
        }

        /// <inheritdoc/>
        internal override Color GetMainColor()
        {
            // Called only without an albedo texture, so there is no matcap mask which limits the replacement.
            return Settings.useMatcap
                ? ScaleReplacedMainColor(lilMaterial.Material.color)
                : lilMaterial.Material.color;
        }

        /// <inheritdoc/>
        internal override ToonStandardMaterialWrapper.MatcapTypeMode GetMapcapType()
        {
            switch (lilMaterial.MatCapBlendingMode)
            {
                case LilToonMaterial.MatCapBlendMode.Normal:
                case LilToonMaterial.MatCapBlendMode.Add:
                case LilToonMaterial.MatCapBlendMode.Screen:
                    return ToonStandardMaterialWrapper.MatcapTypeMode.Additive;
                case LilToonMaterial.MatCapBlendMode.Multiply:
                    return ToonStandardMaterialWrapper.MatcapTypeMode.Multiplicative;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetMatcapMaskST()
        {
            // lilToon samples _MatCapBlendMask with its own tiling on the main texture UV.
            var uv = new TextureUV(TextureUVBasis.MainUV, lilMaterial.MatCapMaskTextureScale, lilMaterial.MatCapMaskTextureOffset);
            return uv.ToMeshUV0Tiling(MainTextureST);
        }

        /// <inheritdoc/>
        internal override float GetMatcapMaskStrength()
        {
            // The part which the normal mode multiplies by the main color is included in the main color instead.
            return lilMaterial.MatCapBlendingMode == LilToonMaterial.MatCapBlendMode.Normal
                ? lilMaterial.MatCapStrength * (1.0f - Mathf.Clamp01(lilMaterial.MatCapMainStrength))
                : lilMaterial.MatCapStrength;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetMetallicMapST()
        {
            return ((IPhysicalSpecularSource)lilMaterial).PhysicalMetallicMapUV.ToMeshUV0Tiling(MainTextureST);
        }

        /// <inheritdoc/>
        internal override float GetMetallicStrength()
        {
            // lilToon _Metallic is a [Gamma] property, while Toon Standard uses _MetallicStrength linearly.
            return ((IPhysicalSpecularSource)lilMaterial).MetallicLinear;
        }

        /// <inheritdoc/>
        internal override float GetMinBrightness() => ((IMinimumBrightnessSource)lilMaterial).MinimumBrightness;

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetNormalMapST()
        {
            return ((INormalMapSource)lilMaterial).NormalMapUV.ToMeshUV0Tiling(MainTextureST);
        }

        /// <inheritdoc/>
        internal override float GetReflectance()
        {
            return GetSpecular().GetReflectance();
        }

        /// <inheritdoc/>
        internal override float GetRimAlbedoTint()
        {
            return lilMaterial.RimMainStrength;
        }

        /// <inheritdoc/>
        internal override Color GetRimColor()
        {
            return rimLight.Value.Color;
        }

        /// <inheritdoc/>
        internal override bool GetRimEnvironmental()
        {
            // Toon Standard cannot apply the lighting partially.
            return lilMaterial.RimEnableLighting >= 0.5f;
        }

        /// <inheritdoc/>
        internal override float GetRimIntensity()
        {
            return rimLight.Value.Intensity;
        }

        /// <inheritdoc/>
        internal override float GetRimRange()
        {
            return GetLilToonRimShape(lilMaterial.RimLightBorder, lilMaterial.RimLightBlur, lilMaterial.RimFresnelPower).Range;
        }

        /// <inheritdoc/>
        internal override float GetRimSoftness()
        {
            return GetLilToonRimShape(lilMaterial.RimLightBorder, lilMaterial.RimLightBlur, lilMaterial.RimFresnelPower).Softness;
        }

        /// <inheritdoc/>
        internal override float GetSharpness()
        {
            return GetSpecular().GetSharpness();
        }

        /// <inheritdoc/>
        internal override bool GetUseGlossMap()
        {
            if (!lilMaterial.UseReflection)
            {
                return false;
            }
            return lilMaterial.SmoothnessTex != null || lilMaterial.ReflectionColorTex != null || (!IsToonHighlight && lilMaterial.ReflectionColor != Color.white);
        }

        /// <inheritdoc/>
        internal override bool GetUseMatcap()
        {
            return lilMaterial.UseMatCap;
        }

        /// <inheritdoc/>
        internal override bool GetUseMatcapMask()
        {
            return lilMaterial.UseMatCap && lilMaterial.MatCapMask != null;
        }

        /// <inheritdoc/>
        internal override bool GetUseMetallicMap()
        {
            if (!lilMaterial.UseReflection)
            {
                return false;
            }
            return lilMaterial.MetallicMap != null || lilMaterial.ReflectionColorTex != null || lilMaterial.ReflectionColor != Color.white;
        }

        /// <inheritdoc/>
        internal override (Vector2 Scale, Vector2 Offset) GetOcculusionMapST()
        {
            return ((IOcclusionSource)lilMaterial).OcclusionMapUV.ToMeshUV0Tiling(MainTextureST);
        }

        /// <inheritdoc/>
        internal override bool GetUseRimLighting()
        {
            // Toon Standard can only add the rim, so a rim which darkens the edge would light it up instead.
            return lilMaterial.UseRimLight && !lilMaterial.IsRimLightMultiplicative;
        }

        /// <inheritdoc/>
        internal override float GetShadowTint()
        {
            var mainStrength = lilMaterial.ShadowMainStrength;
            if (mainStrength <= 0.0f)
            {
                return 0.0f;
            }

            // With the contrast m (_ShadowMainStrength), lilToon multiplies the main color by
            //   lerp(1, color * lerp(1, main, m), strength)
            // in shadows, while Toon Standard multiplies it by
            //   ramp + (1 - ramp) * tint * main
            // where the ramp is baked as lerp(1, color * (1 - m), strength). Solve it for the tint. The tint is a single value,
            // so the brightness of the shadow color is averaged between the 1st shadow and the darkest part with all shadows.
            var color1 = lilMaterial.ShadowColor.linear;
            var c2 = lilMaterial.Shadow2ndColor;
            var c3 = lilMaterial.Shadow3rdColor;
            var colorAll = Color.Lerp(Color.Lerp(color1, c2.linear, c2.a), c3.linear, c3.a);
            var brightness = (Utils.ColorUtility.GetRec709Grayscale(color1) + Utils.ColorUtility.GetRec709Grayscale(colorAll)) / 2.0f;

            var ramp = Mathf.Lerp(1.0f, brightness * (1.0f - mainStrength), lilMaterial.ShadowStrength);
            return ramp < 1.0f ? Mathf.Clamp01(lilMaterial.ShadowStrength * brightness * mainStrength / (1.0f - ramp)) : 0.0f;
        }

        /// <inheritdoc/>
        internal override bool GetUseShadowRamp()
        {
            return lilMaterial.UseShadow;
        }

        /// <inheritdoc/>
        internal override bool GetUseSpecular()
        {
            return lilMaterial.UseReflection;
        }

        /// <summary>
        /// Gets the specular of the material.
        /// </summary>
        /// <returns>Specular.</returns>
        private LilToonStyleSpecular GetSpecular()
        {
            return new LilToonStyleSpecular
            {
                Smoothness = lilMaterial.Smoothness,

                // lilToon _Reflectance is a [Gamma] property.
                LinearReflectance = Mathf.GammaToLinearSpace(lilMaterial.Reflectance),
                ColorWeight = IsToonHighlight ? ReflectionColorWeight : 1.0f,
                ApplySpecular = lilMaterial.ApplySpecular,
                ApplyReflection = lilMaterial.ApplyReflection,
                SpecularToon = lilMaterial.SpecularToon,
                SpecularBorder = lilMaterial.SpecularBorder,
                SpecularBlur = lilMaterial.SpecularBlur,
            };
        }

        /// <summary>
        /// Scales the main color where the matcap replaces it, because Toon Standard adds the matcap to it.
        /// </summary>
        /// <param name="mainColor">Main color in sRGB.</param>
        /// <returns>Main color in sRGB.</returns>
        private Color ScaleReplacedMainColor(Color mainColor)
        {
            var scale = lilMaterial.MatCapMainColorScale;
            if (scale == Color.white)
            {
                return mainColor;
            }
            var color = (mainColor.linear * scale).gamma;
            color.a = mainColor.a;
            return color;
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
                    return lilMaterial.MetallicMap;
                case MaskType.MatcapMask:
                    return lilMaterial.MatCapMask;
                case MaskType.OcculusionMap:
                    return lilMaterial.AOMap;
                case MaskType.GlossMap:
                    return lilMaterial.SmoothnessTex;
                default:
                    // lilToon doesn't have detail mask
                    return null;
            }
        }
    }
}
