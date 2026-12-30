// <copyright file="AvatarDynamicsKeepListPassTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.VRChat;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Tests for <see cref="AvatarDynamicsKeepListPass"/> driven through NDMF's <see cref="BuildContext"/>.
    /// </summary>
    public class AvatarDynamicsKeepListPassTests
    {
        private NdmfTestAvatarBuilder builder;
        private AvatarConverterSettings settings;
        private VRCPhysBone kept;

        /// <summary>
        /// Creates an avatar which keeps only one of two PhysBones.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            builder = new NdmfTestAvatarBuilder();
            builder.Root.AddComponent<PlatformTargetSettings>().buildTarget = Models.BuildTarget.Android;
            kept = AddChild<VRCPhysBone>("Kept");
            var collider = AddChild<VRCPhysBoneCollider>("Collider");
            kept.colliders.Add(collider);
            AddChild<VRCPhysBone>("Unlisted");
            AddChild<ContactReceiver>("Contact");
            AddChild<ContactReceiver>("LocalContact").localOnly = true;

            settings = builder.Root.AddComponent<AvatarConverterSettings>();
            settings.avatarDynamicsStorage = AvatarDynamicsStorage.AvatarConverterSettings;
            settings.physBonesToKeep = new[] { kept, null };
        }

        /// <summary>
        /// Cleans up objects created during the test.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            builder.Destroy();
        }

        /// <summary>
        /// Components not in the lists are removed except for local contacts.
        /// Settings of version 2.x, whose serialized storage is the default value, work in the same way.
        /// </summary>
        /// <param name="storage">Serialized storage.</param>
        [TestCase(AvatarDynamicsStorage.AvatarConverterSettings)]
        [TestCase(AvatarDynamicsStorage.PlatformComponentRemover)]
        public void Execute_RemovesUnlistedComponents(AvatarDynamicsStorage storage)
        {
            settings.avatarDynamicsStorage = storage;
            Run();

            CollectionAssert.AreEquivalent(new[] { "Kept", "LocalContact" }, RemainingNames());
            Assert.IsTrue(ReferenceEquals(kept.colliders[0], null));
        }

        /// <summary>
        /// Components generated after the pass survive the conversion.
        /// </summary>
        /// <param name="storage">Serialized storage.</param>
        [TestCase(AvatarDynamicsStorage.AvatarConverterSettings)]
        [TestCase(AvatarDynamicsStorage.PlatformComponentRemover)]
        public void Conversion_KeepsComponentsGeneratedAfterPass(AvatarDynamicsStorage storage)
        {
            settings.avatarDynamicsStorage = storage;
            Run();
            AddChild<VRCPhysBone>("Generated");

            void Convert() => VRCQuestTools.AvatarConverter.ConvertForQuestInPlace(
                new VRChatAvatar(builder.AvatarDescriptor),
                VRCQuestTools.ComponentRemover,
                false,
                null,
                new AvatarConverter.ProgressCallback());

            if (ModularAvatarUtility.IsLegacyVersion())
            {
                // The conversion refuses to run with unsupported Modular Avatar.
                Assert.Throws<LegacyPackageException>(Convert);
                return;
            }

            Convert();

            CollectionAssert.AreEquivalent(new[] { "Kept", "LocalContact", "Generated" }, RemainingNames());
        }

        /// <summary>
        /// Nothing is removed for PC.
        /// </summary>
        [Test]
        public void Execute_DoesNothing_ForPC()
        {
            builder.Root.GetComponent<PlatformTargetSettings>().buildTarget = Models.BuildTarget.PC;
            Run();
            Assert.AreEqual(5, RemainingNames().Length);
        }

        /// <summary>
        /// Nothing is removed when the removal is turned off.
        /// </summary>
        [Test]
        public void Execute_DoesNothing_WhenRemovalIsTurnedOff()
        {
            settings.removeAvatarDynamics = false;
            Run();
            Assert.AreEqual(5, RemainingNames().Length);
        }

        /// <summary>
        /// Nothing is removed when the avatar doesn't use the lists.
        /// </summary>
        [Test]
        public void Execute_DoesNothing_WithoutKeepList()
        {
            settings.avatarDynamicsStorage = AvatarDynamicsStorage.PlatformComponentRemover;
            settings.physBonesToKeep = new VRCPhysBone[0];
            Run();
            Assert.AreEqual(5, RemainingNames().Length);
        }

        private void Run()
        {
            AvatarDynamicsKeepListPass.Instance.RunForTest(new BuildContext(builder.Root, null));
        }

        private string[] RemainingNames()
        {
            return builder.Root.GetComponentsInChildren<Component>(true)
                .Where(c => c is VRCPhysBone || c is VRCPhysBoneCollider || c is ContactBase)
                .Select(c => c.name)
                .ToArray();
        }

        private T AddChild<T>(string name)
            where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(builder.Root.transform, false);
            return child.AddComponent<T>();
        }
    }
}
