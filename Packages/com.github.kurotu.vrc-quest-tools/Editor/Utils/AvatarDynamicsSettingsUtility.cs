// <copyright file="AvatarDynamicsSettingsUtility.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.VRChat;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC_AvatarDescriptor = VRC.SDKBase.VRC_AvatarDescriptor;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Utility for reading and saving Avatar Dynamics settings, which are stored either in <see cref="PlatformComponentRemover"/>
    /// components or in the keep lists of <see cref="AvatarConverterSettings"/> (see <see cref="AvatarDynamicsStorage"/>).
    /// </summary>
    internal static class AvatarDynamicsSettingsUtility
    {
        private const string ApplyUndoName = "Apply Avatar Dynamics Settings";

        /// <summary>
        /// Gets the avatar dynamics components which remain on Android with the current settings.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to read.</param>
        /// <returns>Components to keep. Local contacts are not included because they are always kept unless a PlatformComponentRemover removes them.</returns>
        internal static (VRCPhysBoneProviderBase[] PhysBones, VRCPhysBoneCollider[] Colliders, ContactBase[] Contacts) GetComponentsToKeep(AvatarConverterSettings converterSettings)
        {
            // Everything is kept when removal by the keep lists is turned off.
            if (!converterSettings.UsesAvatarDynamicsKeepList || !converterSettings.removeAvatarDynamics)
            {
                return GetComponentsToKeep(converterSettings.AvatarDescriptor);
            }

            // Settings of version 2.x are applied without PlatformComponentRemover in the manual conversion.
            var removed = converterSettings.HasLegacyAvatarDynamicsSettings
                ? new HashSet<Component>()
                : GetComponentsRemovedByPlatformComponentRemovers(converterSettings.gameObject);
            return (
                converterSettings.physBonesToKeep
                    .Where(p => p != null && !removed.Contains(p))
                    .Select(p => (VRCPhysBoneProviderBase)new VRCPhysBoneProvider(p))
                    .ToArray(),
                converterSettings.physBoneCollidersToKeep.Where(c => c != null && !removed.Contains(c)).ToArray(),
                converterSettings.contactsToKeep.Where(c => c != null && !removed.Contains(c)).ToArray());
        }

        /// <summary>
        /// Gets the avatar dynamics components which remain on Android with the PlatformComponentRemover components.
        /// </summary>
        /// <param name="avatarDescriptor">Target avatar descriptor.</param>
        /// <returns>Components to keep except for local contacts.</returns>
        internal static (VRCPhysBoneProviderBase[] PhysBones, VRCPhysBoneCollider[] Colliders, ContactBase[] Contacts) GetComponentsToKeep(VRC_AvatarDescriptor avatarDescriptor)
        {
            var avatar = new VRChatAvatar(avatarDescriptor);
            var removed = GetComponentsRemovedByPlatformComponentRemovers(avatarDescriptor.gameObject);
            return (
                avatar.GetPhysBoneProviders().Where(p => !p.GetPhysBones().Any(removed.Contains)).ToArray(),
                avatar.GetPhysBoneColliders().Where(c => !removed.Contains(c)).ToArray(),
                avatar.GetNonLocalContacts().Where(c => !removed.Contains(c)).ToArray());
        }

        /// <summary>
        /// Gets whether the keep lists have components which PlatformComponentRemover components remove on Android.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to read.</param>
        /// <returns>true when some of the listed components don't remain.</returns>
        internal static bool HasConflictWithPlatformComponentRemovers(AvatarConverterSettings converterSettings)
        {
            if (converterSettings.avatarDynamicsStorage != AvatarDynamicsStorage.AvatarConverterSettings)
            {
                return false;
            }

            var removed = GetComponentsRemovedByPlatformComponentRemovers(converterSettings.gameObject);
            return converterSettings.physBonesToKeep.Cast<Component>()
                .Concat(converterSettings.physBoneCollidersToKeep)
                .Concat(converterSettings.contactsToKeep)
                .Any(c => c != null && removed.Contains(c));
        }

        /// <summary>
        /// Deletes avatar dynamics components which are not in the keep lists. Local contacts are always kept.
        /// </summary>
        /// <param name="avatar">Target avatar.</param>
        /// <param name="converterSettings">AvatarConverterSettings which has the keep lists.</param>
        internal static void DeleteComponentsNotInKeepLists(VRChatAvatar avatar, AvatarConverterSettings converterSettings)
        {
            var contactsToKeep = converterSettings.contactsToKeep
                .Concat(avatar.GetLocalContactReceivers())
                .Concat(avatar.GetLocalContactSenders())
                .Distinct()
                .ToArray();
            VRCSDKUtility.DeleteAvatarDynamicsComponents(avatar, converterSettings.physBonesToKeep, converterSettings.physBoneCollidersToKeep, contactsToKeep);
        }

        /// <summary>
        /// Saves avatar dynamics settings to the storage which the avatar currently uses.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to update.</param>
        /// <param name="providersToKeep">PhysBone providers to keep.</param>
        /// <param name="collidersToKeep">PhysBone colliders to keep.</param>
        /// <param name="contactsToKeep">Contacts to keep.</param>
        internal static void Save(
            AvatarConverterSettings converterSettings,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep)
        {
            if (converterSettings.UsesAvatarDynamicsKeepList)
            {
                SaveToKeepLists(converterSettings, providersToKeep, collidersToKeep, contactsToKeep, false);
            }
            else
            {
                Apply(converterSettings, providersToKeep, collidersToKeep, contactsToKeep);
            }
        }

        /// <summary>
        /// Changes the storage of avatar dynamics settings while preserving which components are kept.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to update.</param>
        /// <param name="storage">New storage.</param>
        internal static void ChangeStorage(AvatarConverterSettings converterSettings, AvatarDynamicsStorage storage)
        {
            var (providers, colliders, contacts) = GetComponentsToKeep(converterSettings);
            if (storage == AvatarDynamicsStorage.AvatarConverterSettings)
            {
                SaveToKeepLists(converterSettings, providers, colliders, contacts, true);
            }
            else
            {
                Apply(converterSettings, providers, colliders, contacts);
            }
        }

        /// <summary>
        /// Applies avatar dynamics settings to PlatformComponentRemover components and clears the keep lists.
        /// Components not in the keep lists will be configured for Android removal.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to update.</param>
        /// <param name="providersToKeep">PhysBone providers to keep.</param>
        /// <param name="collidersToKeep">PhysBone colliders to keep.</param>
        /// <param name="contactsToKeep">Contacts to keep.</param>
        internal static void Apply(
            AvatarConverterSettings converterSettings,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep)
        {
            Undo.SetCurrentGroupName(ApplyUndoName);
            var undoGroup = Undo.GetCurrentGroup();

            ApplyCore(converterSettings.AvatarDescriptor, providersToKeep, collidersToKeep, contactsToKeep, true);

            Undo.RecordObject(converterSettings, ApplyUndoName);
            WriteConverterSettings(converterSettings, AvatarDynamicsStorage.PlatformComponentRemover, new VRCPhysBone[0], new VRCPhysBoneCollider[0], new ContactBase[0]);

            Undo.CollapseUndoOperations(undoGroup);
        }

        /// <summary>
        /// Applies avatar dynamics settings to PlatformComponentRemover components and clears the keep lists,
        /// without recording Undo operations. Use this for GameObjects loaded via
        /// <see cref="PrefabUtility.LoadPrefabContents(string)"/>, which the Undo system cannot target,
        /// or for GameObjects in a scene that is about to be saved and closed as a batch operation.
        /// </summary>
        /// <param name="converterSettings">AvatarConverterSettings to update.</param>
        /// <param name="providersToKeep">PhysBone providers to keep.</param>
        /// <param name="collidersToKeep">PhysBone colliders to keep.</param>
        /// <param name="contactsToKeep">Contacts to keep.</param>
        internal static void ApplyWithoutUndo(
            AvatarConverterSettings converterSettings,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep)
        {
            ApplyCore(converterSettings.AvatarDescriptor, providersToKeep, collidersToKeep, contactsToKeep, false);

            WriteConverterSettings(converterSettings, AvatarDynamicsStorage.PlatformComponentRemover, new VRCPhysBone[0], new VRCPhysBoneCollider[0], new ContactBase[0]);
        }

        private static HashSet<Component> GetComponentsRemovedByPlatformComponentRemovers(GameObject avatarRoot)
        {
            return new HashSet<Component>(avatarRoot.GetComponentsInChildren<PlatformComponentRemover>(true)
                .SelectMany(remover => remover.componentSettings)
                .Where(s => s.removeOnAndroid && s.component != null)
                .Select(s => s.component));
        }

        private static void SaveToKeepLists(
            AvatarConverterSettings converterSettings,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep,
            bool cleanUpRemovers)
        {
            Undo.SetCurrentGroupName(ApplyUndoName);
            var undoGroup = Undo.GetCurrentGroup();

            var physBonesToKeep = providersToKeep.SelectMany(p => p.GetPhysBones()).ToArray();

            // Local contacts are always kept, so they are not worth listing.
            var nonLocalContactsToKeep = contactsToKeep.Where(c => c != null && !c.IsLocalOnly).ToArray();

            Undo.RecordObject(converterSettings, ApplyUndoName);
            converterSettings.removeAvatarDynamics = true;
            WriteConverterSettings(converterSettings, AvatarDynamicsStorage.AvatarConverterSettings, physBonesToKeep, collidersToKeep, nonLocalContactsToKeep);

            var componentsToKeep = new HashSet<Component>(physBonesToKeep.Cast<Component>().Concat(collidersToKeep).Concat(nonLocalContactsToKeep));
            ClearRemovalOnAndroid(converterSettings.gameObject, componentsToKeep, cleanUpRemovers);

            Undo.CollapseUndoOperations(undoGroup);
        }

        // PlatformComponentRemover is applied in addition to the keep lists, so removal of the listed components has to be cleared.
        // With cleanUpRemovers, removal of the other avatar dynamics components is cleared too since the keep lists take it over.
        // Removers which come from a prefab asset are left in that case: touching them would only add prefab overrides.
        private static void ClearRemovalOnAndroid(GameObject avatarRoot, HashSet<Component> componentsToKeep, bool cleanUpRemovers)
        {
            foreach (var remover in avatarRoot.GetComponentsInChildren<PlatformComponentRemover>(true))
            {
                var isFromPrefab = PrefabUtility.IsPartOfPrefabInstance(remover) && !PrefabUtility.IsAddedComponentOverride(remover);
                var settingsToClear = remover.componentSettings
                    .Where(s => s.removeOnAndroid && s.component != null)
                    .Where(s => componentsToKeep.Contains(s.component) || (cleanUpRemovers && !isFromPrefab && IsControlledByKeepLists(s.component)))
                    .ToArray();
                if (settingsToClear.Length == 0)
                {
                    continue;
                }

                Undo.RecordObject(remover, ApplyUndoName);
                foreach (var setting in settingsToClear)
                {
                    setting.removeOnAndroid = false;
                }

                EditorUtility.SetDirty(remover);
                PrefabUtility.RecordPrefabInstancePropertyModifications(remover);

                if (!isFromPrefab && !System.Array.Exists(remover.componentSettings, s => s.removeOnAndroid || s.removeOnPC))
                {
                    Undo.DestroyObjectImmediate(remover);
                }
            }
        }

        private static bool IsControlledByKeepLists(Component component)
        {
            return component is VRCPhysBone || component is VRCPhysBoneCollider || (component is ContactBase contact && !contact.IsLocalOnly);
        }

        private static void WriteConverterSettings(
            AvatarConverterSettings converterSettings,
            AvatarDynamicsStorage storage,
            VRCPhysBone[] physBonesToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(converterSettings);
            var usesKeepList = storage == AvatarDynamicsStorage.AvatarConverterSettings;
            if (source != null && (source.avatarDynamicsStorage != storage || source.UsesAvatarDynamicsKeepList != usesKeepList))
            {
                // Unity doesn't record a value which is equal to the one of the source prefab as an override, so this
                // instance would lose a part of its settings when the storage of the source prefab is changed later.
                // Recording different values once makes the overrides, and they remain after the actual values are written.
                converterSettings.avatarDynamicsStorage = usesKeepList ? AvatarDynamicsStorage.PlatformComponentRemover : AvatarDynamicsStorage.AvatarConverterSettings;
                SetKeepLists(converterSettings, new VRCPhysBone[0], new VRCPhysBoneCollider[0], new ContactBase[0]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(converterSettings);
            }

            converterSettings.avatarDynamicsStorage = storage;
            SetKeepLists(converterSettings, physBonesToKeep, collidersToKeep, contactsToKeep);
            EditorUtility.SetDirty(converterSettings);

            // Needed when converterSettings lives on a prefab instance (e.g. inside a scene file being
            // migrated as a batch): without this, the changes above are lost on save, since Unity only
            // persists prefab-instance field changes recorded as instance overrides.
            PrefabUtility.RecordPrefabInstancePropertyModifications(converterSettings);
        }

        private static void SetKeepLists(AvatarConverterSettings converterSettings, VRCPhysBone[] physBonesToKeep, VRCPhysBoneCollider[] collidersToKeep, ContactBase[] contactsToKeep)
        {
            converterSettings.physBonesToKeep = CreateKeepList(converterSettings.physBonesToKeep, physBonesToKeep);
            converterSettings.physBoneCollidersToKeep = CreateKeepList(converterSettings.physBoneCollidersToKeep, collidersToKeep);
            converterSettings.contactsToKeep = CreateKeepList(converterSettings.contactsToKeep, contactsToKeep);
        }

        // Nulls out unnecessary elements instead of creating a shorter array. A prefab variant (or a
        // prefab instance anywhere - in a scene, in another project) can override one of these arrays
        // with its own, different, but EQUAL-LENGTH content; Unity only records a per-index override
        // in that case, not an Array.size override. If this prefab's array is later shrunk, that
        // now-out-of-range per-index override is silently dropped by Unity's prefab merge, and the
        // dependent variant/instance's own (unrelated) settings are lost right along with it -
        // even if that variant/instance is never touched by this operation. Keeping the length stable
        // avoids that entirely; HasLegacyAvatarDynamicsSettings already treats an all-null array as
        // "no legacy settings" (KRT.VRCQuestTools.Components.AvatarConverterSettings.HasLegacyAvatarDynamicsSettings),
        // and every consumer of these arrays already filters out nulls.
        // Components which remain in the list keep their indices in order not to add needless overrides.
        private static T[] CreateKeepList<T>(T[] current, T[] componentsToKeep)
            where T : Component
        {
            var rest = componentsToKeep.Where(c => c != null).Distinct().ToList();
            var list = current.Select(c => c != null && rest.Remove(c) ? c : null).ToList();
            for (var i = 0; i < list.Count && rest.Count > 0; i++)
            {
                if (list[i] == null)
                {
                    list[i] = rest[0];
                    rest.RemoveAt(0);
                }
            }

            return list.Concat(rest).ToArray();
        }

        /// <summary>
        /// Applies avatar dynamics settings to PlatformComponentRemover components.
        /// Components not in the keep lists will be configured for Android removal.
        /// </summary>
        /// <param name="avatarDescriptor">Target avatar descriptor.</param>
        /// <param name="providersToKeep">PhysBone providers to keep.</param>
        /// <param name="collidersToKeep">PhysBone colliders to keep.</param>
        /// <param name="contactsToKeep">Contacts to keep.</param>
        internal static void Apply(
            VRC_AvatarDescriptor avatarDescriptor,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep)
        {
            Undo.SetCurrentGroupName(ApplyUndoName);
            var undoGroup = Undo.GetCurrentGroup();

            ApplyCore(avatarDescriptor, providersToKeep, collidersToKeep, contactsToKeep, true);

            Undo.CollapseUndoOperations(undoGroup);
        }

        private static void ApplyCore(
            VRC_AvatarDescriptor avatarDescriptor,
            VRCPhysBoneProviderBase[] providersToKeep,
            VRCPhysBoneCollider[] collidersToKeep,
            ContactBase[] contactsToKeep,
            bool recordUndo)
        {
            var avatarRoot = avatarDescriptor.gameObject;
            var physBonesToKeep = providersToKeep.SelectMany(p => p.GetPhysBones()).ToArray();

            var allPhysBones = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);
            var allColliders = avatarRoot.GetComponentsInChildren<VRCPhysBoneCollider>(true);
            var allContacts = new VRChatAvatar(avatarDescriptor).GetNonLocalContacts();

            var physBonesToRemove = allPhysBones.Except(physBonesToKeep).ToArray();
            var collidersToRemove = allColliders.Except(collidersToKeep).ToArray();
            var contactsToRemove = allContacts.Except(contactsToKeep).ToArray();

            foreach (var component in physBonesToRemove.Cast<Component>().Concat(collidersToRemove).Concat(contactsToRemove))
            {
                var remover = GetOrAddPlatformComponentRemover(component.gameObject, recordUndo);
                if (recordUndo)
                {
                    Undo.RecordObject(remover, ApplyUndoName);
                }

                remover.UpdateComponentSettings();
                var setting = System.Array.Find(remover.componentSettings, s => s.component == component);
                if (setting != null)
                {
                    setting.removeOnAndroid = true;
                }

                EditorUtility.SetDirty(remover);
                PrefabUtility.RecordPrefabInstancePropertyModifications(remover);
            }

            foreach (var component in physBonesToKeep.Cast<Component>().Concat(collidersToKeep).Concat(contactsToKeep))
            {
                var remover = component.gameObject.GetComponent<PlatformComponentRemover>();
                if (remover != null)
                {
                    if (recordUndo)
                    {
                        Undo.RecordObject(remover, ApplyUndoName);
                    }

                    var setting = System.Array.Find(remover.componentSettings, s => s.component == component);
                    if (setting != null)
                    {
                        setting.removeOnAndroid = false;
                    }

                    EditorUtility.SetDirty(remover);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(remover);
                }
            }

            var allRemovers = avatarRoot.GetComponentsInChildren<PlatformComponentRemover>(true);
            foreach (var remover in allRemovers)
            {
                bool hasEffect = System.Array.Exists(remover.componentSettings, s => s.removeOnAndroid || s.removeOnPC);
                if (!hasEffect)
                {
                    if (recordUndo)
                    {
                        Undo.DestroyObjectImmediate(remover);
                    }
                    else
                    {
                        Object.DestroyImmediate(remover);
                    }
                }
            }
        }

        private static PlatformComponentRemover GetOrAddPlatformComponentRemover(GameObject gameObject, bool recordUndo)
        {
            var remover = gameObject.GetComponent<PlatformComponentRemover>();
            if (remover == null)
            {
                remover = recordUndo ? Undo.AddComponent<PlatformComponentRemover>(gameObject) : gameObject.AddComponent<PlatformComponentRemover>();
            }

            return remover;
        }
    }
}
