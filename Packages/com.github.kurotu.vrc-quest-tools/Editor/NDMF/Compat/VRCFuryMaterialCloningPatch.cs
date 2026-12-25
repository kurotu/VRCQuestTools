// <copyright file="VRCFuryMaterialCloningPatch.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using HarmonyLib;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Reports material copies created by VRCFury to <see cref="MaterialOriginTracker"/>.
    /// VRCFury runs between the NDMF Transforming and Optimizing phases and does not register its copies
    /// in NDMF's ObjectRegistry, so per-material conversion settings and material swaps would otherwise
    /// fail to match the build-time materials.
    /// </summary>
    internal static class VRCFuryMaterialCloningPatch
    {
        private const string HarmonyId = "com.github.kurotu.vrc-quest-tools.vrcfury-material-cloning";
        private const string TargetTypeName = "VF.Utils.ObjectExtensions";
        private const string TargetMethodName = "MarkClonedFrom";

        /// <summary>
        /// Harmony postfix for ObjectExtensions.MarkClonedFrom(). Ignores objects other than materials.
        /// </summary>
        /// <param name="cloneObject">The cloned object.</param>
        /// <param name="sourceObject">The source object.</param>
        internal static void MarkClonedFromPostfix([HarmonyArgument(0)] Object cloneObject, [HarmonyArgument(1)] Object sourceObject)
        {
            if (cloneObject is Material clone && sourceObject is Material source)
            {
                MaterialOriginTracker.RegisterClone(clone, source);
            }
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
            }
            catch (Exception e)
            {
                Logger.LogException(e);
            }
        }
    }
}
