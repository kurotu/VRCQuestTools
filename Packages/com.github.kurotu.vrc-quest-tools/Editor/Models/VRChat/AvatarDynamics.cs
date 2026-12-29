// <copyright file="AvatarDynamics.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Utils;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace KRT.VRCQuestTools.Models.VRChat
{
    /// <summary>
    /// Avatar Dynamics.
    /// </summary>
    internal static class AvatarDynamics
    {
        /// <summary>
        /// Calculate performance stats for Avatar Dynamics.
        /// </summary>
        /// <param name="root">Avatar root object (VRCAvatarDescriptor).</param>
        /// <param name="physbones">PhysBone providers.</param>
        /// <param name="colliders">PhysBoneCollider GameObjects.</param>
        /// <param name="contacts">ContactSender and ContactReceiver GameObjects.</param>
        /// <returns>Calculated performance stats.</returns>
        internal static PerformanceStats CalculatePerformanceStats(
            GameObject root,
            VRCPhysBoneProviderBase[] physbones,
            VRCPhysBoneCollider[] colliders,
            ContactBase[] contacts)
        {
            var vrcPhysBones = physbones.Select(pb => pb.Component as VRCPhysBone).Where(pb => pb != null).ToArray();
            return CalculatePerformanceStats(root, vrcPhysBones, colliders, contacts);
        }

        /// <summary>
        /// Calculate performance stats for Avatar Dynamics.
        /// </summary>
        /// <param name="root">Avatar root object (VRCAvatarDescriptor).</param>
        /// <param name="physbones">PhysBone GameObjects.</param>
        /// <param name="colliders">PhysBoneCollider GameObjects.</param>
        /// <param name="contacts">ContactSender and ContactReceiver GameObjects.</param>
        /// <param name="removedTransforms">Transforms which will be removed from the avatar before upload. They are treated as if they don't exist.</param>
        /// <returns>Calculated performance stats.</returns>
        internal static PerformanceStats CalculatePerformanceStats(
            GameObject root,
            VRCPhysBone[] physbones,
            VRCPhysBoneCollider[] colliders,
            ContactBase[] contacts,
            HashSet<Transform> removedTransforms = null)
        {
            removedTransforms = removedTransforms ?? new HashSet<Transform>();
            physbones = ExcludeRemovedComponents(physbones, removedTransforms);
            colliders = ExcludeRemovedComponents(colliders, removedTransforms);
            contacts = ExcludeRemovedComponents(contacts, removedTransforms);

            return new PerformanceStats()
            {
                PhysBonesCount = CalculatePhysBonesCount(root, physbones),
                PhysBonesTransformCount = CalculatePhysBonesTransformCount(root, physbones, removedTransforms),
                PhysBonesColliderCount = CalculatePhysBonesColliderCount(root, physbones, colliders),
                PhysBonesCollisionCheckCount = CalculatePhysBonesCollisionCheckCount(root, physbones, colliders, removedTransforms),
                ContactsCount = CalculateContactsCount(root, contacts),
            };
        }

        private static T[] ExcludeRemovedComponents<T>(T[] components, HashSet<Transform> removedTransforms)
            where T : Component
        {
            return components.Where(c => c != null && !removedTransforms.Contains(c.transform)).ToArray();
        }

        private static int CalculatePhysBonesCount(GameObject root, VRCPhysBone[] physbones)
        {
            return GetActualPhysBones(root, physbones).Count();
        }

        private static int CalculatePhysBonesTransformCount(GameObject root, VRCPhysBone[] physbones, HashSet<Transform> removedTransforms)
        {
            // exclude editor only physbones
            var actual = GetActualPhysBones(root, physbones);
            return actual.Sum(pb => CalculatePhysBoneTransformCount(pb, removedTransforms));
        }

        private static int CalculatePhysBonesColliderCount(GameObject root, VRCPhysBone[] physbones, VRCPhysBoneCollider[] colliders)
        {
            var actualPbs = GetActualPhysBones(root, physbones);
            var actual = colliders.Where((collider) =>
            {
                return actualPbs.FirstOrDefault(pb => IsColliderReferencedByPhysBone(collider, pb)) != null;
            });
            return actual.Count();
        }

        private static int CalculatePhysBonesCollisionCheckCount(GameObject root, VRCPhysBone[] physbones, VRCPhysBoneCollider[] colliders, HashSet<Transform> removedTransforms)
        {
            // exclude editor only physbones
            var actualPbs = physbones.Where((obj) => !VRCSDKUtility.IsEditorOnlyInHierarchy(root, obj.gameObject));
            var collisions = actualPbs.Select((pb) =>
            {
                var transformCount = CalculatePhysBoneTransformCount(pb, removedTransforms) - 1; // ignore itself.
                var rootTrans = GetRootTransform(pb, removedTransforms);

                var multiChildRoots = rootTrans.GetComponentsInChildren<Transform>(true)
                    .Where(t => !removedTransforms.Contains(t))
                    .Where(t => !VRCSDKUtility.IsEditorOnlyInHierarchy(root, t.gameObject))
                    .Where(t => IsMultiChildRoot(pb, t, removedTransforms))
                    .ToArray();
                transformCount -= multiChildRoots.Sum(t => GetRemainingChildren(t, removedTransforms).Length);

                if (pb.multiChildType != VRCPhysBoneBase.MultiChildType.Ignore)
                {
                    transformCount += multiChildRoots.Length;
                }

                if (pb.endpointPosition.magnitude > 0)
                {
                    var ignore = pb.ignoreTransforms.ToArray();
                    var endpoints = rootTrans.GetComponentsInChildren<Transform>(true)
                        .Where(t => !removedTransforms.Contains(t))
                        .Where(t => GetRemainingChildren(t, removedTransforms).Length == 0)
                        .Where(t => !IsIgnoredTransform(t, ignore))
                        .Where(t => !VRCSDKUtility.IsEditorOnlyInHierarchy(root, t.gameObject));
                    transformCount += endpoints.Count();
                }

                var colliderCount = pb.colliders
                    .Distinct()
                    .Where(c => c != null)
                    .Where(c => colliders.FirstOrDefault(cc => cc == c) != null)
                    .Count();
                return transformCount * colliderCount;
            });
            return collisions.Sum();
        }

        private static int CalculateContactsCount(GameObject root, ContactBase[] contacts)
        {
            // EditorOnly contacts are removed on upload, so they don't affect the actual performance rank.
            // VRCSDK before 3.11.0-beta.2 counts them unless patched (e.g. by VRCFury).
            return contacts
                .Where(c => !VRCSDKUtility.IsEditorOnlyInHierarchy(root, c.gameObject))
                .Count(c => !c.IsLocalOnly);
        }

        private static VRCPhysBone[] GetActualPhysBones(GameObject root, VRCPhysBone[] physbones)
        {
            // exclude editor only physbones
            return physbones.Where(obj => !VRCSDKUtility.IsEditorOnlyInHierarchy(root, obj.gameObject)).ToArray();
        }

        private static bool IsColliderReferencedByPhysBone(VRCPhysBoneCollider collider, VRCPhysBone physBone)
        {
            return physBone.colliders.Contains(collider);
        }

        private static bool IsIgnoredTransform(Transform transform, Transform[] ignoreTransforms)
        {
            ignoreTransforms
                .Where(t => t != null)
                .SelectMany(t => t.GetComponentsInChildren<Transform>(true))
                .ToArray();
            return ignoreTransforms.Contains(transform);
        }

        private static bool IsMultiChildRoot(VRCPhysBone physBone, Transform transform, HashSet<Transform> removedTransforms)
        {
            var children = GetRemainingChildren(transform, removedTransforms);
            if (children.Length <= 1)
            {
                return false;
            }

            return children.Where(t => !IsIgnoredTransform(t, physBone.ignoreTransforms.ToArray())).Count() > 1;
        }

        private static Transform[] GetRemainingChildren(Transform transform, HashSet<Transform> removedTransforms)
        {
            return transform.Cast<Transform>().Where(t => !removedTransforms.Contains(t)).ToArray();
        }

        private static Transform GetRootTransform(VRCPhysBone physbone, HashSet<Transform> removedTransforms)
        {
            // The reference to a removed transform becomes null, then PhysBone uses its own transform.
            return physbone.rootTransform == null || removedTransforms.Contains(physbone.rootTransform)
                ? physbone.gameObject.transform
                : physbone.rootTransform;
        }

        private static int CalculatePhysBoneTransformCount(VRCPhysBone physbone, HashSet<Transform> removedTransforms)
        {
            var rootTransform = GetRootTransform(physbone, removedTransforms);
            return CountChildrenRecursive(rootTransform, physbone.ignoreTransforms.ToArray(), removedTransforms) + 1; // count root itself.
        }

        private static int CountChildrenRecursive(Transform transform, Transform[] ignoreTransforms, HashSet<Transform> removedTransforms)
        {
            var count = 0;
            foreach (var child in GetRemainingChildren(transform, removedTransforms))
            {
                if (ignoreTransforms.Contains(child))
                {
                    continue;
                }
                count++;
                count += CountChildrenRecursive(child, ignoreTransforms, removedTransforms);
            }
            return count;
        }

        /// <summary>
        /// Performance stats for Avatar Dynamics.
        /// </summary>
        internal class PerformanceStats
        {
            /// <summary>
            /// PhysBones Components count.
            /// </summary>
            internal int PhysBonesCount;

            /// <summary>
            /// PhysBones Affected Transforms count.
            /// </summary>
            internal int PhysBonesTransformCount;

            /// <summary>
            /// PhysBonesColliders Components count.
            /// </summary>
            internal int PhysBonesColliderCount;

            /// <summary>
            /// PhysBones Collision Check count.
            /// </summary>
            internal int PhysBonesCollisionCheckCount;

            /// <summary>
            /// Avatar Dynamics Contacts count.
            /// </summary>
            internal int ContactsCount;
        }
    }
}
