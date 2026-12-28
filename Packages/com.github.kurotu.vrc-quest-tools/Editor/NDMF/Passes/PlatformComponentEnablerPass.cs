// <copyright file="PlatformComponentEnablerPass.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf;
using UnityEngine;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Enable components by PlatformComponentEnabler in NDMF.
    /// </summary>
    internal class PlatformComponentEnablerPass : Pass<PlatformComponentEnablerPass>
    {
        /// <inheritdoc/>
        public override string DisplayName => "Enable platform components";

        /// <summary>
        /// Runs this pass directly for EditMode tests, bypassing the NDMF pass pipeline.
        /// </summary>
        /// <param name="context">BuildContext.</param>
        internal void RunForTest(BuildContext context)
        {
            Execute(context);
        }

        /// <inheritdoc/>
        protected override void Execute(BuildContext context)
        {
            var buildTarget = NdmfHelper.ResolveBuildTarget(context.AvatarRootObject);
            var pces = context.AvatarRootObject.GetComponentsInChildren<PlatformComponentEnabler>(true);

            var componentsToEnable = pces
                .SelectMany(pce => pce.componentSettings)
                .Where(s => s.component != null)
                .Where(s => IsDecendant(s.component.gameObject, context.AvatarRootObject))
                .Where(s => (buildTarget == Models.BuildTarget.Android && s.enableOnAndroid))
                .Select(s => s.component)
                .OfType<Behaviour>()
                .ToArray();

            // Enable components.
            foreach (var behaviour in componentsToEnable)
            {
                Logger.Log($"Enable {behaviour.GetType().Name} for {buildTarget} platform", behaviour.gameObject);
                behaviour.enabled = true;
            }
        }

        private bool IsDecendant(GameObject decendant, GameObject root)
        {
            if (decendant == null)
            {
                return false;
            }
            if (root == null)
            {
                return false;
            }
            if (decendant == root)
            {
                return true;
            }
            var parent = decendant.transform.parent;
            if (parent == null)
            {
                return false;
            }
            return IsDecendant(parent.gameObject, root);
        }
    }
}
