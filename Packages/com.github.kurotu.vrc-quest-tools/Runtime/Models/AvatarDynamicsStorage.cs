// <copyright file="AvatarDynamicsStorage.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Where the Avatar Dynamics settings of an avatar are stored.
    /// </summary>
    public enum AvatarDynamicsStorage
    {
        /// <summary>
        /// Each component to remove is marked by PlatformComponentRemover on its GameObject. Everything else is kept.
        /// This must stay the default value (0) because data saved by older versions doesn't have the field.
        /// </summary>
        PlatformComponentRemover = 0,

        /// <summary>
        /// The components to keep are listed in AvatarConverterSettings. Everything else is removed.
        /// </summary>
        AvatarConverterSettings = 1,
    }
}
