// <copyright file="VRCFuryMaterialCloningPatch.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Tracks material copies created by VRCFury between the NDMF Transforming and Optimizing phases.
    /// VRCFury does not register these copies in NDMF's ObjectRegistry, so per-material conversion
    /// settings and material swaps would otherwise fail to match the build-time materials.
    /// </summary>
    internal static class VRCFuryMaterialCloningPatch
    {
        private const string HarmonyId = "com.github.kurotu.vrc-quest-tools.vrcfury-material-cloning";
        private const string TargetTypeName = "VF.Utils.ObjectExtensions";
        private const string TargetMethodName = "MarkClonedFrom";

        // The VRCFury build runs outside the active NDMF registry. Retain the actual clone references
        // until the Optimizing pass. Unity object equality also survives managed wrapper recreation.
        private static readonly Dictionary<Material, Material> Sources = new Dictionary<Material, Material>();

        /// <summary>
        /// Records the source of a material clone using object identity rather than its name.
        /// </summary>
        /// <param name="cloneObject">The cloned object.</param>
        /// <param name="sourceObject">The source object.</param>
        internal static void MarkClonedFromPostfix([HarmonyArgument(0)] Object cloneObject, [HarmonyArgument(1)] Object sourceObject)
        {
            if (cloneObject is Material clone && sourceObject is Material source && clone != null && source != null && clone != source)
            {
                Sources[clone] = source;
            }
        }

        /// <summary>
        /// Resolves the original material through both NDMF's registry and VRCFury's clone relationship.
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
        /// Clears clone provenance after the Optimizing conversion pass.
        /// </summary>
        internal static void ClearSources()
        {
            Sources.Clear();
        }

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            try
            {
                var targetType = AccessTools.TypeByName(TargetTypeName);
                if (targetType == null)
                {
                    return;
                }

                var method = AccessTools.Method(targetType, TargetMethodName, new[] { typeof(Object), typeof(Object) });
                if (method == null)
                {
                    Logger.LogWarning($"{TargetTypeName}.{TargetMethodName} was not found. VRCFury material copies may not inherit VRCQuestTools material settings.");
                    return;
                }

                // The non-generic provenance hook is called when VRCFury registers a cloned asset.
                var harmony = new Harmony(HarmonyId);
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(VRCFuryMaterialCloningPatch), nameof(MarkClonedFromPostfix)));
                AssemblyReloadEvents.beforeAssemblyReload += () => harmony.UnpatchAll(HarmonyId);
                EditorApplication.update += PruneDestroyedMaterials;
            }
            catch (Exception e)
            {
                Logger.LogException(e);
            }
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
