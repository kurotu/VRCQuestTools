// <copyright file="VRChatAvatarPerformanceTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.TestUtilities;
using NUnit.Framework;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;

namespace KRT.VRCQuestTools.Models.VRChat
{
    /// <summary>
    /// Tests for performance estimation of <see cref="VRChatAvatar"/> with <see cref="PlatformGameObjectRemover"/>.
    /// </summary>
    public class VRChatAvatarPerformanceTests : IsolatedEditorSceneTest
    {
        private GameObject avatarRoot;

        /// <summary>
        /// Creates an avatar root.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            avatarRoot = new GameObject("TestAvatar");
            avatarRoot.transform.SetParent(TestRoot.transform);
            avatarRoot.AddComponent<VRCAvatarDescriptor>();
        }

        /// <summary>
        /// Components on a removed object and its descendants are not counted.
        /// </summary>
        [Test]
        public void EstimatePerformanceStats_ExcludesComponentsUnderRemovedGameObject()
        {
            var collider = CreateObject("Collider", avatarRoot).AddComponent<VRCPhysBoneCollider>();
            CreatePhysBone("Kept", avatarRoot, 2, collider);
            CreateObject("KeptContact", avatarRoot).AddComponent<ContactReceiver>();

            var removed = CreateObject("Removed", avatarRoot);
            AddRemover(removed, removeOnAndroid: true, removeOnPC: false);
            CreatePhysBone("RemovedBone", removed, 3, collider);
            CreateObject("RemovedContact", removed).AddComponent<ContactReceiver>();

            var stats = Estimate(isMobile: true);

            Assert.AreEqual(1, stats.physBone.Value.componentCount);
            Assert.AreEqual(3, stats.physBone.Value.transformCount);
            Assert.AreEqual(1, stats.physBone.Value.colliderCount);
            Assert.AreEqual(2, stats.physBone.Value.collisionCheckCount);
            Assert.AreEqual(1, stats.contactCount.Value);
            AssertMatchesActualStatsAfterRemoval(stats);
        }

        /// <summary>
        /// Colliders on a removed object are not counted even when a remaining PhysBone refers to them.
        /// </summary>
        [Test]
        public void EstimatePerformanceStats_ExcludesRemovedColliderReferencedByKeptPhysBone()
        {
            var keptCollider = CreateObject("KeptCollider", avatarRoot).AddComponent<VRCPhysBoneCollider>();
            var removed = CreateObject("Removed", avatarRoot);
            AddRemover(removed, removeOnAndroid: true, removeOnPC: false);
            var removedCollider = CreateObject("RemovedCollider", removed).AddComponent<VRCPhysBoneCollider>();
            CreatePhysBone("Kept", avatarRoot, 2, keptCollider, removedCollider);

            var stats = Estimate(isMobile: true);

            Assert.AreEqual(1, stats.physBone.Value.colliderCount);
            Assert.AreEqual(2, stats.physBone.Value.collisionCheckCount);
            AssertMatchesActualStatsAfterRemoval(stats);
        }

        /// <summary>
        /// Removed transforms in the bone chain of a remaining PhysBone are not counted.
        /// </summary>
        /// <param name="multiChildType">Multi child type of the PhysBone.</param>
        /// <param name="hasEndpoint">Whether the PhysBone has an endpoint position.</param>
        [Test]
        public void EstimatePerformanceStats_ExcludesRemovedTransformsOfKeptPhysBone(
            [Values(VRCPhysBoneBase.MultiChildType.Ignore, VRCPhysBoneBase.MultiChildType.First)] VRCPhysBoneBase.MultiChildType multiChildType,
            [Values(false, true)] bool hasEndpoint)
        {
            var collider = CreateObject("Collider", avatarRoot).AddComponent<VRCPhysBoneCollider>();
            var physBone = CreatePhysBone("Kept", avatarRoot, 2, collider);
            physBone.multiChildType = multiChildType;
            physBone.endpointPosition = hasEndpoint ? Vector3.up : Vector3.zero;

            // The PhysBone root has two children only before removal.
            var removedBranch = CreateObject("RemovedBranch", physBone.gameObject);
            CreateObject("RemovedLeaf", removedBranch);
            AddRemover(removedBranch, removeOnAndroid: true, removeOnPC: false);

            // The end of the kept chain has a child only before removal.
            var tip = physBone.transform.GetChild(0).GetChild(0).gameObject;
            AddRemover(CreateObject("RemovedTip", tip), removeOnAndroid: true, removeOnPC: false);

            var stats = Estimate(isMobile: true);

            Assert.AreEqual(3, stats.physBone.Value.transformCount);
            AssertMatchesActualStatsAfterRemoval(stats);
        }

        /// <summary>
        /// A remaining PhysBone uses its own transform when its root transform is removed.
        /// </summary>
        [Test]
        public void EstimatePerformanceStats_UsesOwnTransformWhenRootTransformIsRemoved()
        {
            var removed = CreateObject("Removed", avatarRoot);
            AddRemover(removed, removeOnAndroid: true, removeOnPC: false);
            CreateChain(removed, 4);
            CreatePhysBone("Kept", avatarRoot, 1).rootTransform = removed.transform;

            var stats = Estimate(isMobile: true);

            Assert.AreEqual(2, stats.physBone.Value.transformCount);
            AssertMatchesActualStatsAfterRemoval(stats);
        }

        /// <summary>
        /// Only the setting for the estimated platform is used.
        /// </summary>
        /// <param name="removeOnAndroid">Whether the object is removed on mobile.</param>
        /// <param name="removeOnPC">Whether the object is removed on PC.</param>
        /// <param name="isMobile">Whether to estimate for mobile.</param>
        /// <param name="expected">Expected PhysBone count.</param>
        [TestCase(true, false, true, 0)]
        [TestCase(true, false, false, 1)]
        [TestCase(false, true, true, 1)]
        [TestCase(false, true, false, 0)]
        [TestCase(false, false, true, 1)]
        public void EstimatePerformanceStats_UsesSettingOfEstimatedPlatform(bool removeOnAndroid, bool removeOnPC, bool isMobile, int expected)
        {
            var physBone = CreatePhysBone("Bone", avatarRoot, 1);
            AddRemover(physBone.gameObject, removeOnAndroid, removeOnPC);

            var stats = Estimate(isMobile);

            Assert.AreEqual(expected, stats.physBone.Value.componentCount);
        }

        private static GameObject CreateObject(string name, GameObject parent)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            return obj;
        }

        private static void CreateChain(GameObject parent, int length)
        {
            for (var i = 0; i < length; i++)
            {
                parent = CreateObject($"Bone{i}", parent);
            }
        }

        private static VRCPhysBone CreatePhysBone(string name, GameObject parent, int childCount, params VRCPhysBoneCollider[] colliders)
        {
            var obj = CreateObject(name, parent);
            CreateChain(obj, childCount);
            var physBone = obj.AddComponent<VRCPhysBone>();
            physBone.colliders = new List<VRCPhysBoneColliderBase>(colliders);
            return physBone;
        }

        private static void AddRemover(GameObject obj, bool removeOnAndroid, bool removeOnPC)
        {
            var remover = obj.AddComponent<PlatformGameObjectRemover>();
            remover.removeOnAndroid = removeOnAndroid;
            remover.removeOnPC = removeOnPC;
        }

        private AvatarPerformanceStats Estimate(bool isMobile)
        {
            var avatar = new VRChatAvatar(avatarRoot.GetComponent<VRCAvatarDescriptor>());
            return avatar.EstimatePerformanceStats(avatar.GetPhysBones(), avatar.GetPhysBoneColliders(), avatar.GetNonLocalContacts(), isMobile);
        }

        private void AssertMatchesActualStatsAfterRemoval(AvatarPerformanceStats estimated)
        {
            foreach (var remover in avatarRoot.GetComponentsInChildren<PlatformGameObjectRemover>(true))
            {
                if (remover != null && remover.removeOnAndroid)
                {
                    Object.DestroyImmediate(remover.gameObject);
                }
            }

            var actual = new AvatarPerformanceStats(true);
            AvatarPerformance.CalculatePerformanceStats(avatarRoot.name, avatarRoot, actual, true);

            Assert.AreEqual(actual.physBone.Value.componentCount, estimated.physBone.Value.componentCount, "PhysBones count is different from SDK.");
            Assert.AreEqual(actual.physBone.Value.transformCount, estimated.physBone.Value.transformCount, "PhysBones transform count is different from SDK.");
            Assert.AreEqual(actual.physBone.Value.colliderCount, estimated.physBone.Value.colliderCount, "PhysBone colliders count is different from SDK.");
            Assert.AreEqual(actual.physBone.Value.collisionCheckCount, estimated.physBone.Value.collisionCheckCount, "PhysBones collision check count is different from SDK.");
            Assert.AreEqual(actual.contactCount.Value, estimated.contactCount.Value, "Contacts count is different from SDK.");
        }
    }
}
