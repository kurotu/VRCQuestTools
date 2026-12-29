// <copyright file="TextureGeneratedCallback.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Callback to report which source texture a generated texture comes from.
    /// Textures which are not generated from a texture, such as shadow ramps, are not reported.
    /// </summary>
    /// <param name="generated">Generated texture.</param>
    /// <param name="source">Source texture which represents the generated texture.</param>
    internal delegate void TextureGeneratedCallback(Texture2D generated, Texture source);
}
