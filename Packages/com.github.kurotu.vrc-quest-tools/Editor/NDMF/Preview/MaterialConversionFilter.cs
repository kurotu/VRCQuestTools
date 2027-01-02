// <copyright file="MaterialConversionFilter.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Models.VRChat;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf.preview;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

#pragma warning disable SA1414 // tuple element names
#pragma warning disable SA1648 // inherit documentation

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// NDMF Preview filter for <see cref="IMaterialConversionComponent"/> such as <see cref="AvatarConverterSettings"/> and <see cref="MaterialConversionSettings"/>.
    /// </summary>
    internal class MaterialConversionFilter : IRenderFilter
    {
        private static readonly TogglablePreviewNode PreviewNode = TogglablePreviewNode.Create(() => "Material Conversion", "vrc-quest-tools/MaterialConversionPreview", true);

        private readonly AvatarConverterNdmfPhase phase;

        /// <summary>
        /// Initializes a new instance of the <see cref="MaterialConversionFilter"/> class.
        /// </summary>
        /// <param name="phase">Processing phase for material conversion.</param>
        public MaterialConversionFilter(AvatarConverterNdmfPhase phase)
        {
            this.phase = phase;
        }

        /// <inheritdoc/>
        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes()
        {
            // Show the single preview node for all phases.
            if (phase == AvatarConverterNdmfPhase.Optimizing)
            {
                yield return PreviewNode;
            }
        }

        /// <inheritdoc/>
        public bool IsEnabled(ComputeContext context)
        {
            return context.Observe(PreviewNode.IsEnabled);
        }

        /// <inheritdoc/>
        public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context)
        {
            Logger.LogDebug("Getting target groups");

            // Observed lookup: GetAvatarRoots() is backed by a PropCache whose SequenceEqual comparer stops
            // propagation when the root list is unchanged, so a plain GetComponents here would never see a
            // conversion component added to (or removed from) an existing root. context.GetComponents registers
            // a component-list monitor on each root instead.
            var rootConversions = context.GetAvatarRoots()
                .Select(root => FindPreviewSource(context, root))
                .Where(component =>
                {
                    if (component == null)
                    {
                        return false;
                    }
                    if (AvatarConverterPassUtility.ResolveAvatarConverterNdmfPhase(component.gameObject) != phase)
                    {
                        return false;
                    }

                    // Filter out avatars with preview disabled
                    if (component is IMaterialConversionComponent)
                    {
                        var previewEnabled = context.Observe(component, c => (c as IMaterialConversionComponent).EnableMaterialPreview || (c as IMaterialConversionComponent).ForceMaterialPreview);
                        return previewEnabled;
                    }
                    return true;
                })
                .ToArray();

            foreach (var rootConversion in rootConversions)
            {
                context.Observe(rootConversion, c => AvatarConverterPassUtility.ResolveAvatarConverterNdmfPhase(c.gameObject));
            }

            // Attach the primary component as group data (explicit type argument: RenderGroup data equality is
            // typed, and GetData<Component>() in Instantiate throws unless the same T was used). When the primary
            // component's identity changes while the renderer set stays equal (e.g. an AvatarConverterSettings is
            // added next to an existing MaterialConversionSettings), the groups compare unequal and NDMF discards
            // the prior node instead of silently reusing it with the stale settings.
            return rootConversions
                .Select(component => (component, renderers: context.GetComponentsInChildren<Renderer>(component.gameObject, true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer)))
                .Where(pair => pair.renderers.Any())
                .Select(pair => RenderGroup.For(pair.renderers).WithData<Component>(pair.component))
                .ToImmutableList();
        }

        /// <inheritdoc/>
        public Task<IRenderFilterNode> Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context)
        {
            var avatarRoot = context.GetAvatarRoot(group.Renderers[0].gameObject);
            Logger.LogDebug($"Instantiating material conversion filter for {avatarRoot}", avatarRoot);

            // The primary conversion component was resolved by GetTargetGroups and attached as group data. It is the
            // Transform of the avatar root when the avatar has no primary component.
            // Guard against it being destroyed between GetTargetGroups and Instantiate: NDMF's NodeController
            // does not null-check Instantiate's result, so return a no-op node instead.
            var source = group.GetData<Component>();
            if (source == null)
            {
                return Task.FromResult<IRenderFilterNode>(new MaterialConversionFilterNode(new Dictionary<Material, Material>(), false, null));
            }

            var settings = source as IMaterialConversionComponent;
            var settingsGameObject = source.gameObject;
            var forcePreview = ObserveForceMaterialPreview(context, source);

            // NdmfHelper.ResolveBuildTarget reads PlatformTargetSettings without ComputeContext, so observe it
            // here. context.GetComponent registers a component-list monitor, so a PlatformTargetSettings added
            // later is caught as well. Kept in a local so the node can re-observe it in Refresh.
            var targetSettings = context.GetComponent<PlatformTargetSettings>(settingsGameObject);
            if (targetSettings != null)
            {
                context.Observe(targetSettings);
            }

            if (AvatarConverterPassUtility.ResolveAvatarConverterNdmfPhase(avatarRoot) != phase)
            {
                // If the phase does not match, we do not process this filter.
                return Task.FromResult<IRenderFilterNode>(new MaterialConversionFilterNode(new Dictionary<Material, Material>(), false, null));
            }

            var isTargetMobile = NdmfHelper.ResolveBuildTarget(avatarRoot) == Models.BuildTarget.Android;
            if (!isTargetMobile && !forcePreview)
            {
                // If the target is not mobile and preview is not forced, we do not process this filter.
                return Task.FromResult<IRenderFilterNode>(new MaterialConversionFilterNode(new Dictionary<Material, Material>(), false, null));
            }

            ObserveConversionSettings(context, settingsGameObject);

            var removeExtraMaterialSlots = settings != null && settings.RemoveExtraMaterialSlots;
            HashSet<Material> avatarMaterials = new();
            foreach (var (original, proxy) in proxyPairs)
            {
                // The renderers themselves are intentionally not observed: NDMF's ProxyObjectController already
                // monitors each original renderer, its materials and its mesh, and any change it reports arrives
                // as non-zero updatedAspects in Refresh (a sharedMaterials array change arrives as Material,
                // which is never reusable, so the node rebuilds and re-reads the arrays).
                var slots = removeExtraMaterialSlots
                    ? RendererUtility.GetSharedMeshSubMeshCount(original)
                    : original.sharedMaterials.Length;
                foreach (var m in original.sharedMaterials.Take(slots).Where(m => m != null))
                {
                    avatarMaterials.Add(m);
                    context.Observe(m);
                }
                foreach (var m in proxy.sharedMaterials.Take(slots).Where(m => m != null))
                {
                    avatarMaterials.Add(m);
                    context.Observe(m);
                }
            }

            try
            {
                var converter = new AvatarConverter(new MaterialWrapperBuilder());

                // Unset settings are skipped as in the build, which reports them as errors in addition.
                // Track reference changes: when an upstream filter (e.g. another plugin) already replaced a material and
                // registered it in the ObjectRegistry, the convert settings are keyed by the original material. Resolve
                // the replaced material back to its original to apply the same settings (mirrors the build-time
                // AvatarConverterPassUtility.TrackObjectRegistryForMaterialConversion/Swaps). Components are not mutated.
                var settingsMap = converter.CreateMaterialConvertSettingsMap(
                    avatarRoot,
                    avatarMaterials.ToArray(),
                    onUnsetSetting: _ => { },
                    getOriginalMaterial: MaterialOriginTracker.GetOriginalMaterial);

                // forEditorPreview: true re-uploads freshly generated normal maps so they render in the editor preview.
                var materialLease = SharedPreviewMaterialCache.Acquire(
                    settingsMap,
                    m => converter.ConvertMaterialsForMobile(m, false, string.Empty, null, forEditorPreview: true, avatarRoot: avatarRoot),
                    AvatarConverter.GetExplicitlyConfiguredMaterials(avatarRoot, settingsMap));

                // Register replaced materials so the ObjectRegistry can trace converted materials back to originals,
                // matching build-pass behavior. Runs inside Instantiate where an ObjectRegistryScope is active.
                // SharedPreviewMaterialCache can map multiple source materials to the same converted instance, so we
                // group by converted material and register a single deterministic representative to keep tracing stable.
                foreach (var materialGroup in materialLease.MaterialMap.GroupBy(kv => kv.Value))
                {
                    var converted = materialGroup.Key;

                    // Skip asset-backed converted materials such as MaterialReplaceSettings replacements.
                    // Build registers only in-memory converted materials. See AvatarConverterPassUtility.
                    if (converted == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(converted)))
                    {
                        continue;
                    }

                    var original = materialGroup.Select(kv => kv.Key)
                        .Where(m => m != null)
                        .OrderBy(m => ObjectIdentity.GetId(m))
                        .FirstOrDefault();
                    NdmfObjectRegistry.TryRegisterReplacedObjectToActiveRegistry(original, converted);
                }

                return Task.FromResult<IRenderFilterNode>(new MaterialConversionFilterNode(
                    materialLease.MaterialMap,
                    removeExtraMaterialSlots,
                    materialLease,
                    source,
                    settingsGameObject,
                    avatarMaterials.ToArray(),
                    context));
            }
            catch (System.Exception e)
            {
                // Log the exception and skip preview for this group instead of letting it propagate to NDMF,
                // which would otherwise retry conversion indefinitely and destabilize the whole preview.
                Logger.LogException(e, avatarRoot);
                return Task.FromResult<IRenderFilterNode>(new MaterialConversionFilterNode(new Dictionary<Material, Material>(), false, null));
            }
        }

        /// <summary>
        /// Finds the component which represents the avatar's material conversion.
        /// </summary>
        /// <returns>
        /// The primary component. When there is none, the Transform of the avatar root if the avatar has components
        /// whose settings the build applies without a primary component, or null.
        /// </returns>
        private static Component FindPreviewSource(ComputeContext context, GameObject avatarRoot)
        {
            var primary = context.GetComponents<IMaterialConversionComponent>(avatarRoot).FirstOrDefault(c => c.IsPrimaryRoot);
            if (primary != null)
            {
                return (Component)primary;
            }

            var isConverted = context.GetComponent<VRCAvatarDescriptor>(avatarRoot) != null
                && (context.GetComponentsInChildren<MaterialConversionSettings>(avatarRoot, true).Length > 0
                    || context.GetComponentsInChildren<MaterialSwap>(avatarRoot, true).Length > 0);
            return isConverted ? avatarRoot.transform : null;
        }

        /// <summary>
        /// Observes the temporary preview toggle. GetCacheKey deliberately excludes it, so it needs its own observation.
        /// Extractor-based observations are re-evaluated every frame by NDMF's PropertyMonitor, which is what makes the
        /// non-serialized inspector toggle take effect.
        /// </summary>
        private static bool ObserveForceMaterialPreview(ComputeContext context, Component source)
        {
            if (source is IMaterialConversionComponent)
            {
                return context.Observe(source, c => (c as IMaterialConversionComponent).ForceMaterialPreview);
            }

            // Without a primary component, the toggle of any component turns on the preview.
            var forced = false;
            foreach (var settings in context.GetComponentsInChildren<MaterialConversionSettings>(source.gameObject, true))
            {
                forced |= context.Observe(settings, c => c.ForceMaterialPreview);
            }
            return forced;
        }

        /// <summary>
        /// Observes every component which <see cref="AvatarConverter.CreateMaterialConvertSettingsMap(GameObject, Material[], System.Action{System.Exception}, System.Func{Material, Material})"/>
        /// reads, not only the primary one: MaterialConversionSettings and MaterialSwap work anywhere in the avatar.
        /// </summary>
        /// <param name="context">Context to invalidate when the settings change.</param>
        /// <param name="avatarRoot">Avatar root object.</param>
        private static void ObserveConversionSettings(ComputeContext context, GameObject avatarRoot)
        {
            var converterSettings = context.GetComponent<AvatarConverterSettings>(avatarRoot);
            if (converterSettings != null)
            {
                context.Observe(converterSettings, c => GetObservationKey(c));
            }

            foreach (var conversionSettings in context.GetComponentsInChildren<MaterialConversionSettings>(avatarRoot, true))
            {
                context.Observe(conversionSettings, c => GetObservationKey(c));
            }

            foreach (var swap in context.GetComponentsInChildren<MaterialSwap>(avatarRoot, true))
            {
                context.Observe(swap, c => GetObservationKey(c));
            }
        }

        private static string GetObservationKey(IMaterialConversionComponent component)
        {
            // GetCacheKey identifies target materials by content, so it stays the same when the target is changed to
            // a material with equal content. Add their identities.
            var targets = (component.AdditionalMaterialConvertSettings ?? new AdditionalMaterialConvertSettings[0])
                .Select(s => GetMaterialKey(s?.targetMaterial));
            return $"{component.GetCacheKey()}_{component.RemoveExtraMaterialSlots}_{string.Join("_", targets)}";
        }

        private static string GetObservationKey(MaterialSwap swap)
        {
            // The shader decides whether the replacement is allowed. Other content needs no key because the
            // replacement asset itself is displayed.
            return string.Join("_", swap.materialMappings.Select(m =>
                $"{GetMaterialKey(m.originalMaterial)}_{GetMaterialKey(m.replacementMaterial)}_{(m.replacementMaterial != null ? m.replacementMaterial.shader.name : "null")}"));
        }

        private static string GetMaterialKey(Material material)
        {
            return material != null ? ObjectIdentity.GetId(material).ToString() : "null";
        }

        private class MaterialConversionFilterNode : IRenderFilterNode
        {
            private readonly Dictionary<Material, Material> materialMap;
            private readonly bool removeExtraMaterialSlots;
            private readonly SharedMaterialMapLease materialLease;
            private readonly Component settingsComponent;
            private readonly GameObject settingsGameObject;
            private readonly Material[] observedMaterials;
            private readonly ComputeContext materialContext;
            private bool disposedValue;

            public MaterialConversionFilterNode(
                Dictionary<Material, Material> materialMap,
                bool removeExtraMaterialSlots,
                SharedMaterialMapLease materialLease,
                Component settingsComponent = null,
                GameObject settingsGameObject = null,
                Material[] observedMaterials = null,
                ComputeContext context = null)
            {
                this.materialMap = materialMap;
                this.removeExtraMaterialSlots = removeExtraMaterialSlots;
                this.materialLease = materialLease;
                this.settingsComponent = settingsComponent;
                this.settingsGameObject = settingsGameObject;
                this.observedMaterials = observedMaterials;
                if (materialLease != null)
                {
                    // A reused node can belong to overlapping pipeline generations. One material-lifetime
                    // context invalidates every generation without retaining their contexts strongly.
                    materialContext = new ComputeContext("VRCQuestTools converted preview materials");
                    if (context != null)
                    {
                        materialContext.Invalidates(context);
                    }
                }
            }

            public RenderAspects WhatChanged => RenderAspects.Material;

            /// <summary>
            /// Gets the set of upstream changes this node's output survives, as a <see cref="RenderAspects"/>
            /// flag set. Material and Texture are never in it: they change the very things the material map is
            /// keyed by and built from. Blendshape and bone updates always are, since they cannot affect which
            /// material a renderer slot uses.
            /// </summary>
            /// <remarks>
            /// Mesh depends on <see cref="removeExtraMaterialSlots"/>, which is what decides how
            /// <see cref="OnFrame"/> counts slots. With it off, the count is <c>proxy.sharedMaterials.Length</c>,
            /// which no mesh change can move, so the conversion stays valid. With it on, the count is the
            /// submesh count: an upstream node that raises it makes <see cref="OnFrame"/> reach a slot that was
            /// an extra slot when <see cref="Instantiate"/> ran, and the material sitting there was therefore
            /// never collected or converted -- it would render unconverted. Rebuilding in that case is the only
            /// way to pick it up, and renderers carrying extra material slots are common enough in real avatars
            /// to be worth the rebuild.
            /// </remarks>
            private RenderAspects ReusableAspects => removeExtraMaterialSlots
                ? RenderAspects.Shapes
                : RenderAspects.Shapes | RenderAspects.Mesh;

            /// <summary>
            /// Lets the preview pipeline carry this node over to a new generation instead of running
            /// <see cref="Instantiate"/> -- and therefore the whole material conversion -- again. Without this,
            /// NDMF's default implementation returns null and every upstream change, however unrelated, forces a
            /// full re-conversion of the avatar.
            /// </summary>
            /// <remarks>
            /// Returning <c>this</c> is safe for the shared converted materials: NDMF increments its own
            /// reference count on the reused node (NodeController.Refresh) and only disposes it once both the old
            /// and the new generation are gone, which is exactly the lifetime <see cref="SharedMaterialMapLease"/>
            /// needs. The observations, however, are not carried over: the NodeController built around a reused
            /// node takes the *new* ComputeContext passed in here, so everything <see cref="Instantiate"/>
            /// observed has to be observed again on it. Miss one and this node is never invalidated again --
            /// editing the avatar's convert settings would silently stop updating the preview. The renderers are
            /// intentionally not observed (neither here nor in <see cref="Instantiate"/>): NDMF's
            /// ProxyObjectController already monitors each original renderer, its materials and its mesh, and any
            /// change it reports arrives as non-zero <paramref name="updatedAspects"/>.
            /// </remarks>
            public Task<IRenderFilterNode> Refresh(IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context, RenderAspects updatedAspects)
            {
                // updatedAspects == 0 means this node's own ComputeContext was invalidated -- the convert
                // settings or one of the source materials changed -- so the conversion has to be redone.
                // A node without a lease is one of the no-op nodes Instantiate returns early (wrong phase,
                // non-mobile target, or a conversion that threw); rebuilding those is cheap and re-evaluates
                // the condition that made them no-ops in the first place.
                if (disposedValue || materialLease == null || materialMap.Values.Any(m => m == null) || updatedAspects == 0 || (updatedAspects & ~ReusableAspects) != 0)
                {
                    return Task.FromResult<IRenderFilterNode>(null);
                }

                // Re-register every observation Instantiate made, onto the new context. See the remarks above.
                if (settingsComponent != null)
                {
                    ObserveForceMaterialPreview(context, settingsComponent);
                }
                if (settingsGameObject != null)
                {
                    ObserveConversionSettings(context, settingsGameObject);
                    var platformSettings = context.GetComponent<PlatformTargetSettings>(settingsGameObject);
                    if (platformSettings != null)
                    {
                        context.Observe(platformSettings);
                    }
                }
                if (observedMaterials != null)
                {
                    foreach (var m in observedMaterials)
                    {
                        if (m != null)
                        {
                            context.Observe(m);
                        }
                    }
                }

                materialContext.Invalidates(context);
                return Task.FromResult<IRenderFilterNode>(this);
            }

            public void OnFrameGroup()
            {
                // Scene reloads can destroy native materials without an Undo event. NDMF can also reuse a
                // node without calling Refresh, so detect lost outputs here and request a fresh conversion.
                if (materialMap.Values.Any(m => m == null))
                {
                    materialContext?.Invalidate();
                }
            }

            public void OnFrame(Renderer original, Renderer proxy)
            {
                if (materialMap.Count == 0)
                {
                    return;
                }
                var slots = removeExtraMaterialSlots ? RendererUtility.GetSharedMeshSubMeshCount(proxy) : proxy.sharedMaterials.Length;
                proxy.sharedMaterials = proxy.sharedMaterials.Take(slots).Select(m => m != null && materialMap.TryGetValue(m, out var converted) && converted != null ? converted : m).ToArray();
            }

            public void Dispose()
            {
                Dispose(disposing: true);
                System.GC.SuppressFinalize(this);
            }

            protected virtual void Dispose(bool disposing)
            {
                if (!disposedValue)
                {
                    materialContext?.Invalidate();
                    if (materialLease != null)
                    {
                        materialLease.Release();
                    }
                    else
                    {
                        foreach (var material in materialMap.Values)
                        {
                            if (material != null)
                            {
                                // destroy all on-memory objects here.
                                foreach (var prop in material.GetTexturePropertyNames())
                                {
                                    var texture = material.GetTexture(prop);
                                    if (texture != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(texture)))
                                    {
                                        Object.DestroyImmediate(texture);
                                    }
                                }
                                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material)))
                                {
                                    Object.DestroyImmediate(material);
                                }
                            }
                        }
                        materialMap.Clear();
                    }

                    disposedValue = true;
                }
            }
        }
    }
}
