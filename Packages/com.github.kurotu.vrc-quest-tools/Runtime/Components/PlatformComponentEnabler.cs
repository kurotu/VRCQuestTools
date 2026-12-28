// <copyright file="PlatformComponentEnabler.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Linq;
using KRT.VRCQuestTools.Models;
using UnityEngine;

namespace KRT.VRCQuestTools.Components
{
    /// <summary>
    /// PlatformComponentEnabler enables components on mobile.
    /// Selected components are automatically enabled on mobile builds.
    /// </summary>
    [AddComponentMenu("VRCQuestTools/VQT Platform Component Enabler")]
    [DisallowMultipleComponent]
    public class PlatformComponentEnabler : VRCQuestToolsEditorOnly, INdmfComponent, IManualConversionComponent
    {
        /// <summary>
        /// PlatformComponentEnablerItems to manage components.
        /// </summary>
        public PlatformComponentEnablerItem[] componentSettings = new PlatformComponentEnablerItem[0];

        /// <summary>
        /// Serialized schema version for forward compatibility.
        /// </summary>
        [SerializeField]
#pragma warning disable CS0414
        private int serializedVersion = 1;
#pragma warning restore CS0414

        /// <summary>
        /// Remove non-existing components then add unregistered components.
        /// </summary>
        public void UpdateComponentSettings()
        {
            var components = gameObject.GetComponents<Component>()
                .Where(c => (c is Behaviour))
                .Where(c => !(c is PlatformComponentEnabler))
                .ToArray();

            var keep = componentSettings.Where(s => components.Contains(s.component));
            var add = components.Where(c => componentSettings.Any(s => s.component == c) == false)
                .Select(c => new PlatformComponentEnablerItem { component = c });

            componentSettings = keep.Concat(add).ToArray();
        }
    }
}
