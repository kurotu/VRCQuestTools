// <copyright file="StandardLiteConvertSettings.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Settings for Standard Lite material conversion.
    /// </summary>
    [Serializable]
    public class StandardLiteConvertSettings : IMaterialConvertSettings
    {
        /// <summary>
        /// Whether to generate quest textures.
        /// </summary>
        public bool generateQuestTextures = true;

        /// <summary>
        /// Max texture size for quest.
        /// </summary>
        public TextureSizeLimit maxTextureSize = TextureSizeLimit.Max1024x1024;

        /// <summary>
        /// Texture format for android.
        /// </summary>
        public MobileTextureFormat mobileTextureFormat = MobileTextureFormat.NoOverride;

        /// <summary>
        /// Max texture size for the packed metallic/occlusion/smoothness texture.
        /// </summary>
        public TextureSizeLimit maskMaxTextureSize = TextureSizeLimit.Max512x512;

        /// <summary>
        /// Texture format for the packed metallic/occlusion/smoothness texture on android.
        /// </summary>
        public MobileTextureFormat maskMobileTextureFormat = MobileTextureFormat.NoOverride;

        /// <summary>
        /// Whether to use normal map.
        /// </summary>
        public bool useNormalMap = true;

        /// <summary>
        /// Whether to use emission.
        /// </summary>
        public bool useEmission = true;

        /// <summary>
        /// Whether to use occlusion.
        /// </summary>
        public bool useOcclusion = true;

        /// <summary>
        /// Whether to use metallic and smoothness (specular highlights and reflections).
        /// </summary>
        public bool useSpecular = true;

        /// <inheritdoc/>
        public MobileTextureFormat MobileTextureFormat => mobileTextureFormat;

        /// <inheritdoc/>
        public void LoadDefaultAssets()
        {
            // nothing.
        }

        /// <inheritdoc/>
        public string GetCacheKey()
        {
            return JsonUtility.ToJson(this);
        }
    }
}
