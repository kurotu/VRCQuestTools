// <copyright file="PoiyomiMaterial.PhysicalSpecular.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Physical specular source implementation of Poiyomi material.
    /// </content>
    /// <remarks>
    /// Only the Mochie BRDF ("Reflections &amp; Specular") is a Unity Standard compatible metallic/smoothness model.
    /// Stylized reflections are toon highlights which have no physical equivalent, and they take priority over Mochie.
    /// </remarks>
    internal partial class PoiyomiMaterial : IPhysicalSpecularSource
    {
        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UsePhysicalSpecular => UsePhysicalSpecular;

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UseSpecularHighlights => UsePhysicalSpecular && MochieSpecularStrength > 0.0f;

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UseReflections => UsePhysicalSpecular && ReflectionMaskFactor > 0.0f;

        /// <inheritdoc/>
        /// <remarks>
        /// Mochie metallic is a linear value. Poiyomi inverts the product of the multiplier and the map,
        /// so an inverted map is baked as <c>1 - multiplier * map</c> with the factor 1.
        /// The reflection mask weakens both the reflections and the darkening of the base color by metallic.
        /// Target shaders have no such mask, so it is multiplied to metallic, which is almost the same for both of them.
        /// Direct light highlights, which the mask does not weaken in Poiyomi, get weaker there.
        /// </remarks>
        float IPhysicalSpecularSource.MetallicLinear
        {
            get
            {
                if (!UsePhysicalSpecular)
                {
                    return 0.0f;
                }
                return UnmaskedMetallicFactor * ReflectionMaskFactor;
            }
        }

        /// <inheritdoc/>
        /// <remarks>The smoothness map is inverted in the same way as the metallic map.</remarks>
        float IPhysicalSpecularSource.Smoothness
        {
            get
            {
                if (!UsePhysicalSpecular)
                {
                    return 0.0f;
                }
                var multiplier = RoughnessMultiplier;
                if (!RoughnessMapInvert)
                {
                    return multiplier;
                }
                return UsePhysicalSmoothnessMap ? 1.0f : 1.0f - multiplier;
            }
        }

        /// <inheritdoc/>
        /// <remarks>The metallic map has the values of the metallic channel and the reflection mask channel of Packed Maps.</remarks>
        bool IPhysicalSpecularSource.UsePhysicalMetallicMap => UseMetallicChannel || (UseReflectionMaskChannel && UnmaskedMetallicFactor * ReflectionMaskFactor > 0.0f);

        /// <inheritdoc/>
        TextureUV IPhysicalSpecularSource.PhysicalMetallicMapUV => new TextureUV(TextureUVBasis.MeshUV0, MetallicMapsTextureScale, MetallicMapsTextureOffset);

        /// <inheritdoc/>
        /// <remarks>Channel 4 means "White", which does not read the map.</remarks>
        bool IPhysicalSpecularSource.UsePhysicalSmoothnessMap => UsePhysicalSmoothnessMap;

        /// <inheritdoc/>
        TextureUV IPhysicalSpecularSource.PhysicalSmoothnessMapUV => new TextureUV(TextureUVBasis.MeshUV0, MetallicMapsTextureScale, MetallicMapsTextureOffset);

        /// <summary>
        /// Gets a value indicating whether the metallic channel of Packed Maps is used. Channel 4 means "White", which does not read the map.
        /// </summary>
        internal bool UseMetallicChannel => UsePhysicalSpecular && MetallicMaps != null && MetallicMapsMetallicChannel < 4;

        /// <summary>
        /// Gets a value indicating whether the reflection mask channel of Packed Maps is used.
        /// The mask is ignored when it does not share the UV with the metallic map, because they cannot be baked into one texture.
        /// </summary>
        internal bool UseReflectionMaskChannel => HasReflectionMaskChannel && !UseSplitMaskSampling;

        /// <summary>
        /// Gets the factor of the reflection mask. The inverted mask channel is baked as <c>1 - strength * mask</c> with the factor 1.
        /// It is also 1 when the inverted mask channel is ignored, so that an unknown mask does not remove metallic.
        /// </summary>
        internal float ReflectionMaskFactor => GetInvertibleFactor(MochieReflectionStrength, ReflectionMaskInvert, HasReflectionMaskChannel);

        private bool UsePhysicalSpecular => UseSpecular && !UseStylizedReflections;

        /// <summary>
        /// Gets a value indicating whether Poiyomi reads the reflection mask from Packed Maps. Channel 4 means "White", which does not read the map.
        /// </summary>
        private bool HasReflectionMaskChannel => UsePhysicalSpecular && MetallicMaps != null && MetallicMapsReflectionMaskChannel < 4;

        private float UnmaskedMetallicFactor => GetInvertibleFactor(MetallicMultiplier, MetallicMapInvert, UseMetallicChannel);

        private bool UsePhysicalSmoothnessMap => UsePhysicalSpecular && MetallicMaps != null && MetallicMapsRoughnessChannel < 4;

        /// <inheritdoc/>
        AsyncCallbackRequest IPhysicalSpecularSource.GeneratePhysicalMetallicMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            return SourceTextureBakes.Swizzle(MetallicMaps, SetUpMetallicMapSwizzle, GetPhysicalSpecularMaxTextureSize(maxTextureSize), completion);
        }

        /// <inheritdoc/>
        AsyncCallbackRequest IPhysicalSpecularSource.GeneratePhysicalSmoothnessMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            var invert = RoughnessMapInvert;
            var multiplier = RoughnessMultiplier;
            return SourceTextureBakes.BakeChannel(MetallicMaps, (int)MetallicMapsRoughnessChannel, 3, invert ? -multiplier : 1.0f, invert ? 1.0f : 0.0f, GetPhysicalSpecularMaxTextureSize(maxTextureSize), completion);
        }

        /// <inheritdoc/>
        Texture[] IPhysicalSpecularSource.GetPhysicalSpecularMapSourceTextures()
        {
            return MetallicMaps != null ? new[] { MetallicMaps } : new Texture[0];
        }

        /// <inheritdoc/>
        (int MaxTextureSize, TextureFormat Format)? IPhysicalSpecularSource.GetPhysicalSpecularMapPlatformOverride()
        {
            return TextureUtility.GetBestPlatformOverrideSettings(((IPhysicalSpecularSource)this).GetPhysicalSpecularMapSourceTextures());
        }

        /// <summary>
        /// Sets up the swizzle material which bakes the metallic map multiplied by the reflection mask in R.
        /// </summary>
        /// <param name="swizzleMat">Swizzle material whose first texture is Packed Maps.</param>
        internal void SetUpMetallicMapSwizzle(Material swizzleMat)
        {
            swizzleMat.SetFloat("_Texture0Output", 0); // R
            if (UseMetallicChannel)
            {
                swizzleMat.SetFloat("_Texture0Input", MetallicMapsMetallicChannel);
                swizzleMat.SetFloat("_Texture0Scale", MetallicMapInvert ? -MetallicMultiplier : 1.0f);
                swizzleMat.SetFloat("_Texture0Offset", MetallicMapInvert ? 1.0f : 0.0f);
            }
            else
            {
                // White.
                swizzleMat.SetFloat("_Texture0Scale", 0.0f);
                swizzleMat.SetFloat("_Texture0Offset", 1.0f);
            }

            if (UseReflectionMaskChannel)
            {
                swizzleMat.SetFloat("_Texture0FactorInput", MetallicMapsReflectionMaskChannel);
                swizzleMat.SetFloat("_Texture0FactorScale", ReflectionMaskInvert ? -MochieReflectionStrength : 1.0f);
                swizzleMat.SetFloat("_Texture0FactorOffset", ReflectionMaskInvert ? 1.0f : 0.0f);
            }
        }

        /// <summary>
        /// Gets the factor of a value which Poiyomi inverts after multiplying the map.
        /// </summary>
        /// <param name="multiplier">Multiplier of the map.</param>
        /// <param name="invert">Whether the value is inverted.</param>
        /// <param name="useMap">Whether the value has a map.</param>
        /// <returns>Factor to multiply to the baked map, or the value itself without the map.</returns>
        private static float GetInvertibleFactor(float multiplier, bool invert, bool useMap)
        {
            if (!invert)
            {
                return multiplier;
            }
            return useMap ? 1.0f : 1.0f - multiplier;
        }

        private int GetPhysicalSpecularMaxTextureSize(TextureSizeLimit maxTextureSize)
        {
            return ((IPhysicalSpecularSource)this).GetPhysicalSpecularMapPlatformOverride()?.MaxTextureSize ?? (int)maxTextureSize;
        }
    }
}
