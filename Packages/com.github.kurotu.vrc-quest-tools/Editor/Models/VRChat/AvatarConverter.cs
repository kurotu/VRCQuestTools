// <copyright file="AvatarConverter.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Importers;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Core;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC_AvatarDescriptor = VRC.SDKBase.VRC_AvatarDescriptor;

namespace KRT.VRCQuestTools.Models.VRChat
{
    /// <summary>
    /// Avatar converter for Quest.
    /// </summary>
    internal class AvatarConverter
    {
        /// <summary>
        /// MaterialWrapperBuilder to use.
        /// </summary>
        internal readonly MaterialWrapperBuilder MaterialWrapperBuilder;

        /// <summary>
        /// Cache for shared black texture to avoid duplication.
        /// Key format: "saveAsFile_texturesPath".
        /// </summary>
        private readonly Dictionary<string, Texture2D> sharedBlackTextureCache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Initializes a new instance of the <see cref="AvatarConverter"/> class.
        /// </summary>
        /// <param name="materialWrapperBuilder">MaterialWrapperBuilder to use.</param>
        internal AvatarConverter(MaterialWrapperBuilder materialWrapperBuilder)
        {
            MaterialWrapperBuilder = materialWrapperBuilder;
        }

#pragma warning disable SA1600 // Elements should be documented
        internal delegate void TextureProgressCallback(int total, int index, Material original, Material converted);

        internal delegate void AnimationClipProgressCallback(int total, int index, AnimationClip original, AnimationClip converted);

        internal delegate void RuntimeAnimatorProgressCallback(int total, int index, RuntimeAnimatorController original, RuntimeAnimatorController converted);
#pragma warning restore SA1600 // Elements should be documented

        /// <summary>
        /// V2 of ConvertForQuest.
        /// </summary>
        /// <param name="avatarConverterSettings">Avatar converter settings component.</param>
        /// <param name="remover">ComponentRemover object.</param>
        /// <param name="saveAssetsAsFile">Whether to save assets as file.</param>
        /// <param name="assetsDirectory">Root directory to save assets.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        /// <returns>Converted avatar.</returns>
        internal VRChatAvatar ConvertForQuest(AvatarConverterSettings avatarConverterSettings, ComponentRemover remover, bool saveAssetsAsFile, string assetsDirectory, ProgressCallback progressCallback)
        {
            // Duplicate the original gameobject by keeping instantiated prefabs.
            // https://forum.unity.com/threads/solved-duplicate-prefab-issue.778553/#post-7562128
            Selection.activeGameObject = avatarConverterSettings.AvatarDescriptor.gameObject;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            var questAvatarObject = Selection.activeGameObject;
            questAvatarObject.name = avatarConverterSettings.gameObject.name + " (Mobile)";

            var questAvatar = new VRChatAvatar(questAvatarObject.GetComponent<VRC_AvatarDescriptor>());
            PrepareConvertForQuestInPlace(questAvatar);
            ConvertForQuestInPlace(questAvatar, remover, saveAssetsAsFile, assetsDirectory, progressCallback);

            return questAvatar;
        }

        /// <summary>
        /// Prepare to convert the avatar for Quest in place.
        /// </summary>
        /// <param name="avatar">Avatar object to convert.</param>
        internal void PrepareConvertForQuestInPlace(VRChatAvatar avatar)
        {
            ApplyVirtualLens2Support(avatar.GameObject);
        }

        /// <summary>
        /// Prepare modular avatar components in place.
        /// </summary>
        /// <param name="avatar">Avatar object to convert.</param>
        internal void PrepareModularAvatarComponentsInPlace(VRChatAvatar avatar)
        {
            if (ModularAvatarUtility.IsModularAvatarImported())
            {
                ModularAvatarUtility.GetOrAddConvertConstraintsComponent(avatar.GameObject);
            }
        }

        /// <summary>
        /// Convert the avatar for Quest in place.
        /// </summary>
        /// <param name="avatar">Avatar object to convert.</param>
        /// <param name="remover">ComponentRemover object.</param>
        /// <param name="saveAssetsAsFile">Whether to save assets as file.</param>
        /// <param name="assetsDirectory">Root directory to save.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        /// <param name="onUnsetSetting">Called with the error of each per-material setting which is not filled in. When null, the error is thrown.</param>
        internal void ConvertForQuestInPlace(VRChatAvatar avatar, ComponentRemover remover, bool saveAssetsAsFile, string assetsDirectory, ProgressCallback progressCallback, Action<Exception> onUnsetSetting = null)
        {
            if (ModularAvatarUtility.IsLegacyVersion())
            {
                throw new LegacyPackageException(ModularAvatarUtility.PackageDisplayName, ModularAvatarUtility.RequiredVersion);
            }
            if (ModularAvatarUtility.IsBreakingVersion())
            {
                throw new BreakingPackageException(ModularAvatarUtility.PackageDisplayName, ModularAvatarUtility.BreakingVersion);
            }

            // Clear cache to ensure each avatar gets its own VQT_Shared_Black texture
            ClearSharedBlackTextureCache();

            var questAvatarObject = avatar.GameObject;
            questAvatarObject.SetActive(true);
            var converterSettings = questAvatarObject.GetComponent<AvatarConverterSettings>();

            // Remove extra material slots such as lilToon FakeShadow.
            var primaryRootConversion = ComponentUtility.GetPrimaryMaterialConversionComponent(questAvatarObject);
            if (primaryRootConversion != null && primaryRootConversion.RemoveExtraMaterialSlots)
            {
                RemoveExtraMaterialSlots(questAvatarObject);
            }

            // Convert materials and generate textures.
            var convertSettingsMap = CreateMaterialConvertSettingsMap(avatar.GameObject, avatar.Materials, onUnsetSetting);
            var convertedMaterials = ConvertMaterialsForMobile(convertSettingsMap, saveAssetsAsFile, assetsDirectory, progressCallback.onTextureProgress, forEditorPreview: false, avatarRoot: questAvatarObject, textureGenerated: progressCallback.onTextureGenerated);

            ApplyConvertedMaterials(questAvatarObject, convertedMaterials, saveAssetsAsFile, assetsDirectory, progressCallback);

            var explicitlyConfiguredMaterials = GetExplicitlyConfiguredMaterials(questAvatarObject, convertSettingsMap);
            var invisibleMaterials = convertedMaterials
                .Where(pair => IsConvertedToInvisible(pair.Key, convertSettingsMap[pair.Key], explicitlyConfiguredMaterials.Contains(pair.Key)))
                .Select(pair => pair.Value);
            RemoveInvisibleMaterialSlots(avatar, new HashSet<Material>(invisibleMaterials));

            if (converterSettings != null)
            {
                if (ModularAvatarUtility.IsModularAvatarImported() && saveAssetsAsFile && ModularAvatarUtility.HasConvertConstraintsComponent(questAvatarObject))
                {
                    remover.RemoveUnsupportedComponentsInChildren(questAvatarObject, true, false, new Type[] { typeof(UnityEngine.Animations.IConstraint) });
                }
                else
                {
                    remover.RemoveUnsupportedComponentsInChildren(questAvatarObject, true);
                }
                ModularAvatarUtility.RemoveUnsupportedComponents(questAvatarObject, true);

                if (saveAssetsAsFile && converterSettings.removeVertexColor)
                {
                    RemoveVertexColor(questAvatarObject, assetsDirectory);
                }

                ApplyVRCQuestToolsComponents(converterSettings, questAvatarObject, saveAssetsAsFile);

                if (saveAssetsAsFile)
                {
                    // In manual (non-NDMF) conversion, apply platform-specific GameObject removals regardless of dynamics settings.
                    ApplyPlatformGameObjectRemoversForAndroid(questAvatarObject);

                    // Remove components in the same order as the NDMF passes, which already did it for NDMF builds (!saveAssetsAsFile).
                    ApplyPlatformComponentRemoversForAndroid(questAvatarObject);
                    if (converterSettings.UsesAvatarDynamicsKeepList && converterSettings.removeAvatarDynamics)
                    {
                        AvatarDynamicsSettingsUtility.DeleteComponentsNotInKeepLists(avatar, converterSettings);
                    }
                }
            }

            foreach (var component in questAvatarObject.GetComponentsInChildren<IMaterialOperatorComponent>(true))
            {
                if (component is Component c)
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(questAvatarObject);
        }

        /// <summary>
        /// Applies converted materials to the avatar.
        /// </summary>
        /// <param name="questAvatarObject">Target avatar.</param>
        /// <param name="convertedMaterials">Converted materials map.</param>
        /// <param name="saveAssetsAsFile">Whether to save assets as file.</param>
        /// <param name="assetsDirectory">Root directory to save.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        internal void ApplyConvertedMaterials(GameObject questAvatarObject, Dictionary<Material, Material> convertedMaterials, bool saveAssetsAsFile, string assetsDirectory, ProgressCallback progressCallback)
        {
            var avatar = new VRChatAvatar(questAvatarObject.GetComponent<VRC_AvatarDescriptor>());

            // Convert animator controllers and their animation clips.
            if (avatar.HasAnimatedMaterials)
            {
                var convertedAnimationClips = ConvertAnimationClipsForQuest(avatar.GetRuntimeAnimatorControllers(), saveAssetsAsFile, assetsDirectory, convertedMaterials, progressCallback.onAnimationClipProgress);

                var convertedBlendTrees = ConvertBlendTreesForQuest(
                    avatar.GetRuntimeAnimatorControllers().Where(c => c is AnimatorController).Cast<AnimatorController>().ToArray(),
                    saveAssetsAsFile,
                    assetsDirectory,
                    convertedAnimationClips);
                var convertedAnimMotions = convertedAnimationClips.ToDictionary(c => (Motion)c.Key, c => (Motion)c.Value);
                var convertedTreeMotions = convertedBlendTrees.ToDictionary(c => (Motion)c.Key, c => (Motion)c.Value);
                var convertedMotions = convertedAnimMotions.Concat(convertedTreeMotions).ToDictionary(c => c.Key, c => c.Value);
                var convertedAnimatorControllers = ConvertAnimatorControllersForQuest(avatar.GetRuntimeAnimatorControllers(), saveAssetsAsFile, assetsDirectory, convertedMotions, progressCallback.onRuntimeAnimatorProgress);

                // Apply converted animator controllers.
                var layers = questAvatarObject.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>().baseAnimationLayers;
                for (int i = 0; i < layers.Length; i++)
                {
                    if (!layers[i].isDefault && layers[i].animatorController != null)
                    {
                        if (convertedAnimatorControllers.ContainsKey(layers[i].animatorController))
                        {
                            layers[i].animatorController = convertedAnimatorControllers[layers[i].animatorController];
                        }
                    }
                }

                foreach (var animator in questAvatarObject.GetComponentsInChildren<Animator>(true))
                {
                    if (animator.runtimeAnimatorController != null)
                    {
                        if (convertedAnimatorControllers.ContainsKey(animator.runtimeAnimatorController))
                        {
                            animator.runtimeAnimatorController = convertedAnimatorControllers[animator.runtimeAnimatorController];
                        }
                    }
                }

                if (ModularAvatarUtility.IsModularAvatarImported())
                {
                    foreach (var ma in ModularAvatarUtility.GetMergeAnimatorComponentsInChildren(questAvatarObject, true))
                    {
                        var animator = ModularAvatarUtility.GetMergeAnimatorController(ma);
                        if (animator != null && convertedAnimatorControllers.ContainsKey(animator))
                        {
                            ModularAvatarUtility.SetMergeAnimatorController(ma, convertedAnimatorControllers[animator]);
                        }
                    }
                }
            }

            // Apply converted materials to renderers.
            // Apply AFTER animator controllers because original animation clips overwrite sharedMaterials.
            foreach (var renderer in questAvatarObject.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                {
                    if (m == null)
                    {
                        return null;
                    }
                    if (convertedMaterials.ContainsKey(m))
                    {
                        return convertedMaterials[m];
                    }
                    return m;
                }).ToArray();
            }
        }

        /// <summary>
        /// Generates textures for Toon Lit.
        /// </summary>
        /// <param name="materials">Materials to generate textures.</param>
        /// <param name="saveAsPng">Whether to save textures as png.</param>
        /// <param name="assetsDirectory">Root directory for converted avatar.</param>
        /// <param name="settings">Avatar converter settings component.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        internal void GenerateMobileTextures(Material[] materials, bool saveAsPng, string assetsDirectory, AvatarConverterSettings settings, TextureProgressCallback progressCallback)
        {
            // Clear cache to ensure each texture generation gets its own VQT_Shared_Black texture
            ClearSharedBlackTextureCache();

            var saveDirectory = $"{assetsDirectory}/Textures";
            if (saveAsPng)
            {
                Directory.CreateDirectory(saveDirectory);
                AssetDatabase.Refresh();
            }

            var sharedBlackTexture = GetOrCreateSharedBlackTexture(saveAsPng, saveDirectory);
            var materialsToConvert = materials.Where(m => !VRCSDKUtility.IsMaterialAllowedForQuestAvatar(m)).ToArray();
            var avatarRoot = settings != null ? settings.gameObject : null;
            var particleLikeMaterials = GetParticleLikeMaterials(avatarRoot);
            var explicitlyConfiguredMaterials = GetExplicitlyConfiguredMaterials(avatarRoot, null);
            var convertedTextures = new Dictionary<Material, Texture2D>();

            for (int i = 0; i < materialsToConvert.Length; i++)
            {
                var m = materialsToConvert[i];
                var currentIndex = i;
                void Completion()
                {
                    progressCallback(materialsToConvert.Length, currentIndex, m, null);
                }
                try
                {
                    AsyncCallbackRequest request;
                    var materialSetting = settings.GetMaterialConvertSettings(m);
                    var buildTarget = EditorUserBuildSettings.activeBuildTarget;
                    // Materials with an explicit per-material convert setting are not auto-converted as
                    // particles; their explicit setting takes priority.
                    var wrapper = BuildMaterialWrapper(m, particleLikeMaterials.Contains(m), explicitlyConfiguredMaterials.Contains(m));
                    if (IsConvertedToInvisible(m, materialSetting, explicitlyConfiguredMaterials.Contains(m)))
                    {
                        request = new ResultRequest(Completion);
                    }
                    else if (wrapper is ParticleMaterial && !(materialSetting is MaterialReplaceSettings))
                    {
                        // Particle materials (including ParticleSystem materials with non-particle shaders)
                        // are converted to avatar-compatible particle shaders regardless of the selected
                        // Toon Lit/Toon Standard setting.
                        request = new ParticleGenerator(materialSetting).GenerateTextures(wrapper, buildTarget, saveAsPng, saveDirectory, Completion);
                    }
                    else
                    {
                        switch (materialSetting)
                        {
                            case ToonLitConvertSettings toonLitConvertSettings:
                                if (toonLitConvertSettings.generateQuestTextures)
                                {
                                    request = new ToonLitGenerator(toonLitConvertSettings).GenerateTextures(wrapper, buildTarget, saveAsPng, saveDirectory, Completion);
                                }
                                else
                                {
                                    request = new ResultRequest(Completion);
                                }
                                break;
                            case MatCapLitConvertSettings matCapLitConvertSettings:
                                if (matCapLitConvertSettings.generateQuestTextures)
                                {
                                    request = new MatCapLitGenerator(matCapLitConvertSettings).GenerateTextures(wrapper, buildTarget, saveAsPng, saveDirectory, Completion);
                                }
                                else
                                {
                                    request = new ResultRequest(Completion);
                                }
                                break;
                            case ToonStandardConvertSettings toonStandardConvertSettings:
                                if (toonStandardConvertSettings.generateQuestTextures)
                                {
                                    request = new ToonStandardGenerator(toonStandardConvertSettings, sharedBlackTexture, forEditorPreview: false).GenerateTextures(wrapper, buildTarget, saveAsPng, saveDirectory, Completion);
                                }
                                else
                                {
                                    request = new ResultRequest(Completion);
                                }
                                break;
                            case StandardLiteConvertSettings standardLiteConvertSettings:
                                if (standardLiteConvertSettings.generateQuestTextures)
                                {
                                    request = new StandardLiteGenerator(standardLiteConvertSettings, forEditorPreview: false).GenerateTextures(wrapper, buildTarget, saveAsPng, saveDirectory, Completion);
                                }
                                else
                                {
                                    request = new ResultRequest(Completion);
                                }
                                break;
                            case MaterialReplaceSettings materialReplaceSettings:
                                request = new ResultRequest(Completion);
                                break;
                            default:
                                throw new InvalidProgramException($"Unhandled material convert setting: {materialSetting.GetType().Name}");
                        }
                    }
                    request.WaitForCompletion();
                }
                catch (Exception e)
                {
                    throw new MaterialConversionException("Failed to generate texture", m, e);
                }
            }
            CacheManager.Texture.Clear(VRCQuestToolsSettings.TextureCacheSize);
        }

        /// <summary>
        /// Converts materials and generate textures for Mobile.
        /// </summary>
        /// <param name="convertSettingsMap">Materials convert settings map.</param>
        /// <param name="saveAsFile">Whether to save materials as file.</param>
        /// <param name="assetsDirectory">Root directory for converted avatar.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        /// <param name="forEditorPreview">Whether the conversion is for the NDMF editor preview (re-uploads generated normal maps so they display in the editor).</param>
        /// <param name="avatarRoot">Avatar root object to look for renderers and components which affect the conversion.</param>
        /// <param name="textureGenerated">Callback to report the source of generated textures.</param>
        /// <returns>Converted materials (key: original material).</returns>
        internal Dictionary<Material, Material> ConvertMaterialsForMobile(
            Dictionary<Material, IMaterialConvertSettings> convertSettingsMap,
            bool saveAsFile,
            string assetsDirectory,
            TextureProgressCallback progressCallback,
            bool forEditorPreview,
            GameObject avatarRoot = null,
            TextureGeneratedCallback textureGenerated = null)
        {
            var convertedMaterials = new Dictionary<Material, Material>();
            var particleLikeMaterials = GetParticleLikeMaterials(avatarRoot);
            var explicitlyConfiguredMaterials = GetExplicitlyConfiguredMaterials(avatarRoot, convertSettingsMap);

            // Get unique materials that need conversion
            var materialsToConvert = convertSettingsMap
                .Where(pair => RequiresConversion(pair.Key, pair.Value))
                .Select(pair => pair.Key)
                .Distinct()
                .ToArray();

            for (int i = 0; i < materialsToConvert.Length; i++)
            {
                var currentIndex = i;
                var material = materialsToConvert[i];
                progressCallback?.Invoke(materialsToConvert.Length, i, material, null);

                try
                {
                    var request = ConvertSingleMaterial(material, convertSettingsMap[material], saveAsFile, assetsDirectory, forEditorPreview, particleLikeMaterials.Contains(material), explicitlyConfiguredMaterials.Contains(material), textureGenerated, (output) =>
                    {
                        convertedMaterials[material] = output;
                        progressCallback?.Invoke(materialsToConvert.Length, currentIndex, material, output);
                    });
                    request.WaitForCompletion();
                }
                catch (Exception e)
                {
                    throw new MaterialConversionException("Failed to convert material", material, e);
                }
            }

            // Trimmed here rather than in ConvertForMobile alone, because this method is also the entry point
            // the NDMF editor preview uses (MaterialConversionFilter). A preview session writes cache entries
            // just like a real conversion does, so trimming only after a real conversion let previews grow the
            // cache past its configured limit for as long as the user never built anything.
            CacheManager.Texture.Clear(VRCQuestToolsSettings.TextureCacheSize);

            return convertedMaterials;
        }

        /// <summary>
        /// Gets whether the material has to go through the conversion pipeline.
        /// A material whose shader is already allowed for mobile avatars needs no automatic conversion,
        /// but an explicit replacement (<see cref="MaterialReplaceSettings"/>, set either per material or by
        /// <see cref="MaterialSwap"/>) is a deliberate choice by the user and must be applied to such a
        /// material as well.
        /// </summary>
        /// <param name="material">Material to test.</param>
        /// <param name="settings">Convert settings for the material.</param>
        /// <returns>true when the material has to be converted.</returns>
        internal static bool RequiresConversion(Material material, IMaterialConvertSettings settings)
        {
            if (material == null)
            {
                return false;
            }

            if (settings is MaterialReplaceSettings)
            {
                return true;
            }

            return !VRCSDKUtility.IsMaterialAllowedForQuestAvatar(material);
        }

        /// <summary>
        /// Gets the set of materials that have an explicit per-material convert setting
        /// (additionalMaterialConvertSettings or MaterialSwap). These take priority over automatic conversion
        /// of particles and invisible materials.
        /// </summary>
        /// <param name="avatarRoot">Avatar root object, or null.</param>
        /// <param name="convertSettingsMap">
        /// Convert settings for each material, or null. Materials made from the targets of the settings are also
        /// included when specified.
        /// </param>
        /// <returns>Explicitly configured materials.</returns>
        internal static HashSet<Material> GetExplicitlyConfiguredMaterials(GameObject avatarRoot, Dictionary<Material, IMaterialConvertSettings> convertSettingsMap)
        {
            var materials = new HashSet<Material>();
            var explicitSettings = new HashSet<IMaterialConvertSettings>();
            if (avatarRoot == null)
            {
                return materials;
            }

            foreach (var setting in avatarRoot.GetComponentsInChildren<MaterialConversionSettings>(true))
            {
                foreach (var s in setting.additionalMaterialConvertSettings)
                {
                    if (s != null && s.targetMaterial != null)
                    {
                        materials.Add(s.targetMaterial);
                        explicitSettings.Add(s.materialConvertSettings);
                    }
                }
            }

            foreach (var swap in avatarRoot.GetComponentsInChildren<MaterialSwap>(true))
            {
                foreach (var mapping in swap.materialMappings)
                {
                    if (mapping.originalMaterial != null)
                    {
                        materials.Add(mapping.originalMaterial);
                    }
                }
            }

            var converterSettings = avatarRoot.GetComponent<AvatarConverterSettings>();
            if (converterSettings != null)
            {
                foreach (var s in converterSettings.additionalMaterialConvertSettings)
                {
                    if (s != null && s.targetMaterial != null)
                    {
                        materials.Add(s.targetMaterial);
                        explicitSettings.Add(s.materialConvertSettings);
                    }
                }
            }

            if (convertSettingsMap != null)
            {
                // The map also has materials made from the targets (e.g. by other preview filters). They share the settings
                // instance with the target. The default settings must not count even when the instance is reused for them.
                explicitSettings.Remove(ComponentUtility.GetPrimaryMaterialConversionComponent(avatarRoot)?.DefaultMaterialConvertSettings);
                materials.UnionWith(convertSettingsMap.Where(pair => explicitSettings.Contains(pair.Value)).Select(pair => pair.Key));
            }

            return materials;
        }

        /// <summary>
        /// Replaces characters which cannot be used in a file name. "/" is kept as a directory separator.
        /// </summary>
        /// <param name="meshName">Mesh name.</param>
        /// <param name="invalidChars">Characters to replace.</param>
        /// <returns>Relative file path without extension.</returns>
        private static string ReplaceInvalidFileNameChars(string meshName, char[] invalidChars)
        {
            var parts = meshName.Split('/').Select(part => new string(part.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray()));
            return string.Join("/", parts);
        }

        /// <summary>
        /// Builds the material wrapper that decides how a material is converted.
        /// Materials with an explicit per-material convert setting bypass automatic particle conversion.
        /// A particle-like renderer material whose rendered (Graphics.Blit) appearance is fully opaque does
        /// not need transparent (Additive) rendering, so it falls back to the normal material conversion path.
        /// </summary>
        /// <param name="material">Material to wrap.</param>
        /// <param name="renderForParticleLikeRenderer">Whether the material is used by a particle-like renderer.</param>
        /// <param name="isExplicitlyConfigured">Whether the material has an explicit per-material convert setting.</param>
        /// <returns>Material wrapper.</returns>
        private MaterialBase BuildMaterialWrapper(Material material, bool renderForParticleLikeRenderer, bool isExplicitlyConfigured)
        {
            if (isExplicitlyConfigured)
            {
                return MaterialWrapperBuilder.BuildIgnoringParticleCategory(material);
            }

            var wrapper = MaterialWrapperBuilder.Build(material, renderForParticleLikeRenderer);

            // Only convert to a transparent particle shader when the rendered appearance actually needs it.
            // A fully opaque result keeps proper lighting and respects the selected convert settings via the
            // normal conversion path.
            if (wrapper is RenderedParticleMaterial rendered && !rendered.RequiresTransparentRendering())
            {
                return MaterialWrapperBuilder.Build(material, false);
            }

            return wrapper;
        }

        /// <summary>
        /// Gets the set of materials used only by particle-like renderers (ParticleSystemRenderer,
        /// TrailRenderer, LineRenderer) in the avatar. These renderers share the same VFX rendering
        /// model (dynamically generated mesh, vertex color, additive/transparent blending), so their
        /// non-particle-shader materials need the same Additive bake conversion as ParticleSystems.
        /// A material that is also used by another renderer (MeshRenderer, SkinnedMeshRenderer, etc.) is
        /// excluded: a material is converted only once for the whole avatar, so converting it for the
        /// particle-like renderer would also give the mesh a particle shader, which typically hides it.
        /// </summary>
        /// <param name="avatarRoot">Avatar root object, or null.</param>
        /// <returns>Materials used only by particle-like renderers.</returns>
        private static HashSet<Material> GetParticleLikeMaterials(GameObject avatarRoot)
        {
            var particleLikeMaterials = new HashSet<Material>();
            if (avatarRoot == null)
            {
                return particleLikeMaterials;
            }

            var otherMaterials = new HashSet<Material>();
            foreach (var renderer in avatarRoot.GetComponentsInChildren<Renderer>(true))
            {
                var isParticleLike = renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer;
                var materials = isParticleLike ? particleLikeMaterials : otherMaterials;
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material != null)
                    {
                        materials.Add(material);
                    }
                }
            }

            particleLikeMaterials.ExceptWith(otherMaterials);
            return particleLikeMaterials;
        }

        private static bool IsUnset(AdditionalMaterialConvertSettings setting)
        {
            return setting == null
                || setting.targetMaterial == null
                || setting.materialConvertSettings == null
                || (setting.materialConvertSettings is MaterialReplaceSettings replaceSettings && replaceSettings.material == null);
        }

        private static Exception CreateUnsetException(AdditionalMaterialConvertSettings setting, Component component)
        {
            var location = $"the additionalMaterialConvertSettings of {component.GetType().Name}";
            if (setting == null || setting.targetMaterial == null)
            {
                return new TargetMaterialNullException($"Target material is not set in {location}", component);
            }

            if (setting.materialConvertSettings == null)
            {
                return new InvalidOperationException($"Convert settings for {setting.targetMaterial.name} are missing in {location}");
            }

            return new ReplacementMaterialNullException($"Replacement material for {setting.targetMaterial.name} is not set in {location}", component, setting.targetMaterial);
        }

        private static void HandleUnsetSetting(Exception exception, Action<Exception> onUnsetSetting)
        {
            if (onUnsetSetting == null)
            {
                throw exception;
            }

            onUnsetSetting(exception);
        }

        private static List<(Material Target, IMaterialConvertSettings Settings)> GetConvertSettings(Component component, AdditionalMaterialConvertSettings[] additionalSettings, Action<Exception> onUnsetSetting)
        {
            var entries = new List<(Material, IMaterialConvertSettings)>();
            foreach (var setting in additionalSettings)
            {
                if (IsUnset(setting))
                {
                    HandleUnsetSetting(CreateUnsetException(setting, component), onUnsetSetting);
                    continue;
                }

                if (setting.materialConvertSettings is MaterialReplaceSettings replaceSettings && !VRCSDKUtility.IsMaterialAllowedForQuestAvatar(replaceSettings.material))
                {
                    throw new InvalidReplacementMaterialException("Replacement material is not allowed for mobile avatars", component, replaceSettings.material);
                }

                entries.Add((setting.targetMaterial, setting.materialConvertSettings));
            }

            return entries;
        }

        private static List<(Material Target, IMaterialConvertSettings Settings)> GetConvertSettings(MaterialSwap swap, Action<Exception> onUnsetSetting)
        {
            var entries = new List<(Material, IMaterialConvertSettings)>();
            foreach (var (mapping, index) in swap.materialMappings.Select((value, index) => (value, index)))
            {
                if (mapping.originalMaterial == null || mapping.replacementMaterial == null)
                {
                    var name = mapping.originalMaterial == null ? "Original" : "Replacement";
                    HandleUnsetSetting(new InvalidMaterialSwapNullException($"{name} material is not set in the VQT Material Swap", swap, index), onUnsetSetting);
                    continue;
                }

                if (!VRCSDKUtility.IsMaterialAllowedForQuestAvatar(mapping.replacementMaterial))
                {
                    throw new InvalidReplacementMaterialException("Replacement material is not allowed for mobile avatars", swap, mapping.replacementMaterial);
                }

                entries.Add((mapping.originalMaterial, new MaterialReplaceSettings { material = mapping.replacementMaterial }));
            }

            return entries;
        }

        /// <summary>
        /// Adds the settings of one component to the map. Settings which are already in the map take priority.
        /// </summary>
        private static void AddConvertSettings(
            Dictionary<Material, IMaterialConvertSettings> convertSettingsMap,
            List<(Material Target, IMaterialConvertSettings Settings)> entries,
            Material[] avatarMaterials,
            Func<Material, Material> getOriginalMaterial)
        {
            foreach (var (target, settings) in entries)
            {
                if (!convertSettingsMap.ContainsKey(target))
                {
                    convertSettingsMap.Add(target, settings);
                }
            }

            if (getOriginalMaterial == null)
            {
                return;
            }

            foreach (var material in avatarMaterials)
            {
                if (material == null || convertSettingsMap.ContainsKey(material))
                {
                    continue;
                }

                var original = getOriginalMaterial(material);
                var index = entries.FindIndex(e => e.Target == original);
                if (index >= 0)
                {
                    convertSettingsMap.Add(material, entries[index].Settings);
                }
            }
        }

        /// <summary>
        /// Removes material slots which draw nothing, so that the GPU does not draw them at all.
        /// Unity does not draw sub meshes without a material slot. Only slots at the end can be removed without
        /// moving others. Slots whose material is changed by animation clips are kept because other materials may
        /// be visible there.
        /// </summary>
        /// <param name="avatar">Avatar which converted materials are applied to.</param>
        /// <param name="invisibleMaterials">Converted materials which draw nothing.</param>
        private static void RemoveInvisibleMaterialSlots(VRChatAvatar avatar, HashSet<Material> invisibleMaterials)
        {
            if (invisibleMaterials.Count == 0)
            {
                return;
            }

            // Special layers (e.g. Sitting) are not in the controllers to convert, but they can also change materials.
            var specialControllers = avatar.AvatarDescriptor.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>().specialAnimationLayers?
                .Where(layer => !layer.isDefault && layer.animatorController != null)
                .Select(layer => layer.animatorController)
                ?? Enumerable.Empty<RuntimeAnimatorController>();
            var animatedSlots = avatar.GetRuntimeAnimatorControllers()
                .Concat(specialControllers)
                .SelectMany(controller => controller.animationClips)
                .Where(clip => clip != null)
                .Distinct()
                .SelectMany(clip => AnimationUtility.GetObjectReferenceCurveBindings(clip))
                .Where(binding => typeof(Renderer).IsAssignableFrom(binding.type))
                .Select(binding => (binding.path, binding.propertyName))
                .Distinct()
                .ToArray();

            var root = avatar.GameObject.transform;
            var renderers = root.GetComponentsInChildren<Renderer>(true)
                .Where(renderer => renderer is SkinnedMeshRenderer || renderer is MeshRenderer);
            foreach (var renderer in renderers)
            {
                // Paths in animation clips are relative to the animator, which is not always the avatar root.
                var path = $"/{AnimationUtility.CalculateTransformPath(renderer.transform, root)}";
                bool IsAnimated(int slot) => animatedSlots.Any(a => a.propertyName == $"m_Materials.Array.data[{slot}]" && (a.path.Length == 0 || path.EndsWith($"/{a.path}")));

                var materials = renderer.sharedMaterials;
                var count = materials.Length;
                while (count > 0 && materials[count - 1] != null && invisibleMaterials.Contains(materials[count - 1]) && !IsAnimated(count - 1))
                {
                    count--;
                }

                if (count < materials.Length)
                {
                    renderer.sharedMaterials = materials.Take(count).ToArray();
                }
            }
        }

        /// <summary>
        /// Creates a mobile material which draws nothing visible. Mobile shaders for avatars have no setting to hide
        /// a material, so this adds black to the background.
        /// </summary>
        /// <param name="source">Original material.</param>
        /// <param name="blackTexture">Black texture.</param>
        /// <returns>Created material.</returns>
        private static Material CreateInvisibleMaterial(Material source, Texture2D blackTexture)
        {
            return new Material(Shader.Find("VRChat/Mobile/Particles/Additive"))
            {
                name = $"{source.name}_Invisible",
                mainTexture = blackTexture,
                enableInstancing = true, // https://docs.vrchat.com/docs/quest-content-optimization#avatars-and-worlds
            };
        }

        /// <summary>
        /// Applies PlatformGameObjectRemover settings for Android, removing GameObjects marked for removal.
        /// This is used during manual (non-NDMF) avatar conversion.
        /// </summary>
        /// <param name="avatarObject">Avatar root object.</param>
        private static void ApplyPlatformGameObjectRemoversForAndroid(GameObject avatarObject)
        {
            var removers = avatarObject.GetComponentsInChildren<PlatformGameObjectRemover>(true);
            foreach (var remover in removers)
            {
                if (remover == null || remover.gameObject == null || !remover.removeOnAndroid)
                {
                    continue;
                }

                Logger.Log($"Remove {remover.gameObject.name} for Android platform", remover.gameObject);
                UnityEngine.Object.DestroyImmediate(remover.gameObject);
            }
        }

        /// <summary>
        /// Applies PlatformComponentRemover settings for Android, removing components marked for removal.
        /// This is used during manual (non-NDMF) avatar conversion in new PCR-based dynamics mode.
        /// Collider references are cleaned up from kept PhysBones before colliders are destroyed,
        /// and unused NetworkIDs are stripped after PhysBone removal.
        /// </summary>
        /// <param name="avatarObject">Avatar root object.</param>
        private static void ApplyPlatformComponentRemoversForAndroid(GameObject avatarObject)
        {
            var avatarDescriptor = avatarObject.GetComponent<VRC_AvatarDescriptor>();
            var removers = avatarObject.GetComponentsInChildren<PlatformComponentRemover>(true);
            var componentsToRemove = removers
                .SelectMany(r => r.componentSettings)
                .Where(s => s.component != null && s.removeOnAndroid)
                .Select(s => s.component)
                .ToArray();

            // Remove PhysBones first.
            foreach (var physBone in componentsToRemove.OfType<VRCPhysBone>())
            {
                Logger.Log($"Remove {physBone.GetType().Name} for Android platform", physBone.gameObject);
                UnityEngine.Object.DestroyImmediate(physBone);
            }

            // Remove colliders, clearing references from remaining PhysBones first.
            var remainingPhysBones = avatarObject.GetComponentsInChildren<VRCPhysBone>(true);
            foreach (var collider in componentsToRemove.OfType<VRCPhysBoneCollider>())
            {
                foreach (var bone in remainingPhysBones)
                {
                    bool modified = false;
                    for (var i = 0; i < bone.colliders.Count; i++)
                    {
                        if (bone.colliders[i] == collider)
                        {
                            if (!modified)
                            {
                                Undo.RecordObject(bone, "Apply Avatar Dynamics Settings");
                                modified = true;
                            }

                            bone.colliders[i] = null;
                        }
                    }

                    if (modified)
                    {
                        EditorUtility.SetDirty(bone);
                    }
                }

                Logger.Log($"Remove {collider.GetType().Name} for Android platform", collider.gameObject);
                UnityEngine.Object.DestroyImmediate(collider);
            }

            // Remove contacts and other components.
            foreach (var component in componentsToRemove.Where(c => !(c is VRCPhysBone) && !(c is VRCPhysBoneCollider)))
            {
                Logger.Log($"Remove {component.GetType().Name} for Android platform", component.gameObject);
                UnityEngine.Object.DestroyImmediate(component);
            }

            // Remove PCR components that have no removal effect.
            var allRemovers = avatarObject.GetComponentsInChildren<PlatformComponentRemover>(true);
            foreach (var remover in allRemovers)
            {
                remover.UpdateComponentSettings();
                bool hasEffect = System.Array.Exists(
                    remover.componentSettings,
                    s => s.component != null && (s.removeOnAndroid || s.removeOnPC));
                if (!hasEffect)
                {
                    UnityEngine.Object.DestroyImmediate(remover);
                }
            }

            // Strip orphaned NetworkIDs left by removed PhysBones.
            if (avatarDescriptor != null && componentsToRemove.OfType<VRCPhysBone>().Any())
            {
                VRCSDKUtility.StripeUnusedNetworkIds(avatarDescriptor);
            }
        }

        /// <summary>
        /// Gets whether a material which draws nothing (e.g. Invisible of lilToon) is converted to an invisible material.
        /// An explicit per-material setting takes priority, so that users can still convert the material normally.
        /// </summary>
        private bool IsConvertedToInvisible(Material material, IMaterialConvertSettings settings, bool isExplicitlyConfigured)
        {
            return !isExplicitlyConfigured
                && !(settings is MaterialReplaceSettings)
                && MaterialWrapperBuilder.Build(material).IsInvisible;
        }

        private void RemoveExtraMaterialSlots(GameObject questAvatarObject)
        {
            var renderers = questAvatarObject.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Cast<Renderer>()
                .Concat(questAvatarObject.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var renderer in renderers)
            {
                var mesh = RendererUtility.GetSharedMesh(renderer);
                if (mesh == null)
                {
                    continue;
                }
                if (renderer.sharedMaterials.Length > mesh.subMeshCount)
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Take(mesh.subMeshCount).ToArray();
                }
            }
        }

        /// <summary>
        /// Creates a map from the avatar's materials to the settings used to convert them.
        /// </summary>
        /// <param name="avatarRoot">Avatar root object.</param>
        /// <param name="avatarMaterials">Materials used in the avatar.</param>
        /// <param name="onUnsetSetting">
        /// Called with the error of each per-material setting which is still being filled in (e.g. no target material).
        /// Such settings are skipped. When null, the error is thrown. NDMF builds and previews must both skip them, so
        /// that they show the same result.
        /// </param>
        /// <param name="getOriginalMaterial">
        /// Function to resolve a material to the one it was made from. When specified, the settings of each component
        /// also apply to materials made from their targets, in the same order as NDMF builds do by adding settings to
        /// the components.
        /// </param>
        /// <returns>Convert settings for each material.</returns>
        internal Dictionary<Material, IMaterialConvertSettings> CreateMaterialConvertSettingsMap(GameObject avatarRoot, Material[] avatarMaterials, Action<Exception> onUnsetSetting = null, Func<Material, Material> getOriginalMaterial = null)
        {
            var convertSettingsMap = new Dictionary<Material, IMaterialConvertSettings>();

            // Apply MaterialConversionSettings
            var materialConversionSettings = avatarRoot.GetComponentsInChildren<MaterialConversionSettings>(true);
            foreach (var setting in materialConversionSettings)
            {
                AddConvertSettings(convertSettingsMap, GetConvertSettings(setting, setting.additionalMaterialConvertSettings, onUnsetSetting), avatarMaterials, getOriginalMaterial);
            }

            // Apply MaterialSwap
            var materialSwaps = avatarRoot.GetComponentsInChildren<MaterialSwap>(true);
            foreach (var swap in materialSwaps)
            {
                AddConvertSettings(convertSettingsMap, GetConvertSettings(swap, onUnsetSetting), avatarMaterials, getOriginalMaterial);
            }

            // Apply AvatarConverterSettings
            var converterSettings = avatarRoot.GetComponent<AvatarConverterSettings>();
            if (converterSettings != null)
            {
                AddConvertSettings(convertSettingsMap, GetConvertSettings(converterSettings, converterSettings.additionalMaterialConvertSettings, onUnsetSetting), avatarMaterials, getOriginalMaterial);
            }

            // Apply default material convert settings
            var primaryConversion = ComponentUtility.GetPrimaryMaterialConversionComponent(avatarRoot);
            if (primaryConversion != null)
            {
                foreach (var material in avatarMaterials)
                {
                    // Empty material slots have nothing to convert.
                    if (material == null)
                    {
                        continue;
                    }

                    var setting = primaryConversion.DefaultMaterialConvertSettings;
                    if (!convertSettingsMap.ContainsKey(material))
                    {
                        convertSettingsMap.Add(material, setting);
                    }
                }
            }

            // Omit materials that are not used in the avatar.
            convertSettingsMap = convertSettingsMap
                .Where(pair => avatarMaterials.Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value);

            return convertSettingsMap;
        }

        private AsyncCallbackRequest ConvertSingleMaterial(
            Material material,
            IMaterialConvertSettings convertSettings,
            bool saveAsFile,
            string assetsDirectory,
            bool forEditorPreview,
            bool renderForParticleLikeRenderer,
            bool isExplicitlyConfigured,
            TextureGeneratedCallback textureGenerated,
            Action<Material> completion)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(material, out string guid, out long localId);

            void OnGenerated(Material convertedMaterial)
            {
                // Save as asset if required
                if (!(convertSettings is MaterialReplaceSettings))
                {
                    if (saveAsFile)
                    {
                        convertedMaterial = SaveMaterialAsset(
                            convertedMaterial,
                            material.name,
                            guid,
                            assetsDirectory);
                    }
                    else
                    {
                        convertedMaterial.name += " (VQT)";
                    }
                }
                completion(convertedMaterial);
            }

            if (IsConvertedToInvisible(material, convertSettings, isExplicitlyConfigured))
            {
                var blackTexture = GetOrCreateSharedBlackTexture(saveAsFile, $"{assetsDirectory}/Textures");
                return new ResultRequest<Material>(CreateInvisibleMaterial(material, blackTexture), OnGenerated);
            }

            // Generate converted material based on settings
            var materialWrapper = BuildMaterialWrapper(material, renderForParticleLikeRenderer, isExplicitlyConfigured);
            return GenerateConvertedMaterial(materialWrapper, convertSettings, saveAsFile, assetsDirectory, forEditorPreview, textureGenerated, OnGenerated);
        }

        private AsyncCallbackRequest GenerateConvertedMaterial(
            MaterialBase material,
            IMaterialConvertSettings settings,
            bool saveAsFile,
            string assetsDirectory,
            bool forEditorPreview,
            TextureGeneratedCallback textureGenerated,
            Action<Material> completion)
        {
            var buildTarget = EditorUserBuildSettings.activeBuildTarget;
            var texturesPath = $"{assetsDirectory}/Textures";

            var sharedBlackTexture = GetOrCreateSharedBlackTexture(saveAsFile, texturesPath);

            // Particle shaders are converted to avatar-compatible particle shaders regardless of the
            // selected Toon Lit/Toon Standard setting. MaterialReplaceSettings (explicit replacement) takes priority.
            if (material is ParticleMaterial && !(settings is MaterialReplaceSettings))
            {
                return new ParticleGenerator(settings, forEditorPreview, textureGenerated).GenerateMaterial(material, buildTarget, saveAsFile, texturesPath, completion);
            }

            switch (settings)
            {
                case ToonLitConvertSettings toonLitSettings:
                    return new ToonLitGenerator(toonLitSettings, forEditorPreview, textureGenerated).GenerateMaterial(material, buildTarget, saveAsFile, texturesPath, completion);
                case MatCapLitConvertSettings matCapSettings:
                    return new MatCapLitGenerator(matCapSettings, forEditorPreview, textureGenerated).GenerateMaterial(material, buildTarget, saveAsFile, texturesPath, completion);
                case ToonStandardConvertSettings toonStandardSettings:
                    return new ToonStandardGenerator(toonStandardSettings, sharedBlackTexture, forEditorPreview, textureGenerated).GenerateMaterial(material, buildTarget, saveAsFile, texturesPath, completion);
                case StandardLiteConvertSettings standardLiteSettings:
                    return new StandardLiteGenerator(standardLiteSettings, forEditorPreview, textureGenerated).GenerateMaterial(material, buildTarget, saveAsFile, texturesPath, completion);
                case MaterialReplaceSettings replaceSettings:
                    if (replaceSettings.material == null)
                    {
                        throw new InvalidOperationException($"Replaced material is not set for {material.Material.name} in the VQT component.");
                    }
                    return new ResultRequest<Material>(replaceSettings.material, completion);
                default:
                    throw new InvalidProgramException($"Unhandled material convert setting: {settings.GetType().Name}");
            }
        }

        private Material SaveMaterialAsset(Material material, string originalName, string guid, string assetsDirectory)
        {
            var saveDirectory = $"{assetsDirectory}/Materials";
            Directory.CreateDirectory(saveDirectory);
            AssetDatabase.Refresh();

            var outFile = $"{saveDirectory}/{originalName}_from_{guid}.mat";

            // Handle nested paths in material names
            if (originalName.Contains("/"))
            {
                var dir = Path.GetDirectoryName(outFile);
                Directory.CreateDirectory(dir);
            }

            return AssetUtility.CreateAsset(material, outFile);
        }

        /// <summary>
        /// Converts animator controllers.
        /// </summary>
        /// <param name="controllers">Controllers to convert.</param>
        /// <param name="saveAsAsset">Whether to save controllers as asset.</param>
        /// <param name="assetsDirectory">Root directory for converted avatar.</param>
        /// <param name="convertedMotions">Converted motions.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        /// <returns>Converted controllers (key: original controller).</returns>
        private Dictionary<RuntimeAnimatorController, RuntimeAnimatorController> ConvertAnimatorControllersForQuest(RuntimeAnimatorController[] controllers, bool saveAsAsset, string assetsDirectory, Dictionary<Motion, Motion> convertedMotions, RuntimeAnimatorProgressCallback progressCallback)
        {
            var convertedControllers = new Dictionary<RuntimeAnimatorController, RuntimeAnimatorController>();

            // Process AnimatorControllers first, then AnimatorOverrideControllers
            // This ensures that base controllers are available when processing override controllers
            var sortedControllers = controllers
                .OrderBy(c => c is AnimatorOverrideController ? 1 : 0)
                .ToArray();

            for (var index = 0; index < sortedControllers.Length; index++)
            {
                var controller = sortedControllers[index];
                if (controller.animationClips.Where(c => c != null).Count(clip => convertedMotions.ContainsKey(clip) && convertedMotions[clip] != null) == 0)
                {
                    continue;
                }

                progressCallback(sortedControllers.Length, index, controller, null);
                try
                {
                    RuntimeAnimatorController cloneController = null;
                    switch (controller)
                    {
                        case AnimatorController animatorController:
                            cloneController = UnityAnimationUtility.ReplaceAnimationClips(animatorController, saveAsAsset, assetsDirectory, convertedMotions);
                            break;
                        case AnimatorOverrideController overrideController:
                            cloneController = UnityAnimationUtility.ReplaceAnimationClips(overrideController, saveAsAsset, assetsDirectory, convertedMotions);
                            if (overrideController.runtimeAnimatorController && convertedControllers.ContainsKey(overrideController.runtimeAnimatorController))
                            {
                                ((AnimatorOverrideController)cloneController).runtimeAnimatorController = convertedControllers[overrideController.runtimeAnimatorController];
                            }
                            break;
                        default:
                            Logger.LogWarning($"Unsupported controller type: {controller.name}: {controller.GetType().Name}");
                            break;
                    }
                    if (cloneController)
                    {
                        convertedControllers.Add(controller, cloneController);
                        progressCallback(sortedControllers.Length, index, controller, cloneController);
                    }
                }
                catch (Exception e)
                {
                    throw new AnimatorControllerConversionException("Failed to convert animator controller", controller, e);
                }
            }
            return convertedControllers;
        }

        /// <summary>
        /// Converts blend trees.
        /// </summary>
        /// <param name="controllers">Original controllers.</param>
        /// <param name="saveAsAsset">Whether to save blend trees as asset.</param>
        /// <param name="assetsDirectory">Root directory for converted blend trees.</param>
        /// <param name="convertedAnimationClips">Converted animation clips.</param>
        /// <returns>Converted blend trees (key: original blend tree).</returns>
        private Dictionary<BlendTree, BlendTree> ConvertBlendTreesForQuest(AnimatorController[] controllers, bool saveAsAsset, string assetsDirectory, Dictionary<AnimationClip, AnimationClip> convertedAnimationClips)
        {
            var trees = controllers
                .SelectMany(c => UnityAnimationUtility.GetBlendTrees(c))
                .Distinct()
                .Where(tree =>
                {
                    return convertedAnimationClips.Keys.FirstOrDefault(clip => UnityAnimationUtility.DoesMotionExistInBlendTreeDescendants(tree, clip)) != null;
                })
                .ToArray();

            // Convert child trees before their parents so the copies can reference one another.
            var pendingTrees = new HashSet<BlendTree>(trees);
            var orderedTrees = new List<BlendTree>(trees.Length);
            foreach (var tree in trees)
            {
                AddTreeAfterChildren(tree);
            }

            var saveDirectory = $"{assetsDirectory}/BlendTrees";
            if (orderedTrees.Count > 0 && saveAsAsset)
            {
                Directory.CreateDirectory(saveDirectory);
                AssetDatabase.Refresh();
            }

            var dict = new Dictionary<BlendTree, BlendTree>();
            foreach (var tree in orderedTrees)
            {
                if (VRCSDKUtility.IsExampleAsset(tree))
                {
                    continue;
                }
                var newTree = UnityAnimationUtility.DeepCopyBlendTree(tree);
                var newChildren = newTree.children.Select(child =>
                {
                    switch (child.motion)
                    {
                        case BlendTree childTree:
                            if (dict.ContainsKey(childTree))
                            {
                                child.motion = dict[childTree];
                            }
                            break;
                        case AnimationClip clip:
                            if (convertedAnimationClips.ContainsKey(clip))
                            {
                                child.motion = convertedAnimationClips[clip];
                            }
                            break;
                        default:
                            // do nothing
                            break;
                    }
                    return child;
                });
                newTree.children = newChildren.ToArray();

                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(tree, out string guid, out long localId);
                newTree.name += $"_from_{guid}";

                if (saveAsAsset)
                {
                    var originalAssetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!originalAssetPath.EndsWith(".controller"))
                    {
                        // Sub-assets in one file share the GUID and can share the name, so the local ID keeps their files apart.
                        var fileName = AssetDatabase.IsMainAsset(tree) ? newTree.name : $"{newTree.name}_{localId}";
                        var asset = $"{saveDirectory}/{fileName}.asset";

                        // When the tree is added into another asset, "/" is acceptable as name.
                        if (newTree.name.Contains("/"))
                        {
                            var dir = Path.GetDirectoryName(asset);
                            Directory.CreateDirectory(dir);
                        }

                        // The copy keeps the hide flags of a sub-asset, but a hidden main asset cannot be loaded.
                        newTree.hideFlags = HideFlags.None;
                        newTree = AssetUtility.CreateAsset(newTree, asset);
                    }
                }
                dict.Add(tree, newTree);
            }
            return dict;

            void AddTreeAfterChildren(BlendTree tree)
            {
                if (!pendingTrees.Remove(tree))
                {
                    return;
                }

                foreach (var child in tree.children)
                {
                    if (child.motion is BlendTree childTree)
                    {
                        AddTreeAfterChildren(childTree);
                    }
                }
                orderedTrees.Add(tree);
            }
        }

        /// <summary>
        /// Converts animation clips.
        /// </summary>
        /// <param name="controllers">Controllers to convert clips.</param>
        /// <param name="saveAsAsset">Whether to save clips as asset.</param>
        /// <param name="assetsDirectory">Root directory for converted avatar.</param>
        /// <param name="convertedMaterials">Converted materials.</param>
        /// <param name="progressCallback">Callback to show progress.</param>
        /// <returns>Converted controllers (key: original controller).</returns>
        private Dictionary<AnimationClip, AnimationClip> ConvertAnimationClipsForQuest(RuntimeAnimatorController[] controllers, bool saveAsAsset, string assetsDirectory, Dictionary<Material, Material> convertedMaterials, AnimationClipProgressCallback progressCallback)
        {
            var saveDirectory = $"{assetsDirectory}/Animations";
            if (saveAsAsset)
            {
                Directory.CreateDirectory(saveDirectory);
                AssetDatabase.Refresh();
            }

            var animationClips = controllers
                .SelectMany(c => c.animationClips)
                .Where(a => a != null)
                .Distinct()
                .Where(a => UnityAnimationUtility.GetMaterials(a).Length > 0)
                .ToArray();

            var convertedAnimationClips = new Dictionary<AnimationClip, AnimationClip>();
            for (var i = 0; i < animationClips.Length; i++)
            {
                var clip = animationClips[i];
                if (VRCSDKUtility.IsProxyAnimationClip(clip))
                {
                    continue;
                }
                progressCallback(animationClips.Length, i, clip, null);
                try
                {
                    var anim = UnityAnimationUtility.ReplaceAnimationClipMaterials(animationClips[i], convertedMaterials);

                    if (saveAsAsset)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(animationClips[i], out string guid, out long localid);
                        var originalName = animationClips[i].name;
                        var outFile = $"{saveDirectory}/{originalName}_from_{guid}.anim";

                        // When the animation clip is added into another asset, "/" is acceptable as name.
                        if (originalName.Contains("/"))
                        {
                            var dir = Path.GetDirectoryName(outFile);
                            Directory.CreateDirectory(dir);
                        }
                        anim = AssetUtility.CreateAsset(anim, outFile);
                        Logger.Log("create asset: " + outFile);
                    }
                    convertedAnimationClips.Add(clip, anim);
                    progressCallback(animationClips.Length, i, clip, anim);
                }
                catch (System.Exception e)
                {
                    throw new AnimationClipConversionException("Failed to convert animation clip", clip, e);
                }
            }
            return convertedAnimationClips;
        }

        private void RemoveVertexColor(GameObject questAvatarObject, string assetsDirectory)
        {
            var renderers = questAvatarObject.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Cast<Renderer>()
                .Concat(questAvatarObject.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r =>
                {
                    var mesh = RendererUtility.GetSharedMesh(r);
                    return mesh != null && mesh.colors32 != null && mesh.colors32.Length > 0;
                });

            if (!renderers.Any())
            {
                return;
            }

            var saveDirectory = $"{assetsDirectory}/Meshes";
            Directory.CreateDirectory(saveDirectory);

            var convertedMeshes = new Dictionary<Mesh, Mesh>();

            foreach (var renderer in renderers)
            {
                var mesh = RendererUtility.GetSharedMesh(renderer);

                if (convertedMeshes.ContainsKey(mesh))
                {
                    RendererUtility.SetSharedMesh(renderer, convertedMeshes[mesh]);
                    continue;
                }

                var originalName = mesh.name;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long localId);

                // Mesh names may contain characters that are invalid in file names (e.g. "?"). Keep "/" as a directory separator.
                var fileName = ReplaceInvalidFileNameChars(originalName, Path.GetInvalidFileNameChars());
                var outFile = $"{saveDirectory}/{fileName}_from_{guid}_{localId}.vqtmesh";

                // When the mesh is added into another asset, "/" is acceptable as name.
                if (originalName.Contains("/"))
                {
                    var dir = Path.GetDirectoryName(outFile);
                    Directory.CreateDirectory(dir);
                }

                MeshModifierImporter.CreateAsset(mesh, outFile, true);
                var newMesh = AssetDatabase.LoadAssetAtPath<Mesh>(outFile);
                if (newMesh == null)
                {
                    Logger.LogError($"Failed to load generated mesh asset at path '{outFile}' for renderer '{renderer.name}'.");
                    continue;
                }
                convertedMeshes[mesh] = newMesh;
                RendererUtility.SetSharedMesh(renderer, newMesh);
            }
        }

        private void ApplyVRCQuestToolsComponents(AvatarConverterSettings setting, GameObject questAvatarObject, bool saveAssetsAsFile)
        {
            if (questAvatarObject.GetComponent<ConvertedAvatar>() == null)
            {
                questAvatarObject.AddComponent<ConvertedAvatar>();
            }

            if (saveAssetsAsFile && setting.assignNetworkIds && questAvatarObject.GetComponent<NetworkIDAssigner>() == null)
            {
                questAvatarObject.AddComponent<NetworkIDAssigner>();
            }

#if VQT_HAS_NDMF
            if (setting.resizeExpressionsMenuIcons || setting.compressExpressionsMenuIcons)
            {
                var resizer = questAvatarObject.GetComponentInChildren<MenuIconResizer>(true);
                if (resizer == null)
                {
                    resizer = questAvatarObject.AddComponent<MenuIconResizer>();
                }

                resizer.resizeModeAndroid = setting.resizeExpressionsMenuIcons
                    ? setting.expressionsMenuIconResizeMode
                    : MenuIconResizer.TextureResizeMode.DoNotResize;
                resizer.compressTextures = setting.compressExpressionsMenuIcons;
                resizer.mobileTextureFormat = setting.expressionsMenuIconMobileTextureFormat;
            }
#endif

            var platformSettings = questAvatarObject.GetComponent<PlatformTargetSettings>();
            if (platformSettings != null)
            {
                platformSettings.buildTarget = BuildTarget.Android;
            }
        }

        private void ApplyVirtualLens2Support(GameObject avatar)
        {
            // Use remote only mode to force enable in order to get same result also on PC platform.
            if (VirtualLensUtility.VirtualLensSettingsType != null)
            {
                var component = avatar.GetComponentInChildren(VirtualLensUtility.VirtualLensSettingsType, true);
                if (component != null)
                {
                    var settings = new VirtualLensUtility.VirtualLensSettingsProxy(component);
                    settings.remoteOnlyMode = VirtualLensUtility.RemoteOnlyMode.ForceEnable;
                }
            }

            // Since VirtualLens2 2.10.x, it is not necessary to disable VirtualLens2 objects because there is remote only mode for mobile platform.
            // When _VirtualLens_Root exists, it is assumed that legacy VirtualLens2 is installed.
            var root = FindDescendant(avatar, "_VirtualLens_Root");
            if (root != null)
            {
                root.tag = "EditorOnly";
                root.SetActive(false);

                var origin = FindDescendant(avatar, "VirtualLensOrigin");
                if (origin != null)
                {
                    origin.tag = "EditorOnly";
                    origin.SetActive(false);
                }
            }
        }

        private void ClearSharedBlackTextureCache()
        {
            sharedBlackTextureCache.Clear();
        }

        private Texture2D GetOrCreateSharedBlackTexture(bool saveAsFile, string texturesPath)
        {
            var cacheKey = $"{saveAsFile}_{texturesPath}";
            if (sharedBlackTextureCache.TryGetValue(cacheKey, out var cachedTexture))
            {
                var exists = cachedTexture != null;
                if (exists && (!saveAsFile || AssetDatabase.Contains(cachedTexture)))
                {
                    return cachedTexture;
                }

                sharedBlackTextureCache.Remove(cacheKey);
            }

            var sharedBlackTexture = CreateSharedBlackTexture(saveAsFile, texturesPath);
            sharedBlackTextureCache[cacheKey] = sharedBlackTexture;
            return sharedBlackTexture;
        }

        private Texture2D CreateSharedBlackTexture(bool saveAsFile, string texturesPath)
        {
            var sharedBlackTexture = TextureUtility.CreateColorTexture(Color.black, 4, 4);
            sharedBlackTexture.name = "VQT_Shared_Black";
            if (saveAsFile)
            {
                var pngPath = Path.Combine(texturesPath, $"{sharedBlackTexture.name}.png");
                sharedBlackTexture = TextureUtility.SaveUncompressedTexture(pngPath, sharedBlackTexture, TextureFormat.ASTC_12x12);
            }
            else
            {
                TextureUtility.SetStreamingMipMaps(sharedBlackTexture, true);
            }
            return sharedBlackTexture;
        }

        private GameObject FindDescendant(GameObject gameObject, string name)
        {
            var transform = gameObject.transform;
            var child = transform.Find(name);
            if (child != null)
            {
                return child.gameObject;
            }
            for (var i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i);
                var result = FindDescendant(c.gameObject, name);
                if (result != null)
                {
                    return result;
                }
            }
            return null;
        }

#pragma warning disable SA1600 // Elements should be documented
        internal class ProgressCallback
        {
            internal TextureProgressCallback onTextureProgress;
            internal TextureGeneratedCallback onTextureGenerated;
            internal AnimationClipProgressCallback onAnimationClipProgress;
            internal RuntimeAnimatorProgressCallback onRuntimeAnimatorProgress;
        }
#pragma warning restore SA1600 // Elements should be documented
    }
}
