// <copyright file="AvatarDynamicsSettingsUtilityTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.VRChat;
using KRT.VRCQuestTools.ViewModels;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Tests for the storage of Avatar Dynamics settings (issue #352).
    /// </summary>
    public class AvatarDynamicsSettingsUtilityTests : KRT.VRCQuestTools.TestUtilities.IsolatedEditorSceneTest
    {
        private string testFolder;
        private GameObject root;
        private AvatarConverterSettings settings;

        /// <summary>
        /// Creates an avatar with three PhysBones, a collider and a contact.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            var folderName = $"VQT_StorageTests_{Guid.NewGuid():N}";
            testFolder = $"Assets/{folderName}";
            AssetDatabase.CreateFolder("Assets", folderName);

            root = new GameObject("Avatar");
            root.transform.SetParent(TestRoot.transform);
            var descriptor = root.AddComponent<VRCAvatarDescriptor>();
            descriptor.baseAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
            descriptor.specialAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
            settings = root.AddComponent<AvatarConverterSettings>();
            AddChild<VRCPhysBone>("A");
            AddChild<VRCPhysBone>("B");
            AddChild<VRCPhysBone>("C");
            AddChild<VRCPhysBoneCollider>("Collider");
            AddChild<ContactReceiver>("Contact");
        }

        /// <summary>
        /// Deletes prefabs created by the test.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(testFolder);
        }

        /// <summary>
        /// A new component marks what to remove by PlatformComponentRemover.
        /// </summary>
        [Test]
        public void DefaultStorage_IsPlatformComponentRemover()
        {
            Assert.AreEqual(AvatarDynamicsStorage.PlatformComponentRemover, settings.avatarDynamicsStorage);
            Assert.IsFalse(settings.UsesAvatarDynamicsKeepList);
            Assert.IsFalse(settings.HasLegacyAvatarDynamicsSettings);
        }

        /// <summary>
        /// Data of version 2.x uses the keep lists without migration.
        /// </summary>
        [Test]
        public void LegacySettings_UseKeepList()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A") };

            Assert.IsTrue(settings.UsesAvatarDynamicsKeepList);
            Assert.IsTrue(settings.HasLegacyAvatarDynamicsSettings);
            AssertKept(settings, "A");
        }

        /// <summary>
        /// Changing the storage back and forth preserves which components are kept, and leaves no needless PlatformComponentRemover.
        /// </summary>
        [Test]
        public void ChangeStorage_RoundTrip_PreservesSelection()
        {
            Save(settings, "A", "Collider");
            Assert.AreEqual(3, Removers(root).Length, "B, C and Contact");

            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.AvatarConverterSettings);
            Assert.IsTrue(settings.UsesAvatarDynamicsKeepList);
            Assert.IsFalse(settings.HasLegacyAvatarDynamicsSettings);
            Assert.IsEmpty(Removers(root));
            AssertKept(settings, "A", "Collider");

            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.PlatformComponentRemover);
            Assert.IsFalse(settings.UsesAvatarDynamicsKeepList);
            Assert.AreEqual(3, Removers(root).Length);
            AssertKept(settings, "A", "Collider");
        }

        /// <summary>
        /// Undo restores both the lists and the PlatformComponentRemover components.
        /// </summary>
        [Test]
        public void ChangeStorage_CanBeUndone()
        {
            Save(settings, "A");
            Undo.IncrementCurrentGroup();
            var removerCount = Removers(root).Length;

            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.AvatarConverterSettings);
            Undo.PerformUndo();

            Assert.IsFalse(settings.UsesAvatarDynamicsKeepList);
            Assert.AreEqual(removerCount, Removers(root).Length);
            AssertKept(settings, "A");
        }

        /// <summary>
        /// Settings for other components and platforms in PlatformComponentRemover remain.
        /// </summary>
        [Test]
        public void ChangeStorage_ToKeepList_PreservesOtherRemovals()
        {
            var bone = Bone(root, "A");
            var light = bone.gameObject.AddComponent<Light>();
            var remover = bone.gameObject.AddComponent<PlatformComponentRemover>();
            remover.componentSettings = new[]
            {
                new PlatformComponentRemoverItem { component = bone, removeOnPC = true, removeOnAndroid = true },
                new PlatformComponentRemoverItem { component = light, removeOnAndroid = true },
            };

            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.AvatarConverterSettings);

            Assert.IsTrue(remover != null);
            Assert.IsTrue(remover.componentSettings[0].removeOnPC);
            Assert.IsFalse(remover.componentSettings[0].removeOnAndroid);
            Assert.IsTrue(remover.componentSettings[1].removeOnAndroid);
            AssertKept(settings, "B", "C", "Collider", "Contact");
        }

        /// <summary>
        /// Nothing was removed when the checkbox was turned off, so everything is kept after changing the storage.
        /// </summary>
        [Test]
        public void ChangeStorage_WhenRemovalIsTurnedOff_KeepsEverything()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A") };
            settings.removeAvatarDynamics = false;

            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.PlatformComponentRemover);

            Assert.IsEmpty(Removers(root));
            AssertKept(settings, "A", "B", "C", "Collider", "Contact");
        }

        /// <summary>
        /// An empty selection is a valid setting which removes everything.
        /// </summary>
        [Test]
        public void Save_KeepNothing_StaysInKeepList()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A") };

            Save(settings);

            Assert.IsTrue(settings.UsesAvatarDynamicsKeepList);
            Assert.IsEmpty(Removers(root));
            AssertKept(settings);
        }

        /// <summary>
        /// Lists are never shortened, and components which remain in the lists don't move.
        /// </summary>
        [Test]
        public void Save_KeepsLengthAndIndices()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A"), Bone(root, "B"), null };

            Save(settings, "B");
            CollectionAssert.AreEqual(new[] { null, Bone(root, "B"), null }, settings.physBonesToKeep);

            Save(settings, "C", "B");
            CollectionAssert.AreEqual(new[] { Bone(root, "C"), Bone(root, "B"), null }, settings.physBonesToKeep);
        }

        /// <summary>
        /// Selecting a component clears its removal by PlatformComponentRemover because both are applied.
        /// </summary>
        [Test]
        public void Save_ClearsConflictingRemoval()
        {
            var bone = Bone(root, "A");
            settings.avatarDynamicsStorage = AvatarDynamicsStorage.AvatarConverterSettings;
            settings.physBonesToKeep = new[] { bone, Bone(root, "B") };
            foreach (var name in new[] { "A", "C" })
            {
                var remover = Bone(root, name).gameObject.AddComponent<PlatformComponentRemover>();
                remover.componentSettings = new[] { new PlatformComponentRemoverItem { component = Bone(root, name), removeOnAndroid = true } };
            }
            Assert.IsTrue(AvatarDynamicsSettingsUtility.HasConflictWithPlatformComponentRemovers(settings));
            AssertKept(settings, "B");

            Save(settings, "A", "B");

            Assert.IsFalse(AvatarDynamicsSettingsUtility.HasConflictWithPlatformComponentRemovers(settings));
            AssertKept(settings, "A", "B");
            Assert.AreEqual("C", Removers(root).Single().name, "Removal of unlisted components set by the user is left as is");
        }

        /// <summary>
        /// PlatformComponentRemover components in the source prefab are not removed from the instance.
        /// </summary>
        [Test]
        public void ChangeStorage_ToKeepList_DoesNotRemoveComponentsOfSourcePrefab()
        {
            Save(settings, "A", "B", "Collider", "Contact");
            var instance = SaveAndInstantiate("Base", out _);
            var instanceSettings = instance.GetComponent<AvatarConverterSettings>();
            Save(instanceSettings, "A", "Collider", "Contact");
            Assert.AreEqual(2, Removers(instance).Length);

            AvatarDynamicsSettingsUtility.ChangeStorage(instanceSettings, AvatarDynamicsStorage.AvatarConverterSettings);

            Assert.IsEmpty(PrefabUtility.GetRemovedComponents(instance));
            Assert.IsEmpty(PrefabUtility.GetAddedComponents(instance));
            Assert.AreEqual("C", Removers(instance).Single().name);
            AssertKept(instanceSettings, "A", "Collider", "Contact");
        }

        /// <summary>
        /// The instance keeps its own lists when the source prefab with the same version 2.x data is migrated later.
        /// </summary>
        [Test]
        public void Save_InstanceOfLegacyPrefab_SurvivesMigrationOfSource()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A"), Bone(root, "B") };
            var instance = SaveAndInstantiate("Base", out var path);
            var instanceSettings = instance.GetComponent<AvatarConverterSettings>();
            Save(instanceSettings, "A", "B");

            var result = AvatarDynamicsMigrationUtility.Migrate(new[] { AvatarDynamicsMigrationTarget.ForProjectPrefab(path) });

            Assert.AreEqual(1, result.MigratedCount);
            Assert.AreEqual(AvatarDynamicsStorage.AvatarConverterSettings, instanceSettings.avatarDynamicsStorage);
            AssertKept(instanceSettings, "A", "B");
        }

        /// <summary>
        /// The instance stays with PlatformComponentRemover when the source prefab with version 2.x data gets the explicit storage later.
        /// </summary>
        [Test]
        public void ChangeStorage_InstanceOfLegacyPrefab_IsNotAffectedByStorageOfSource()
        {
            settings.physBonesToKeep = new[] { Bone(root, "A"), Bone(root, "B") };
            var instance = SaveAndInstantiate("Base", out var path);
            var instanceSettings = instance.GetComponent<AvatarConverterSettings>();
            AvatarDynamicsSettingsUtility.ChangeStorage(instanceSettings, AvatarDynamicsStorage.PlatformComponentRemover);

            var contents = PrefabUtility.LoadPrefabContents(path);
            contents.GetComponent<AvatarConverterSettings>().avatarDynamicsStorage = AvatarDynamicsStorage.AvatarConverterSettings;
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);

            Assert.IsFalse(instanceSettings.UsesAvatarDynamicsKeepList);
            AssertKept(instanceSettings, "A", "B");
        }

        /// <summary>
        /// Instances inherit the storage and the lists as long as they don't have their own settings.
        /// </summary>
        [Test]
        public void ChangeStorage_OfSourcePrefab_IsInheritedByInstance()
        {
            Save(settings, "A");
            AvatarDynamicsSettingsUtility.ChangeStorage(settings, AvatarDynamicsStorage.AvatarConverterSettings);
            var instance = SaveAndInstantiate("Base", out _);
            var instanceSettings = instance.GetComponent<AvatarConverterSettings>();

            Assert.IsTrue(instanceSettings.UsesAvatarDynamicsKeepList);
            Save(instanceSettings, "A");

            Assert.IsFalse(PrefabUtility.GetPropertyModifications(instance).Any(m => m.target is AvatarConverterSettings), "Saving the same settings must not add overrides");
        }

        /// <summary>
        /// The manual conversion applies both the keep lists and PlatformComponentRemover when the storage is chosen explicitly,
        /// but only the lists for settings of version 2.x.
        /// </summary>
        /// <param name="storage">Serialized storage.</param>
        /// <param name="expected">Name of the PhysBones to remain.</param>
        [TestCase(AvatarDynamicsStorage.AvatarConverterSettings, "A")]
        [TestCase(AvatarDynamicsStorage.PlatformComponentRemover, "A,B")]
        public void ManualConversion_RemovesComponentsNotInKeepList(AvatarDynamicsStorage storage, string expected)
        {
            settings.avatarDynamicsStorage = storage;
            settings.physBonesToKeep = new[] { Bone(root, "A"), Bone(root, "B") };
            var remover = Bone(root, "B").gameObject.AddComponent<PlatformComponentRemover>();
            remover.componentSettings = new[] { new PlatformComponentRemoverItem { component = Bone(root, "B"), removeOnAndroid = true } };

            void Convert() => VRCQuestTools.AvatarConverter.ConvertForQuestInPlace(
                new VRChatAvatar(settings.AvatarDescriptor),
                VRCQuestTools.ComponentRemover,
                true,
                testFolder,
                new AvatarConverter.ProgressCallback());

            if (ModularAvatarUtility.IsLegacyVersion())
            {
                // The conversion refuses to run with unsupported Modular Avatar.
                Assert.Throws<LegacyPackageException>(Convert);
                return;
            }

            Convert();

            Assert.AreEqual(expected, string.Join(",", root.GetComponentsInChildren<VRCPhysBone>(true).Select(p => p.name)));
            Assert.IsEmpty(root.GetComponentsInChildren<VRCPhysBoneCollider>(true));
            Assert.IsEmpty(root.GetComponentsInChildren<ContactBase>(true));
        }

        /// <summary>
        /// PhysBones Remover reflects the lists and saves the selection to them.
        /// </summary>
        [Test]
        public void PhysBonesRemover_UsesKeepList()
        {
            settings.avatarDynamicsStorage = AvatarDynamicsStorage.AvatarConverterSettings;
            settings.physBonesToKeep = new[] { Bone(root, "A") };
            var model = new PhysBonesRemoveViewModel();

            model.SelectAvatar(settings.AvatarDescriptor);
            Assert.IsTrue(model.UsesAvatarDynamicsKeepList);
            CollectionAssert.AreEqual(new[] { "A" }, model.PhysBoneProvidersToKeep.Select(p => p.GameObject.name));
            Assert.IsEmpty(model.PhysBoneCollidersToKeep);
            Assert.IsEmpty(model.ContactsToKeep);

            model.SelectAllPhysBoneProviders(true);
            model.SaveSettings();
            Assert.IsEmpty(Removers(root));
            AssertKept(settings, "A", "B", "C");
        }

        private static VRCPhysBone Bone(GameObject avatar, string name)
        {
            return avatar.transform.Find(name).GetComponent<VRCPhysBone>();
        }

        private static PlatformComponentRemover[] Removers(GameObject avatar)
        {
            return avatar.GetComponentsInChildren<PlatformComponentRemover>(true);
        }

        private static void Save(AvatarConverterSettings target, params string[] namesToKeep)
        {
            var objects = namesToKeep.Select(n => target.transform.Find(n)).ToArray();
            AvatarDynamicsSettingsUtility.Save(
                target,
                objects.SelectMany(o => o.GetComponents<VRCPhysBone>()).Select(p => (VRCPhysBoneProviderBase)new VRCPhysBoneProvider(p)).ToArray(),
                objects.SelectMany(o => o.GetComponents<VRCPhysBoneCollider>()).ToArray(),
                objects.SelectMany(o => o.GetComponents<ContactBase>()).ToArray());
        }

        private static void AssertKept(AvatarConverterSettings target, params string[] expectedNames)
        {
            var (providers, colliders, contacts) = AvatarDynamicsSettingsUtility.GetComponentsToKeep(target);
            var names = providers.Select(p => p.GameObject.name)
                .Concat(colliders.Select(c => c.name))
                .Concat(contacts.Select(c => c.name));
            CollectionAssert.AreEquivalent(expectedNames, names);
        }

        private void AddChild<T>(string name)
            where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform);
            child.AddComponent<T>();
        }

        private GameObject SaveAndInstantiate(string assetName, out string path)
        {
            path = $"{testFolder}/{assetName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), TestRoot.scene);
            instance.transform.SetParent(TestRoot.transform);
            return instance;
        }
    }
}
