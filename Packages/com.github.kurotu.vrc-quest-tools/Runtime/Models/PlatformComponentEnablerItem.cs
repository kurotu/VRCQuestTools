// <copyright file="PlatformComponentEnablerItem.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using UnityEngine;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// PlatformComponentEnablerItem is a class that stores whether the component should be enabled.
    /// </summary>
    [Serializable]
    public class PlatformComponentEnablerItem
    {
        /// <summary>
        /// Target component.
        /// </summary>
        public Component component;

        /// <summary>
        /// Whether to enable on Android.
        /// </summary>
        public bool enableOnAndroid;
    }
}
