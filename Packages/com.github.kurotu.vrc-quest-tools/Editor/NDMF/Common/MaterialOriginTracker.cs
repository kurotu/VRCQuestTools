// <copyright file="MaterialOriginTracker.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Resolves build-time materials to the materials they were made from.
    /// In addition to NDMF's ObjectRegistry, it follows clones made by tools which don't register them there.
    /// </summary>
    internal static class MaterialOriginTracker
    {
        // Clones may be made outside the active NDMF registry, so they are kept here until the conversion.
        // Unity object equality also survives managed wrapper recreation.
        private static readonly Dictionary<Material, Material> Sources = new Dictionary<Material, Material>();

        /// <summary>
        /// Records the source of a material clone which is not registered in NDMF's ObjectRegistry.
        /// </summary>
        /// <param name="clone">The cloned material.</param>
        /// <param name="source">The source material.</param>
        internal static void RegisterClone(Material clone, Material source)
        {
            if (clone == null || source == null || clone == source)
            {
                return;
            }

            Sources[clone] = source;
        }

        /// <summary>
        /// Resolves the original material through both NDMF's ObjectRegistry and the registered clones.
        /// </summary>
        /// <param name="material">The current build-time material.</param>
        /// <returns>The original material, or the input if no replacement was recorded.</returns>
        internal static Material GetOriginalMaterial(Material material)
        {
            var visited = new HashSet<Material>();
            while (material != null && visited.Add(material))
            {
                var registered = NdmfObjectRegistry.GetReference(material)?.Object as Material;
                if (registered != null && registered != material)
                {
                    material = registered;
                }
                else if (Sources.TryGetValue(material, out var source) && source != null && source != material)
                {
                    material = source;
                }
                else
                {
                    break;
                }
            }

            return material;
        }

        /// <summary>
        /// Forgets all registered clones. Call this when the build no longer needs them.
        /// </summary>
        internal static void Clear()
        {
            Sources.Clear();
        }

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            // Fallback for builds which end before Clear() is called.
            EditorApplication.update += PruneDestroyedMaterials;
        }

        private static void PruneDestroyedMaterials()
        {
            if (Sources.Count == 0)
            {
                return;
            }

            List<Material> destroyed = null;
            foreach (var pair in Sources)
            {
                if (pair.Key == null || pair.Value == null)
                {
                    if (destroyed == null)
                    {
                        destroyed = new List<Material>();
                    }

                    destroyed.Add(pair.Key);
                }
            }

            if (destroyed == null)
            {
                return;
            }

            foreach (var material in destroyed)
            {
                Sources.Remove(material);
            }
        }
    }
}
