// <copyright file="LilToonMaterial.PhysicalSpecular.cs" company="kurotu">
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
    /// Physical specular source implementation of lilToon material.
    /// </content>
    /// <remarks>
    /// lilToon reflection uses Unity Standard compatible metallic and perceptual smoothness.
    /// Reflection Color and Reflectance only tint and weight the specular, so they are not a part of metallic or smoothness.
    /// </remarks>
    internal partial class LilToonMaterial : IPhysicalSpecularSource
    {
        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UsePhysicalSpecular => UseReflection;

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UseSpecularHighlights => UseReflection && ApplySpecular;

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UseReflections => UseReflection && ApplyReflection;

        /// <inheritdoc/>
        /// <remarks>lilToon's _Metallic is a [Gamma] property, so the shader receives the linearized value.</remarks>
        float IPhysicalSpecularSource.MetallicLinear => Mathf.GammaToLinearSpace(Metallic);

        /// <inheritdoc/>
        float IPhysicalSpecularSource.Smoothness => Smoothness;

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UsePhysicalMetallicMap => UsePhysicalMetallicMap;

        /// <inheritdoc/>
        /// <remarks>lilToon samples the metallic map with its tiling and offset applied to the main texture UV.</remarks>
        TextureUV IPhysicalSpecularSource.PhysicalMetallicMapUV => new TextureUV(TextureUVBasis.MainUV, MetallicMapTextureScale, MetallicMapTextureOffset);

        /// <inheritdoc/>
        bool IPhysicalSpecularSource.UsePhysicalSmoothnessMap => UsePhysicalSmoothnessMap;

        /// <inheritdoc/>
        /// <remarks>lilToon samples the smoothness map with its tiling and offset applied to the main texture UV.</remarks>
        TextureUV IPhysicalSpecularSource.PhysicalSmoothnessMapUV => new TextureUV(TextureUVBasis.MainUV, SmoothnessTexScale, SmoothnessTexOffset);

        private bool UsePhysicalMetallicMap => UseReflection && MetallicMap != null;

        private bool UsePhysicalSmoothnessMap => UseReflection && SmoothnessTex != null;

        /// <inheritdoc/>
        AsyncCallbackRequest IPhysicalSpecularSource.GeneratePhysicalMetallicMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            return SourceTextureBakes.BakeChannel(MetallicMap, 0, 0, 1.0f, 0.0f, GetPhysicalSpecularMaxTextureSize(maxTextureSize), completion);
        }

        /// <inheritdoc/>
        AsyncCallbackRequest IPhysicalSpecularSource.GeneratePhysicalSmoothnessMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion)
        {
            return SourceTextureBakes.BakeChannel(SmoothnessTex, 0, 3, 1.0f, 0.0f, GetPhysicalSpecularMaxTextureSize(maxTextureSize), completion);
        }

        /// <inheritdoc/>
        Texture[] IPhysicalSpecularSource.GetPhysicalSpecularMapSourceTextures()
        {
            var textures = new List<Texture>();
            if (UsePhysicalMetallicMap)
            {
                textures.Add(MetallicMap);
            }
            if (UsePhysicalSmoothnessMap)
            {
                textures.Add(SmoothnessTex);
            }
            return textures.ToArray();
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
