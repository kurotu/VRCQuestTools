// <copyright file="UnityAnimationUtilityTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Tests for Unity Animation.
    /// </summary>
    public class UnityAnimationUtilityTests
    {
        /// <summary>
        /// Case which two animator controllers share an animation clip.
        /// </summary>
        [Test]
        public void SharedAnimationClip()
        {
            var fixturesFolder = TestUtils.FixturesFolder + "/SharedAnimationClip";

            var controller1 = AssetDatabase.LoadAssetAtPath<AnimatorController>(fixturesFolder + "/Controller1.controller");
            Assert.NotNull(controller1);
            Assert.AreEqual(1, controller1.animationClips.Length);

            var controller2 = AssetDatabase.LoadAssetAtPath<AnimatorController>(fixturesFolder + "/Controller2.controller");
            Assert.NotNull(controller2);
            Assert.AreEqual(1, controller2.animationClips.Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(fixturesFolder + "/Animation.anim");
            Assert.NotNull(clip);

            Assert.True(controller1.animationClips.Contains(clip));
            Assert.True(controller2.animationClips.Contains(clip));

            Assert.AreEqual(1, controller1.animationClips.Concat(controller2.animationClips).Distinct().Count());

            var guid = TestUtils.GetAssetGUID(clip);
            var guid1 = TestUtils.GetAssetGUID(controller1.animationClips[0]);
            var guid2 = TestUtils.GetAssetGUID(controller2.animationClips[0]);
            Assert.AreEqual(guid, guid1);
            Assert.AreEqual(guid, guid2);
        }

        /// <summary>
        /// Case which an animator controller has nested state machines.
        /// </summary>
        [Test]
        public void DuplicateNestedStateMachines()
        {
            var fixturesFolder = TestUtils.FixturesFolder + "/Animations";

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(fixturesFolder + "/NestedStateMachines.controller");
            Assert.NotNull(controller);

            var sourceRoot = controller.layers[0].stateMachine;
            var sourceNested = sourceRoot.stateMachines[0].stateMachine;
            var sourceChild = sourceNested.stateMachines[0].stateMachine;
            Assert.AreEqual(1, sourceNested.GetStateMachineTransitions(sourceChild).Length);

            var duplicate = UnityAnimationUtility.ReplaceAnimationClips(controller, false, null, new Dictionary<Motion, Motion> { });
            try
            {
                var duplicateRoot = duplicate.layers[0].stateMachine;
                var duplicateNested = duplicateRoot.stateMachines[0].stateMachine;
                var duplicateChild = duplicateNested.stateMachines[0].stateMachine;
                var transitions = duplicateNested.GetStateMachineTransitions(duplicateChild);

                Assert.AreEqual(1, transitions.Length);
                Assert.AreSame(duplicateRoot.states[0].state, transitions[0].destinationState);
            }
            finally
            {
                Object.DestroyImmediate(duplicate);
            }
        }

        /// <summary>
        /// ReplaceAnimationClipMaterials should rewrite a material-swap object reference curve on a
        /// duplicated clip while leaving the source clip untouched. This is a regression test for the
        /// non-NDMF-standard animation rewriting used by the NDMF passes (see NDMF/AvatarConverterPassUtility).
        /// </summary>
        [Test]
        public void ReplaceAnimationClipMaterials_RewritesRendererMaterialCurve()
        {
            var originalMaterial = new Material(Shader.Find("Standard"));
            var newMaterial = new Material(Shader.Find("Standard"));
            AnimationClip clip = null;
            AnimationClip replaced = null;
            try
            {
                clip = new AnimationClip();
                var binding = EditorCurveBinding.PPtrCurve("Body", typeof(SkinnedMeshRenderer), "m_Materials.Array.data[0]");
                var keyframes = new[]
                {
                    new ObjectReferenceKeyframe { time = 0, value = originalMaterial },
                };
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

                replaced = UnityAnimationUtility.ReplaceAnimationClipMaterials(clip, new Dictionary<Material, Material> { [originalMaterial] = newMaterial });

                Assert.AreNotSame(clip, replaced, "The pass must duplicate the clip rather than mutate it in place.");

                var originalKeyframes = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                Assert.AreSame(originalMaterial, originalKeyframes[0].value, "Source clip must remain untouched.");

                var replacedKeyframes = AnimationUtility.GetObjectReferenceCurve(replaced, binding);
                Assert.AreSame(newMaterial, replacedKeyframes[0].value, "Duplicated clip's material reference curve must point to the new material.");
            }
            finally
            {
                if (clip != null)
                {
                    Object.DestroyImmediate(clip);
                }

                if (replaced != null)
                {
                    Object.DestroyImmediate(replaced);
                }

                Object.DestroyImmediate(originalMaterial);
                Object.DestroyImmediate(newMaterial);
            }
        }

        /// <summary>
        /// A blend tree which is already searched should not be searched again.
        /// </summary>
        [Test]
        public void ContainsMotionInDescendants_VisitedTree_IsSkipped()
        {
            var root = new BlendTree { name = "Root" };
            var visited = new BlendTree { name = "Visited" };
            var clip = new AnimationClip { name = "Clip" };
            try
            {
                root.AddChild(visited);
                visited.AddChild(clip);

                Assert.IsTrue(UnityAnimationUtility.ContainsMotionInDescendants(root, clip, new HashSet<BlendTree>()));
                Assert.IsFalse(UnityAnimationUtility.ContainsMotionInDescendants(root, clip, new HashSet<BlendTree> { visited }));
                Assert.IsFalse(UnityAnimationUtility.ContainsMotionInDescendants(root, clip, new HashSet<BlendTree> { root }));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(visited);
                Object.DestroyImmediate(clip);
            }
        }

        /// <summary>
        /// Searching blend tree assets whose files reference each other in a cycle should finish.
        /// Unity breaks such cycles when it loads the assets, but the search must not rely on it.
        /// </summary>
        /// <param name="treeCount">Number of trees in the cycle.</param>
        /// <param name="sameFile">Whether the trees are sub-assets of one file.</param>
        [TestCase(1, false)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public void DoesMotionExistInBlendTreeDescendants_CyclicTreeAssets_Finishes(int treeCount, bool sameFile)
        {
            var tempFolder = $"Assets/VRCQuestTools-Tests/Temp/{System.Guid.NewGuid():N}";
            Directory.CreateDirectory(tempFolder);
            AssetDatabase.Refresh();
            try
            {
                var clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, $"{tempFolder}/Clip.anim");
                var missingClip = new AnimationClip();
                AssetDatabase.CreateAsset(missingClip, $"{tempFolder}/Missing.anim");

                var trees = Enumerable.Range(0, treeCount).Select(i => new BlendTree { name = $"Tree{i}" }).ToArray();
                if (sameFile)
                {
                    // CreateAsset renames the main object to the file name, so the trees are added as sub-assets.
                    AssetDatabase.CreateAsset(new Mesh(), $"{tempFolder}/Trees.asset");
                }
                foreach (var tree in trees)
                {
                    if (sameFile)
                    {
                        AssetDatabase.AddObjectToAsset(tree, $"{tempFolder}/Trees.asset");
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(tree, $"{tempFolder}/{tree.name}.asset");
                    }
                }
                for (var i = 0; i < treeCount - 1; i++)
                {
                    trees[i].AddChild(trees[i + 1]);
                }
                trees[treeCount - 1].AddChild(clip);
                trees[treeCount - 1].AddChild(clip);
                foreach (var tree in trees)
                {
                    EditorUtility.SetDirty(tree);
                }
                AssetDatabase.SaveAssets();

                // Unity refuses to make a cycle through the API, so the last tree's first clip is replaced with the first tree in the file.
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(trees[0], out string firstGuid, out long firstId);
                var lastPath = AssetDatabase.GetAssetPath(trees[treeCount - 1]);
                var yaml = File.ReadAllText(lastPath);
                var clipReference = Regex.Match(yaml, @"m_Motion: \{fileID: 7400000, guid: [0-9a-f]+, type: 2\}");
                Assert.IsTrue(clipReference.Success);
                yaml = yaml.Substring(0, clipReference.Index) + $"m_Motion: {{fileID: {firstId}, guid: {firstGuid}, type: 2}}" + yaml.Substring(clipReference.Index + clipReference.Length);
                File.WriteAllText(lastPath, yaml);
                foreach (var tree in trees)
                {
                    Resources.UnloadAsset(tree);
                }
                AssetDatabase.ImportAsset(lastPath, ImportAssetOptions.ForceUpdate);
                var firstTree = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(trees[0])).OfType<BlendTree>().First(t => t.name == "Tree0");

                Assert.IsFalse(UnityAnimationUtility.DoesMotionExistInBlendTreeDescendants(firstTree, missingClip));
            }
            finally
            {
                AssetDatabase.DeleteAsset(tempFolder);
            }
        }
    }
}
