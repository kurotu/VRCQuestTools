// <copyright file="StandardLiteGenerator.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Material generator for VRChat/Mobile/Standard Lite.
    /// </summary>
    /// <remarks>
    /// The source material is read through the source feature interfaces (<see cref="IAlbedoSource"/>, <see cref="INormalMapSource"/>,
    /// <see cref="IEmissionSource"/>, <see cref="IOcclusionSource"/> and <see cref="IPhysicalSpecularSource"/>).
    /// A feature is converted only when the source implements its interface, so unsupported shaders contribute their albedo only.
    /// The mapping onto Standard Lite follows the Standard Lite shader:
    /// <list type="bullet">
    /// <item>Every texture is sampled with _MainTex_ST, so textures are baked into the main texture's UV space.</item>
    /// <item>Metallic (R), occlusion (G) and smoothness (A) are packed into one texture assigned to both slots.</item>
    /// <item>Occlusion only darkens ambient light and reflections. The source strength is reused as an approximation.</item>
    /// <item>There is no minimum brightness, matcap, rim light, shadow ramp nor culling option.</item>
    /// </list>
    /// </remarks>
    internal class StandardLiteGenerator : IMaterialGenerator
    {
        private const string SwizzleShaderName = "Hidden/VRCQuestTools/Swizzle";

        private readonly StandardLiteConvertSettings settings;
        private readonly bool forEditorPreview;
        private readonly TextureGeneratedCallback textureGenerated;

        /// <summary>
        /// Initializes a new instance of the <see cref="StandardLiteGenerator"/> class.
        /// </summary>
        /// <param name="settings">Convert settings.</param>
        /// <param name="forEditorPreview">Whether the conversion is for the NDMF editor preview.</param>
        /// <param name="textureGenerated">Callback to report the source of generated textures.</param>
        internal StandardLiteGenerator(StandardLiteConvertSettings settings, bool forEditorPreview = false, TextureGeneratedCallback textureGenerated = null)
        {
            this.settings = settings;
            this.forEditorPreview = forEditorPreview;
            this.textureGenerated = textureGenerated;
        }

        /// <inheritdoc/>
        public AsyncCallbackRequest GenerateMaterial(MaterialBase material, UnityEditor.BuildTarget buildTarget, bool saveTextureAsPng, string texturesPath, Action<Material> completion)
        {
            if (!settings.generateQuestTextures)
            {
                return new ResultRequest<Material>(ConvertWithoutTextures(material), completion);
            }

            return new ResultRequest<Material>(Generate(material, buildTarget, saveTextureAsPng, texturesPath), completion);
        }

        /// <inheritdoc/>
        public AsyncCallbackRequest GenerateTextures(MaterialBase material, UnityEditor.BuildTarget buildTarget, bool saveAsPng, string texturesPath, Action completion)
        {
            return GenerateMaterial(material, buildTarget, saveAsPng, texturesPath, (newMaterial) =>
            {
                completion?.Invoke();
            });
        }

        /// <summary>
        /// Creates the albedo bake request for Standard Lite.
        /// The normal map and emission are folded into the albedo only when Standard Lite does not render them from the source.
        /// </summary>
        /// <param name="settings">Standard Lite settings.</param>
        /// <param name="material">Source material.</param>
        /// <returns>Albedo bake request.</returns>
        internal static AlbedoBakeRequest CreateAlbedoBakeRequest(StandardLiteConvertSettings settings, MaterialBase material)
        {
            var rendersNormalMap = settings.useNormalMap && material is INormalMapSource normalMapSource && normalMapSource.UseNormalMap;
            var rendersEmission = settings.useEmission && material is IEmissionSource emissionSource && emissionSource.UseEmission;
            return new AlbedoBakeRequest
            {
                GenerateQuestTextures = settings.generateQuestTextures,
                MaxTextureSize = settings.maxTextureSize,
                MobileTextureFormat = settings.mobileTextureFormat,
                Brightness = 1.0f,
                ShadeFromNormalMap = !rendersNormalMap,
                FoldEmission = !rendersEmission,

                // Standard Lite has no matcap, so the albedo is not prepared for it.
                TargetRendersMatcap = false,
            };
        }

        /// <summary>
        /// Converts a linear metallic value to Standard Lite's _Metallic, which is a [Gamma] property.
        /// </summary>
        private static float ToMetallicProperty(float linear)
        {
            // Assumption: Unity linearizes [Gamma] float properties in linear color space projects.
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.LinearToGammaSpace(linear) : linear;
        }

        /// <summary>
        /// Gets the source textures of the packed metallic/occlusion/smoothness texture, the most representative one first.
        /// </summary>
        /// <param name="occlusionSource">Occlusion source when occlusion is packed, otherwise null.</param>
        /// <param name="specularSource">Specular source when its maps are packed, otherwise null.</param>
        private static Texture[] GetPackedMapSourceTextures(IOcclusionSource occlusionSource, IPhysicalSpecularSource specularSource)
        {
            var occlusionTextures = occlusionSource?.GetOcclusionMapSourceTextures() ?? new Texture[0];
            var specularTextures = specularSource?.GetPhysicalSpecularMapSourceTextures() ?? new Texture[0];
            return occlusionTextures.Concat(specularTextures).ToArray();
        }

        /// <summary>
        /// Gets the main texture tiling and offset, which Standard Lite applies to every texture.
        /// </summary>
        private static (Vector2 Scale, Vector2 Offset) GetMainTextureST(MaterialBase material)
        {
            // Shaders without _MainTex have no tiling to read.
            if (!HasMainTextureProperty(material))
            {
                return (Vector2.one, Vector2.zero);
            }
            return ((IAlbedoSource)material).MainTextureST;
        }

        private static bool HasMainTextureProperty(MaterialBase material)
        {
            return material.Material.GetTexturePropertyNames().Contains("_MainTex");
        }

        /// <summary>
        /// Resamples a texture with a scale and offset. The result stays readable because normal map compression reads its pixels.
        /// </summary>
        private static AsyncCallbackRequest RemapTexture(Texture2D source, (Vector2 Scale, Vector2 Offset) remap, bool linear, Action<Texture2D> completion)
        {
            var mat = new Material(Shader.Find(SwizzleShaderName));
            for (var i = 0; i < 4; i++)
            {
                mat.SetTexture($"_Texture{i}", source);
                mat.SetFloat($"_Texture{i}Input", i);
                mat.SetFloat($"_Texture{i}Output", i);
            }

            // The swizzle shader samples all inputs with _Texture0_ST.
            mat.SetTextureScale("_Texture0", remap.Scale);
            mat.SetTextureOffset("_Texture0", remap.Offset);
            source.wrapMode = TextureWrapMode.Repeat;

            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            Graphics.Blit(null, rt, mat);

            // GPU readback results are not readable, so read the pixels synchronously.
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var result = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, true, linear);
            result.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            result.Apply(true);
            RenderTexture.active = previous;

            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(mat);
            UnityEngine.Object.DestroyImmediate(source);
            return new ResultRequest<Texture2D>(result, completion);
        }

        /// <summary>
        /// Runs a bake and remaps the result to the main texture's UV space when the source shader samples it differently.
        /// </summary>
        private static AsyncCallbackRequest BakeInMainTextureSpace(Func<Action<Texture2D>, AsyncCallbackRequest> bake, TextureUV uv, (Vector2 Scale, Vector2 Offset) mainST, bool linear, Action<Texture2D> completion)
        {
            Texture2D baked = null;
            bake((t) => baked = t).WaitForCompletion();
            var remap = uv.GetRemapFromMainTextureSpace(mainST);
            if (baked == null || !remap.HasValue)
            {
                return new ResultRequest<Texture2D>(baked, completion);
            }
            return RemapTexture(baked, remap.Value, linear, completion);
        }

        /// <summary>
        /// Gets the material color of a constant emission. Standard Lite has no emission strength, so it is folded into the color, and emission brighter than 1 is darkened to it.
        /// </summary>
        private static Color GetConstantEmissionColor(IEmissionSource emissionSource)
        {
            var linear = emissionSource.EmissionColor * emissionSource.EmissionStrength;
            linear.a = 1.0f;
            return Utils.ColorUtility.LinearToLdr(linear);
        }

        /// <summary>
        /// Gets the emission source when the emission is converted.
        /// </summary>
        private IEmissionSource GetEmissionSource(MaterialBase material)
        {
            return settings.useEmission && material is IEmissionSource emissionSource && emissionSource.UseEmission ? emissionSource : null;
        }

        /// <summary>
        /// Gets the physical specular source when the specular is converted.
        /// </summary>
        private IPhysicalSpecularSource GetSpecularSource(MaterialBase material)
        {
            return settings.useSpecular && material is IPhysicalSpecularSource specularSource && specularSource.UsePhysicalSpecular ? specularSource : null;
        }

        private Material Generate(MaterialBase material, UnityEditor.BuildTarget buildTarget, bool saveTextureAsPng, string texturesPath)
        {
            var newMaterial = new StandardLiteMaterialWrapper
            {
                Name = material.Material.name,
            };

            var albedoSource = (IAlbedoSource)material;
            var albedoRequest = CreateAlbedoBakeRequest(settings, material);
            var mainST = GetMainTextureST(material);
            newMaterial.AlbedoTextureScale = mainST.Scale;
            newMaterial.AlbedoTextureOffset = mainST.Offset;

            Texture2D mainTexture = null;
            var mainColor = Color.white;
            if (albedoSource.RequiresAlbedoTexture(albedoRequest))
            {
                Func<Action<Texture2D>, AsyncCallbackRequest> bakeAlbedo = (compl) => albedoSource.GenerateAlbedo(albedoRequest, compl);
                var applyAlbedo = MaterialGeneratorUtility.ReportSourceTexture(textureGenerated, albedoSource.GetAlbedoSourceTextures(albedoRequest), (t) => mainTexture = t);
                MaterialGeneratorUtility.GenerateTexture(material.Material, settings, "main", saveTextureAsPng, texturesPath, bakeAlbedo, applyAlbedo, albedoSource.GetAlbedoPlatformOverride(albedoRequest), forEditorPreview).WaitForCompletion();
            }
            else
            {
                // The color can exceed 1. Limit it in the same way as the baked main texture.
                mainColor = Utils.ColorUtility.Clamp01(material.Material.color);
            }
            newMaterial.Albedo = mainTexture;
            newMaterial.AlbedoColor = mainColor;

            var normalMapSource = material as INormalMapSource;
            if (settings.useNormalMap && normalMapSource != null && normalMapSource.UseNormalMap)
            {
                var isMobile = buildTarget == UnityEditor.BuildTarget.Android || buildTarget == UnityEditor.BuildTarget.iOS;
                var outputRGB = saveTextureAsPng || isMobile;
                Func<Action<Texture2D>, AsyncCallbackRequest> bakeNormalMap = (compl) => BakeInMainTextureSpace((c) => normalMapSource.GenerateNormalMap(outputRGB, settings.maxTextureSize, c), normalMapSource.NormalMapUV, mainST, true, compl);
                var applyNormalMap = MaterialGeneratorUtility.ReportSourceTexture(textureGenerated, normalMapSource.GetNormalMapSourceTextures(), (t) =>
                {
                    newMaterial.NormalMap = t;
                    newMaterial.NormalMapScale = normalMapSource.NormalMapScale;
                });
                MaterialGeneratorUtility.GenerateNormalMap(material.Material, settings, "normal", saveTextureAsPng, texturesPath, bakeNormalMap, applyNormalMap, normalMapSource.GetNormalMapPlatformOverride(), forEditorPreview).WaitForCompletion();
            }

            var specularSource = GetSpecularSource(material);
            var useMetallicMap = specularSource != null && specularSource.UsePhysicalMetallicMap;
            var useSmoothnessMap = specularSource != null && specularSource.UsePhysicalSmoothnessMap;
            var occlusionSource = material as IOcclusionSource;
            var useOcclusion = settings.useOcclusion && occlusionSource != null && occlusionSource.UseOcclusionMap;

            if (specularSource != null)
            {
                newMaterial.Metallic = ToMetallicProperty(specularSource.MetallicLinear);
                newMaterial.Smoothness = specularSource.Smoothness;
                newMaterial.SpecularHighlights = specularSource.UseSpecularHighlights;
                newMaterial.GlossyReflections = specularSource.UseReflections;
            }

            var emissionSource = GetEmissionSource(material);
            if (emissionSource != null)
            {
                // Emission stays enabled for a black color, which may be animated.
                newMaterial.Emission = true;
                if (emissionSource.UseEmissionMap)
                {
                    Func<Action<Texture2D>, AsyncCallbackRequest> bakeEmission = (compl) => BakeInMainTextureSpace((c) => emissionSource.GenerateEmissionMap(albedoRequest, settings.maxTextureSize, 1.0f, c), emissionSource.EmissionMapUV, mainST, false, compl);
                    var applyEmission = MaterialGeneratorUtility.ReportSourceTexture(textureGenerated, emissionSource.GetEmissionMapSourceTextures(), (t) => newMaterial.EmissionMap = t);
                    MaterialGeneratorUtility.GenerateTexture(material.Material, settings, "emission", saveTextureAsPng, texturesPath, bakeEmission, applyEmission, emissionSource.GetEmissionMapPlatformOverride(), forEditorPreview).WaitForCompletion();
                    newMaterial.EmissionColor = Color.white;
                }
                else
                {
                    newMaterial.EmissionColor = GetConstantEmissionColor(emissionSource);
                }
            }

            if (useOcclusion)
            {
                newMaterial.OcclusionStrength = occlusionSource.OcclusionStrength;
            }

            if (useOcclusion || useMetallicMap || useSmoothnessMap)
            {
                var packedOcclusionSource = useOcclusion ? occlusionSource : null;
                var packedSpecularSource = useMetallicMap || useSmoothnessMap ? specularSource : null;
                var platformOverride = GetPackedMapPlatformOverride(packedOcclusionSource, packedSpecularSource);
                Func<Action<Texture2D>, AsyncCallbackRequest> bakePackedMap = (compl) => GeneratePackedMap(useMetallicMap ? specularSource : null, useOcclusion ? occlusionSource : null, useSmoothnessMap ? specularSource : null, mainST, platformOverride, compl);
                var applyPackedMap = MaterialGeneratorUtility.ReportSourceTexture(textureGenerated, GetPackedMapSourceTextures(packedOcclusionSource, packedSpecularSource), (t) =>
                {
                    if (useMetallicMap || useSmoothnessMap)
                    {
                        newMaterial.MetallicSmoothnessMap = t;
                    }
                    if (useOcclusion)
                    {
                        newMaterial.OcclusionMap = t;
                    }
                });
                MaterialGeneratorUtility.GenerateParameterTexture(material.Material, settings, "metallicOcclusionSmoothness", saveTextureAsPng, texturesPath, bakePackedMap, applyPackedMap, platformOverride, forEditorPreview).WaitForCompletion();
            }

            return newMaterial;
        }

        /// <summary>
        /// Gets the platform override of the packed metallic/occlusion/smoothness texture.
        /// </summary>
        /// <param name="occlusionSource">Occlusion source when occlusion is packed, otherwise null.</param>
        /// <param name="specularSource">Specular source when its maps are packed, otherwise null.</param>
        private (int MaxTextureSize, TextureFormat Format)? GetPackedMapPlatformOverride(IOcclusionSource occlusionSource, IPhysicalSpecularSource specularSource)
        {
            var candidates = new List<(int MaxTextureSize, TextureFormat Format)>();
            if (occlusionSource?.GetOcclusionMapPlatformOverride() is var occlusion && occlusion.HasValue)
            {
                candidates.Add(occlusion.Value);
            }
            if (specularSource?.GetPhysicalSpecularMapPlatformOverride() is var specular && specular.HasValue)
            {
                candidates.Add(specular.Value);
            }

            (int MaxTextureSize, TextureFormat Format)? sourceOverride = null;
            foreach (var c in candidates)
            {
                var size = TextureUtility.NormalizeMaxTextureSize(c.MaxTextureSize);
                var current = TextureUtility.NormalizeMaxTextureSize(sourceOverride?.MaxTextureSize);
                if (!sourceOverride.HasValue || (size.HasValue && (!current.HasValue || size.Value < current.Value)))
                {
                    sourceOverride = c;
                }
            }

            if (settings.maskMobileTextureFormat == MobileTextureFormat.NoOverride)
            {
                return sourceOverride;
            }

            var format = (TextureFormat)(int)settings.maskMobileTextureFormat;
            var sourceMaxSize = TextureUtility.NormalizeMaxTextureSize(sourceOverride?.MaxTextureSize);
            var settingsMaxSize = TextureUtility.NormalizeMaxTextureSize((int)settings.maskMaxTextureSize) ?? TextureUtility.NormalizeMaxTextureSize((int)settings.maxTextureSize);
            var maxSize = TextureUtility.MinDefinedMaxTextureSize(sourceMaxSize, settingsMaxSize) ?? 0;
            return (maxSize, format);
        }

        /// <summary>
        /// Generates the packed metallic (R), occlusion (G) and smoothness (A) texture in the main texture's UV space.
        /// </summary>
        /// <param name="metallicSource">Source of the metallic map, or null to leave R white.</param>
        /// <param name="occlusionSource">Source of the occlusion map, or null to leave G white.</param>
        /// <param name="smoothnessSource">Source of the smoothness map, or null to leave A white.</param>
        private AsyncCallbackRequest GeneratePackedMap(IPhysicalSpecularSource metallicSource, IOcclusionSource occlusionSource, IPhysicalSpecularSource smoothnessSource, (Vector2 Scale, Vector2 Offset) mainST, (int MaxTextureSize, TextureFormat Format)? platformOverride, Action<Texture2D> completion)
        {
            // Standard Lite reads metallic from R, occlusion from G and smoothness from A.
            var sources = new List<(Func<Action<Texture2D>, AsyncCallbackRequest> Bake, TextureUV UV, int Channel)>();
            if (metallicSource != null)
            {
                sources.Add(((c) => metallicSource.GeneratePhysicalMetallicMap(settings.maxTextureSize, c), metallicSource.PhysicalMetallicMapUV, 0));
            }
            if (occlusionSource != null)
            {
                sources.Add(((c) => occlusionSource.GenerateOcclusionMap(settings.maxTextureSize, c), occlusionSource.OcclusionMapUV, 1));
            }
            if (smoothnessSource != null)
            {
                sources.Add(((c) => smoothnessSource.GeneratePhysicalSmoothnessMap(settings.maxTextureSize, c), smoothnessSource.PhysicalSmoothnessMapUV, 3));
            }

            var swizzleMat = new Material(Shader.Find(SwizzleShaderName));
            var intermediates = new List<Texture2D>();
            var maxWidth = 1;
            var maxHeight = 1;
            for (var i = 0; i < sources.Count; i++)
            {
                var index = i;
                var source = sources[i];
                BakeInMainTextureSpace(source.Bake, source.UV, mainST, true, (tex) =>
                {
                    if (tex)
                    {
                        intermediates.Add(tex);
                        swizzleMat.SetTexture($"_Texture{index}", tex);
                        swizzleMat.SetFloat($"_Texture{index}Input", source.Channel);
                        swizzleMat.SetFloat($"_Texture{index}Output", source.Channel);
                        maxWidth = Math.Max(maxWidth, tex.width);
                        maxHeight = Math.Max(maxHeight, tex.height);
                    }
                }).WaitForCompletion();
            }

            var sourceMaxSize = TextureUtility.NormalizeMaxTextureSize(platformOverride?.MaxTextureSize);
            var settingsMaxSize = TextureUtility.NormalizeMaxTextureSize((int)settings.maskMaxTextureSize) ?? TextureUtility.NormalizeMaxTextureSize((int)settings.maxTextureSize);
            var maxTextureSize = TextureUtility.MinDefinedMaxTextureSize(sourceMaxSize, settingsMaxSize);
            var (width, height) = maxTextureSize.HasValue
                ? TextureUtility.AspectFitReduction(maxWidth, maxHeight, maxTextureSize.Value)
                : (maxWidth, maxHeight);

            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, swizzleMat);
            return TextureUtility.RequestReadbackRenderTexture(rt, true, true, (tex) =>
            {
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(swizzleMat);
                foreach (var t in intermediates)
                {
                    UnityEngine.Object.DestroyImmediate(t);
                }
                completion?.Invoke(tex);
            });
        }

        /// <summary>
        /// Converts the material to Standard Lite without generating textures.
        /// Only the main texture and a normal map sampled with the main texture's UV can be kept.
        /// </summary>
        private Material ConvertWithoutTextures(MaterialBase material)
        {
            var mainST = GetMainTextureST(material);
            var mainTexture = HasMainTextureProperty(material) ? material.Material.mainTexture : null;
            var newMaterial = new StandardLiteMaterialWrapper
            {
                Name = material.Material.name,
                Albedo = mainTexture,
                AlbedoColor = material.Material.HasProperty("_Color") ? Utils.ColorUtility.Clamp01(material.Material.color) : Color.white,
                AlbedoTextureScale = mainST.Scale,
                AlbedoTextureOffset = mainST.Offset,
            };

            if (settings.useNormalMap && material is INormalMapSource normalMapSource && normalMapSource.UseNormalMap && !normalMapSource.NormalMapUV.GetRemapFromMainTextureSpace(mainST).HasValue)
            {
                newMaterial.NormalMap = normalMapSource.NormalMap;
                newMaterial.NormalMapScale = normalMapSource.NormalMapScale;
            }

            var specularSource = GetSpecularSource(material);
            if (specularSource != null)
            {
                newMaterial.Metallic = ToMetallicProperty(specularSource.MetallicLinear);
                newMaterial.Smoothness = specularSource.Smoothness;
                newMaterial.SpecularHighlights = specularSource.UseSpecularHighlights;
                newMaterial.GlossyReflections = specularSource.UseReflections;
            }

            // Constant emission only; emission textures cannot be kept without baking.
            var emissionSource = GetEmissionSource(material);
            if (emissionSource != null && !emissionSource.UseEmissionMap)
            {
                newMaterial.Emission = true;
                newMaterial.EmissionColor = GetConstantEmissionColor(emissionSource);
            }

            return newMaterial;
        }
    }
}
