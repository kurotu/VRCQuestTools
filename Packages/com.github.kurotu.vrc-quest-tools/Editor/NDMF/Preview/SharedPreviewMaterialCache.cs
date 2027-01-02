// <copyright file="SharedPreviewMaterialCache.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.VRChat;
using KRT.VRCQuestTools.Utils;
using UnityEditor;
using UnityEngine;

#pragma warning disable SA1414 // tuple element names

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Shared cache of preview materials for NDMF conversions.
    /// Holds converted materials keyed by build target + conversion settings + material content key.
    /// Uses reference counting so multiple requesters can share converted materials; callers must release the
    /// returned <see cref="SharedMaterialMapLease"/> to decrement reference counts and allow cleanup.
    /// </summary>
    internal static class SharedPreviewMaterialCache
    {
        private static readonly object SyncRoot = new();
        private static readonly Dictionary<string, CacheEntry> Entries = new();

        /// <summary>
        /// Registers <see cref="ReplaceTextureReferences"/> with <see cref="PreviewTextureCompressionQueue"/> so
        /// it can swap a progressive preview placeholder texture for its background-compressed replacement once
        /// compression finishes. Registration happens here (rather than the queue referencing this class
        /// directly) because <see cref="PreviewTextureCompressionQueue"/> lives in the main VRCQuestTools-Editor
        /// assembly, which is compiled unconditionally (even without NDMF installed) and therefore cannot
        /// reference this NDMF-gated assembly; this assembly, which does reference the main one, registers the
        /// callback instead. Runs on every domain reload (including the one after NDMF is first installed into a
        /// project), so the registration is never stale.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void RegisterWithPreviewTextureCompressionQueue()
        {
            PreviewTextureCompressionQueue.RegisterMaterialTextureReplacer(ReplaceTextureReferences);
        }

        /// <summary>
        /// Acquire a lease for converted preview materials corresponding to <paramref name="settingsMap"/>.
        /// Existing cached conversions are reused (reference count incremented). For entries not yet cached,
        /// <paramref name="convertFunc"/> is invoked to perform a batch conversion. The returned <see cref="SharedMaterialMapLease"/>
        /// must be released to decrement reference counts and allow cleanup.
        /// </summary>
        /// <param name="settingsMap">Map from source <see cref="Material"/> to conversion settings.</param>
        /// <param name="convertFunc">Delegate that performs batch material conversion and returns a mapping from source material to converted material.</param>
        /// <param name="explicitlyConfiguredMaterials">
        /// Materials with an explicit per-material setting, or null. They can be converted differently from others even
        /// with equal settings (e.g. invisible materials), so they do not share the results.
        /// </param>
        /// <returns>A <see cref="SharedMaterialMapLease"/> containing the <see cref="MaterialMap"/> and mechanisms to release the lease.</returns>
        internal static SharedMaterialMapLease Acquire(Dictionary<Material, IMaterialConvertSettings> settingsMap, System.Func<Dictionary<Material, IMaterialConvertSettings>, Dictionary<Material, Material>> convertFunc, HashSet<Material> explicitlyConfiguredMaterials = null)
        {
            var groupedOriginalMaterials = new Dictionary<string, List<Material>>();
            var representativeMaterials = new Dictionary<string, (Material Material, IMaterialConvertSettings Settings)>();
            foreach (var (material, settings) in settingsMap)
            {
                if (!AvatarConverter.RequiresConversion(material, settings))
                {
                    continue;
                }

                var key = CreateKey(material, settings, explicitlyConfiguredMaterials != null && explicitlyConfiguredMaterials.Contains(material));
                if (!groupedOriginalMaterials.TryGetValue(key, out var groupedMaterials))
                {
                    groupedMaterials = new List<Material>();
                    groupedOriginalMaterials[key] = groupedMaterials;
                }
                groupedMaterials.Add(material);
                if (!representativeMaterials.ContainsKey(key))
                {
                    representativeMaterials[key] = (material, settings);
                }
            }

            var materialMap = new Dictionary<Material, Material>();
            var acquiredEntries = new Dictionary<string, CacheEntry>();
            var materialsToConvert = new Dictionary<Material, IMaterialConvertSettings>();
            var keyByRepresentative = new Dictionary<Material, string>();

            lock (SyncRoot)
            {
                foreach (var (key, value) in representativeMaterials)
                {
                    if (TryGetAliveEntry(key, out var cachedEntry))
                    {
                        cachedEntry.ReferenceCount++;
                        acquiredEntries[key] = cachedEntry;
                        var srcNames = string.Join(", ", groupedOriginalMaterials[key].Select(m => m != null ? $"{m.name} (id:{ObjectIdentity.GetId(m)})" : "<null>"));
                        var convertedIdStr = cachedEntry.Material != null ? ObjectIdentity.GetId(cachedEntry.Material).ToString() : "<null>";
                        Logger.LogDebug($"Reusing cached preview material for {groupedOriginalMaterials[key].Count} source material(s): {srcNames}. Converted: {(cachedEntry.Material != null ? cachedEntry.Material.name : "<null>")} (id:{convertedIdStr}).");
                        foreach (var original in groupedOriginalMaterials[key])
                        {
                            materialMap[original] = cachedEntry.Material;
                        }

                        continue;
                    }

                    materialsToConvert[value.Material] = value.Settings;
                    keyByRepresentative[value.Material] = key;
                }
            }

            var generatedMaterialsToDestroy = new List<(Material Material, HashSet<Texture> SourceTextures)>();
            try
            {
                if (materialsToConvert.Count > 0)
                {
                    var convertedMaterials = convertFunc(materialsToConvert);
                    lock (SyncRoot)
                    {
                        foreach (var (representativeMaterial, _) in materialsToConvert)
                        {
                            var key = keyByRepresentative[representativeMaterial];
                            if (TryGetAliveEntry(key, out var existingEntry))
                            {
                                existingEntry.ReferenceCount++;
                                acquiredEntries[key] = existingEntry;
                                var srcNames = string.Join(", ", groupedOriginalMaterials[key].Select(m => m != null ? $"{m.name} (id:{ObjectIdentity.GetId(m)})" : "<null>"));
                                var existingConvertedIdStr = existingEntry.Material != null ? ObjectIdentity.GetId(existingEntry.Material).ToString() : "<null>";
                                Logger.LogDebug($"Reusing cached preview material after conversion merge for {groupedOriginalMaterials[key].Count} source material(s): {srcNames}. Converted: {(existingEntry.Material != null ? existingEntry.Material.name : "<null>")} (id:{existingConvertedIdStr}).");
                                foreach (var original in groupedOriginalMaterials[key])
                                {
                                    materialMap[original] = existingEntry.Material;
                                }

                                if (convertedMaterials.TryGetValue(representativeMaterial, out var generatedMaterial) && generatedMaterial != null && generatedMaterial != existingEntry.Material)
                                {
                                    generatedMaterialsToDestroy.Add((generatedMaterial, CollectTextures(representativeMaterial)));
                                }

                                continue;
                            }

                            if (!convertedMaterials.TryGetValue(representativeMaterial, out var convertedMaterial) || convertedMaterial == null)
                            {
                                continue;
                            }

                            var entry = new CacheEntry(convertedMaterial, CollectTextures(representativeMaterial));
                            Entries[key] = entry;
                            acquiredEntries[key] = entry;
                            foreach (var original in groupedOriginalMaterials[key])
                            {
                                materialMap[original] = convertedMaterial;
                            }
                        }
                    }
                }
            }
            catch
            {
                Release(acquiredEntries);
                throw;
            }
            finally
            {
                foreach (var (material, sourceTextures) in generatedMaterialsToDestroy)
                {
                    DestroyConvertedMaterial(material, sourceTextures);
                }
            }

            return new SharedMaterialMapLease(materialMap, acquiredEntries);
        }

        /// <summary>
        /// Release previously acquired cache entries.
        /// Decrements the reference count of the actual entries acquired by a lease, even if a destroyed entry
        /// has since been replaced under the same key. Entries with zero references are removed and destroyed.
        /// This method is idempotent for a given dictionary of acquired entries.
        /// </summary>
        /// <param name="acquiredEntries">Cache entries acquired from <see cref="Acquire"/>, indexed by key.</param>
        internal static void Release(Dictionary<string, CacheEntry> acquiredEntries)
        {
            if (acquiredEntries.Count == 0)
            {
                return;
            }

            var entriesToDestroy = new List<CacheEntry>();
            lock (SyncRoot)
            {
                foreach (var (key, entry) in acquiredEntries)
                {
                    entry.ReferenceCount--;
                    if (entry.ReferenceCount <= 0)
                    {
                        // An old preview generation may release its lease after a scene reload has destroyed
                        // its material and Acquire has installed a new entry under the same content key.
                        // Only remove the entry this lease actually owns; never release its replacement.
                        if (Entries.TryGetValue(key, out var currentEntry) && ReferenceEquals(currentEntry, entry))
                        {
                            Entries.Remove(key);
                        }
                        entriesToDestroy.Add(entry);
                        var materialName = entry.Material != null ? entry.Material.name : "<null>";
                        var materialId = entry.Material != null ? ObjectIdentity.GetId(entry.Material).ToString() : "<null>";
                        Logger.LogDebug($"Cache entry released for converted material: {materialName} (id:{materialId}). Reference count reached zero; scheduled for destruction.");
                    }
                }
            }

            foreach (var entry in entriesToDestroy)
            {
                var material = entry.Material;
                var matName = material != null ? material.name : "<null>";
                var matId = material != null ? ObjectIdentity.GetId(material).ToString() : "<null>";
                var assetPath = material != null ? AssetDatabase.GetAssetPath(material) : string.Empty;
                Logger.LogDebug($"Destroying converted material: {matName} (id:{matId}). AssetPath: {assetPath}");
                DestroyConvertedMaterial(material, entry.SourceTextures);
                Logger.LogDebug($"Destroyed cached converted material: {matName} (id:{matId})");
            }

            acquiredEntries.Clear();
        }

        /// <summary>
        /// Replaces every texture property equal to <paramref name="from"/>, across every cached converted
        /// material's texture properties, with <paramref name="to"/>. Used by
        /// <see cref="PreviewTextureCompressionQueue"/> to swap a progressive preview placeholder (an
        /// uncompressed texture shown immediately) for its background-compressed replacement once compression
        /// finishes, without regenerating the converted material or losing any of its other state.
        /// </summary>
        /// <param name="from">Texture instance to look for and replace.</param>
        /// <param name="to">Replacement texture instance.</param>
        /// <returns>The number of texture properties (across every cached material) that were replaced. Zero
        /// means no cached material currently references <paramref name="from"/> -- e.g. every lease referencing
        /// it was already released -- so the caller has nothing left to update.</returns>
        internal static int ReplaceTextureReferences(Texture from, Texture to)
        {
            var count = 0;
            lock (SyncRoot)
            {
                foreach (var e in Entries.Values)
                {
                    var m = e.Material;
                    if (m == null)
                    {
                        continue;
                    }

                    foreach (var prop in m.GetTexturePropertyNames())
                    {
                        if (m.GetTexture(prop) == from)
                        {
                            m.SetTexture(prop, to);
                            count++;
                        }
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// Try to retrieve a live cache entry for the specified key.
        /// Removes and returns false if the entry exists but the converted material has been garbage-collected or destroyed.
        /// </summary>
        /// <param name="key">Cache key.</param>
        /// <param name="entry">Out parameter for the cache entry when found and alive.</param>
        /// <returns>True when a live entry is found; otherwise false.</returns>
        private static bool TryGetAliveEntry(string key, out CacheEntry entry)
        {
            if (!Entries.TryGetValue(key, out entry))
            {
                return false;
            }

            if (entry.Material == null)
            {
                Entries.Remove(key);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Create a unique cache key for the given material and conversion settings.
        /// The key encodes the active build target, a settings-derived key, and a content-derived key for the material.
        /// </summary>
        private static string CreateKey(Material material, IMaterialConvertSettings settings, bool isExplicitlyConfigured)
        {
            return $"{EditorUserBuildSettings.activeBuildTarget}_{isExplicitlyConfigured}_{GetSettingsCacheKey(settings)}_{CacheUtility.GetContentCacheKey(material)}";
        }

        /// <summary>
        /// Compute a cache key for the given material conversion settings.
        /// Special-cases <see cref="MaterialReplaceSettings"/> to include the replacement material identity when present.
        /// </summary>
        private static string GetSettingsCacheKey(IMaterialConvertSettings settings)
        {
            if (settings is MaterialReplaceSettings replaceSettings)
            {
                if (replaceSettings.material == null)
                {
                    return $"{nameof(MaterialReplaceSettings)}_null";
                }

                return $"{nameof(MaterialReplaceSettings)}_{ObjectIdentity.GetId(replaceSettings.material)}_{CacheUtility.GetContentCacheKey(replaceSettings.material)}";
            }

            return $"{settings.GetType().FullName}_{settings.GetCacheKey()}";
        }

        /// <summary>
        /// Collects the textures of a source material, which a conversion may assign to its output as they are.
        /// </summary>
        private static HashSet<Texture> CollectTextures(Material material)
        {
            var textures = new HashSet<Texture>();
            if (material == null)
            {
                return textures;
            }

            foreach (var propertyName in material.GetTexturePropertyNames())
            {
                var texture = material.GetTexture(propertyName);
                if (texture != null)
                {
                    textures.Add(texture);
                }
            }
            return textures;
        }

        /// <summary>
        /// Destroy an in-memory converted material and its non-asset textures.
        /// Only destroys objects that are not referenced by assets on disk (AssetDatabase.GetAssetPath returns empty).
        /// Textures of the source material are borrowed, not owned: conversion without texture generation assigns them
        /// as they are, and they may be generated by other tools, so they are never destroyed here.
        /// </summary>
        private static void DestroyConvertedMaterial(Material material, ICollection<Texture> sourceTextures)
        {
            if (material == null)
            {
                return;
            }

            bool IsTextureReferencedInCache(Texture texture)
            {
                lock (SyncRoot)
                {
                    foreach (var e in Entries.Values)
                    {
                        var m = e.Material;
                        if (m == null)
                        {
                            continue;
                        }
                        foreach (var prop in m.GetTexturePropertyNames())
                        {
                            if (m.GetTexture(prop) == texture)
                            {
                                return true;
                            }
                        }
                    }
                }
                return false;
            }

            var destroyedTextures = new HashSet<Texture>();
            foreach (var propertyName in material.GetTexturePropertyNames())
            {
                var texture = material.GetTexture(propertyName);
                if (texture == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(texture)) || destroyedTextures.Contains(texture))
                {
                    continue;
                }

                if (sourceTextures.Contains(texture) || IsTextureReferencedInCache(texture))
                {
                    continue;
                }

                destroyedTextures.Add(texture);
                Object.DestroyImmediate(texture);
            }

            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material)))
            {
                Object.DestroyImmediate(material);
            }
        }

        /// <summary>
        /// Internal cache entry storing converted material and its reference count.
        /// </summary>
        internal class CacheEntry
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="CacheEntry"/> class.
            /// Reference count starts at 1 for a newly created entry.
            /// </summary>
            /// <param name="material">Converted material instance.</param>
            /// <param name="sourceTextures">Textures of the source material, which the cache does not own.</param>
            public CacheEntry(Material material, HashSet<Texture> sourceTextures)
            {
                Material = material;
                SourceTextures = sourceTextures;
                ReferenceCount = 1;
            }

            /// <summary>
            /// Gets the converted (shared) material instance.
            /// </summary>
            public Material Material { get; private set; }

            /// <summary>
            /// Gets the textures of the source material at conversion time, which must not be destroyed with the
            /// converted material.
            /// </summary>
            public HashSet<Texture> SourceTextures { get; private set; }

            /// <summary>
            /// Gets or sets the number of active leases holding this converted material.
            /// </summary>
            public int ReferenceCount { get; set; }
        }
    }
}
