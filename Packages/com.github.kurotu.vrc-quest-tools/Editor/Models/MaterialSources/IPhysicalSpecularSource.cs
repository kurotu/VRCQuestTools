// <copyright file="IPhysicalSpecularSource.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Source material which has a Unity Standard compatible metallic/smoothness specular.
    /// </summary>
    internal interface IPhysicalSpecularSource
    {
        /// <summary>
        /// Gets a value indicating whether the specular is a Unity Standard compatible metallic/smoothness model,
        /// which can be expressed by <see cref="MetallicLinear"/> and <see cref="Smoothness"/>.
        /// </summary>
        bool UsePhysicalSpecular { get; }

        /// <summary>
        /// Gets a value indicating whether the physical specular has direct light highlights.
        /// </summary>
        bool UseSpecularHighlights { get; }

        /// <summary>
        /// Gets a value indicating whether the physical specular has environment reflections.
        /// </summary>
        bool UseReflections { get; }

        /// <summary>
        /// Gets the metallic factor as the value the source shader uses in its lighting (linear).
        /// The metallic map is multiplied to this when <see cref="UsePhysicalMetallicMap"/> is true.
        /// A mask which weakens both reflections and the darkening by metallic is included in this and the map.
        /// </summary>
        float MetallicLinear { get; }

        /// <summary>
        /// Gets the perceptual smoothness factor (perceptual roughness = 1 - smoothness).
        /// The smoothness map is multiplied to this when <see cref="UsePhysicalSmoothnessMap"/> is true.
        /// </summary>
        float Smoothness { get; }

        /// <summary>
        /// Gets a value indicating whether a metallic map is used for the physical specular.
        /// </summary>
        bool UsePhysicalMetallicMap { get; }

        /// <summary>
        /// Gets how the source shader samples the metallic map.
        /// </summary>
        TextureUV PhysicalMetallicMapUV { get; }

        /// <summary>
        /// Gets a value indicating whether a smoothness map is used for the physical specular.
        /// </summary>
        bool UsePhysicalSmoothnessMap { get; }

        /// <summary>
        /// Gets how the source shader samples the smoothness map.
        /// </summary>
        TextureUV PhysicalSmoothnessMapUV { get; }

        /// <summary>
        /// Generates the metallic map of the physical specular in R, in the original metallic map's texture space.
        /// The value is multiplied by <see cref="MetallicLinear"/> in the source shader.
        /// </summary>
        /// <param name="maxTextureSize">Max texture size used when the sources have no platform override.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        AsyncCallbackRequest GeneratePhysicalMetallicMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion);

        /// <summary>
        /// Generates the smoothness map of the physical specular in A, in the original smoothness map's texture space.
        /// The value is multiplied by <see cref="Smoothness"/> in the source shader.
        /// </summary>
        /// <param name="maxTextureSize">Max texture size used when the sources have no platform override.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        AsyncCallbackRequest GeneratePhysicalSmoothnessMap(TextureSizeLimit maxTextureSize, Action<Texture2D> completion);

        /// <summary>
        /// Gets the source textures of the physical specular maps, the most representative one first.
        /// </summary>
        /// <returns>Source textures without null. Empty when no texture is used.</returns>
        Texture[] GetPhysicalSpecularMapSourceTextures();

        /// <summary>
        /// Gets the platform override settings for the physical specular maps.
        /// </summary>
        /// <returns>Platform override settings, or null if none.</returns>
        (int MaxTextureSize, TextureFormat Format)? GetPhysicalSpecularMapPlatformOverride();
    }
}
