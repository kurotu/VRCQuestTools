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
        bool IPhysicalSpecularSource.UseReflections => UsePhysicalSpecular && MochieReflectionStrength > 0.0f;

        /// <inheritdoc/>
        /// <remarks>
        /// Mochie metallic is a linear value. Poiyomi inverts the product of the multiplier and the map,
        /// so an inverted map is baked as <c>1 - multiplier * map</c> with the factor 1.
        /// </remarks>
        float IPhysicalSpecularSource.MetallicLinear
        {
            get
            {
                if (!UsePhysicalSpecular)
                {
                    return 0.0f;
                }
                var multiplier = MetallicMultiplier;
                if (!MetallicMapInvert)
                {
                    return multiplier;
                }
                return UsePhysicalMetallicMap ? 1.0f : 1.0f - multiplier;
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
        /// <remarks>Channel 4 means "White", which does not read the map.</remarks>
        bool IPhysicalSpecularSource.UsePhysicalMetallicMap => UsePhysicalMetallicMap;

        /// <inheritdoc/>
        TextureUV IPhysicalSpecularSource.PhysicalMetallicMapUV => new TextureUV(TextureUVBasis.MeshUV0, MetallicMapsTextureScale, MetallicMapsTextureOffset);

        /// <inheritdoc/>
        /// <remarks>Channel 4 means "White", which does not read the map.</remarks>
        bool IPhysicalSpecularSource.UsePhysicalSmoothnessMap => UsePhysicalSmoothnessMap;

        /// <inheritdoc/>
        TextureUV IPhysicalSpecularSource.PhysicalSmoothnessMapUV => new TextureUV(TextureUVBasis.MeshUV0, MetallicMapsTextureScale, MetallicMapsTextureOffset);

        private bool UsePhysicalSpecular => UseSpecular && !UseStylizedReflections;

        private bool UsePhysicalMetallicMap => UsePhysicalSpecular && MetallicMaps != null && MetallicMapsMetallicChannel < 4;

        private bool UsePhysicalSmoothnessMap => UsePhysicalSpecular && MetallicMaps != null && MetallicMapsRoughnessChannel < 4;

        /// <inheritdoc/>
        AsyncCallbackRequest IPhysicalSpecularSource.GeneratePhysicalMetallicMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            var invert = MetallicMapInvert;
            var multiplier = MetallicMultiplier;
            return SourceTextureBakes.BakeChannel(MetallicMaps, (int)MetallicMapsMetallicChannel, 0, invert ? -multiplier : 1.0f, invert ? 1.0f : 0.0f, GetPhysicalSpecularMaxTextureSize(maxTextureSize), completion);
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

        private int GetPhysicalSpecularMaxTextureSize(TextureSizeLimit maxTextureSize)
        {
            return ((IPhysicalSpecularSource)this).GetPhysicalSpecularMapPlatformOverride()?.MaxTextureSize ?? (int)maxTextureSize;
        }
    }
}
