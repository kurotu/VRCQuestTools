// <copyright file="AvatarConverterTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace KRT.VRCQuestTools.Models.VRChat
{
    /// <summary>
    /// Tests for AvatarConverter.
    /// </summary>
    public class AvatarConverterTests
    {
        private const string MobileToonLitShaderName = "VRChat/Mobile/Toon Lit";
        private const string TempRoot = "Assets/VRCQuestTools-Tests/Temp";
        private static readonly char[] WindowsInvalidFileNameChars = { '"', '<', '>', '|', ':', '*', '?', '\\', '/' };

        /// <summary>
        /// Test that Platform GameObject Remover deletes marked GameObjects on Android conversion.
        /// </summary>
        [Test]
        public void ApplyPlatformGameObjectRemoversForAndroid_RemoveOnAndroid_DeletesGameObject()
        {
            var root = new GameObject("AvatarRoot");
            var child = new GameObject("ChildToDelete");
            child.transform.SetParent(root.transform);
            var remover = child.AddComponent<PlatformGameObjectRemover>();
            remover.removeOnAndroid = true;
            remover.removeOnPC = false;

            InvokeApplyPlatformGameObjectRemoversForAndroid(root);

            Assert.IsTrue(child == null, "GameObject marked removeOnAndroid should be deleted.");

            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that Platform GameObject Remover keeps GameObjects when Android removal is not enabled.
        /// </summary>
        [Test]
        public void ApplyPlatformGameObjectRemoversForAndroid_RemoveOnPCOnly_KeepsGameObject()
        {
            var root = new GameObject("AvatarRoot");
            var child = new GameObject("ChildToKeep");
            child.transform.SetParent(root.transform);
            var remover = child.AddComponent<PlatformGameObjectRemover>();
            remover.removeOnAndroid = false;
            remover.removeOnPC = true;

            InvokeApplyPlatformGameObjectRemoversForAndroid(root);

            Assert.IsFalse(child == null, "GameObject should remain when removeOnAndroid is false.");

            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that characters invalid on Windows are replaced while "/" is kept as a directory separator.
        /// </summary>
        /// <param name="meshName">Mesh name.</param>
        /// <param name="expected">Expected file name.</param>
        [TestCase("Body", "Body")]
        [TestCase("HairPin_???", "HairPin____")]
        [TestCase("a:b*c", "a_b_c")]
        [TestCase("Parent/Child?", "Parent/Child_")]
        public void ReplaceInvalidFileNameChars_WindowsInvalidChars_ReplacesWithUnderscore(string meshName, string expected)
        {
            var method = typeof(AvatarConverter).GetMethod("ReplaceInvalidFileNameChars", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "ReplaceInvalidFileNameChars method should exist.");

            var actual = method.Invoke(null, new object[] { meshName, WindowsInvalidFileNameChars });

            Assert.AreEqual(expected, actual);
        }

        /// <summary>
        /// Test that meshes in one source file get separate outputs when their file names would collide.
        /// </summary>
        /// <param name="firstName">Name of the first mesh.</param>
        /// <param name="secondName">Name of the second mesh.</param>
        [TestCase("Hair", "Hair")]
        [TestCase("Hair?", "Hair_")]
        [TestCase("Parent/Child?", "Parent/Child_")]
        public void RemoveVertexColor_MeshesInOneSourceFile_KeepsEachMesh(string firstName, string secondName)
        {
            var tempFolder = $"{TempRoot}/{System.Guid.NewGuid():N}";
            Directory.CreateDirectory(tempFolder);
            AssetDatabase.Refresh();
            var root = new GameObject("AvatarRoot");
            try
            {
                var sourcePath = $"{tempFolder}/source.asset";
                var firstSource = CreateMeshWithVertexColors(firstName, 3);
                var secondSource = CreateMeshWithVertexColors(secondName, 4);

                // CreateAsset renames the main object to the file name, so both meshes must be sub-assets.
                AssetDatabase.CreateAsset(new Mesh(), sourcePath);
                AssetDatabase.AddObjectToAsset(firstSource, sourcePath);
                AssetDatabase.AddObjectToAsset(secondSource, sourcePath);
                AssetDatabase.SaveAssets();
                Assert.AreEqual(firstName, firstSource.name);
                Assert.AreEqual(secondName, secondSource.name);
                var firstFilter = CreateMeshObject(root, "First", firstSource);
                var secondFilter = CreateMeshObject(root, "Second", secondSource);

                InvokeRemoveVertexColor(new AvatarConverter(null), root, tempFolder);

                Assert.AreNotEqual(AssetDatabase.GetAssetPath(firstFilter.sharedMesh), AssetDatabase.GetAssetPath(secondFilter.sharedMesh));
                Assert.AreEqual(3, firstFilter.sharedMesh.vertexCount);
                Assert.AreEqual(4, secondFilter.sharedMesh.vertexCount);
                Assert.Zero(firstFilter.sharedMesh.colors32.Length);
                Assert.Zero(secondFilter.sharedMesh.colors32.Length);
            }
            finally
            {
                Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(tempFolder);
            }
        }

        /// <summary>
        /// Test default menu icon settings in AvatarConverterSettings.
        /// </summary>
        [Test]
        public void AvatarConverterSettings_DefaultMenuIconSettings_AreExpectedValues()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();

            Assert.IsTrue(settings.resizeExpressionsMenuIcons);
            Assert.AreEqual(MenuIconResizer.TextureResizeMode.Max128x128, settings.expressionsMenuIconResizeMode);
            Assert.IsTrue(settings.compressExpressionsMenuIcons);
            Assert.AreEqual(MobileTextureFormat.ASTC_8x8, settings.expressionsMenuIconMobileTextureFormat);

            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that NetworkIDAssigner is added on manual conversion when auto assignment is enabled.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_ManualConversionWithAutoAssignEnabled_AddsNetworkIDAssigner()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.assignNetworkIds = true;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, true);

            Assert.IsNotNull(root.GetComponent<NetworkIDAssigner>(), "NetworkIDAssigner should be added when assignNetworkIds is enabled in manual conversion.");
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that NetworkIDAssigner is not added on manual conversion when auto assignment is disabled.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_ManualConversionWithAutoAssignDisabled_DoesNotAddNetworkIDAssigner()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.assignNetworkIds = false;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, true);

            Assert.IsNull(root.GetComponent<NetworkIDAssigner>(), "NetworkIDAssigner should not be added when assignNetworkIds is disabled.");
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that NetworkIDAssigner is not added by NDMF conversion path.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_NdmfConversion_DoesNotAddNetworkIDAssigner()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.assignNetworkIds = true;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, false);

            Assert.IsNull(root.GetComponent<NetworkIDAssigner>(), "NDMF conversion path should not add NetworkIDAssigner.");
            Object.DestroyImmediate(root);
        }

#if VQT_HAS_NDMF
        /// <summary>
        /// Test that menu icon settings in AvatarConverterSettings are reflected to MenuIconResizer on manual conversion.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_ManualConversionWithMenuIconSettings_AddsAndConfiguresMenuIconResizer()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.resizeExpressionsMenuIcons = true;
            settings.expressionsMenuIconResizeMode = MenuIconResizer.TextureResizeMode.Max128x128;
            settings.compressExpressionsMenuIcons = true;
            settings.expressionsMenuIconMobileTextureFormat = MobileTextureFormat.ASTC_8x8;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, true);

            var resizer = root.GetComponent<MenuIconResizer>();
            Assert.IsNotNull(resizer, "MenuIconResizer should be added when menu icon resize or compression is enabled.");
            Assert.AreEqual(MenuIconResizer.TextureResizeMode.Max128x128, resizer.resizeModeAndroid);
            Assert.IsTrue(resizer.compressTextures);
            Assert.AreEqual(MobileTextureFormat.ASTC_8x8, resizer.mobileTextureFormat);

            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that menu icon settings can compress without resizing.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_ManualConversionWithMenuIconCompressionOnly_ConfiguresDoNotResize()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.resizeExpressionsMenuIcons = false;
            settings.compressExpressionsMenuIcons = true;
            settings.expressionsMenuIconMobileTextureFormat = MobileTextureFormat.ASTC_8x8;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, true);

            var resizer = root.GetComponent<MenuIconResizer>();
            Assert.IsNotNull(resizer, "MenuIconResizer should be added when menu icon compression is enabled.");
            Assert.AreEqual(MenuIconResizer.TextureResizeMode.DoNotResize, resizer.resizeModeAndroid);
            Assert.IsTrue(resizer.compressTextures);
            Assert.AreEqual(MobileTextureFormat.ASTC_8x8, resizer.mobileTextureFormat);

            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Test that MenuIconResizer is not added when both resize and compression are disabled.
        /// </summary>
        [Test]
        public void ApplyVRCQuestToolsComponents_ManualConversionWithMenuIconSettingsDisabled_DoesNotAddMenuIconResizer()
        {
            var root = new GameObject("AvatarRoot");
            var settings = root.AddComponent<AvatarConverterSettings>();
            settings.resizeExpressionsMenuIcons = false;
            settings.compressExpressionsMenuIcons = false;
            var converter = new AvatarConverter(null);

            InvokeApplyVRCQuestToolsComponents(converter, settings, root, true);

            Assert.IsNull(root.GetComponent<MenuIconResizer>(), "MenuIconResizer should not be added when both resize and compression are disabled.");
            Object.DestroyImmediate(root);
        }
#endif

        /// <summary>
        /// Test that a material which is already allowed for mobile avatars is not converted by default.
        /// </summary>
        [Test]
        public void RequiresConversion_MobileMaterialWithoutReplacement_ReturnsFalse()
        {
            var shader = Shader.Find(MobileToonLitShaderName);
            if (shader == null)
            {
                Assert.Ignore($"{MobileToonLitShaderName} shader not found.");
            }
            var material = new Material(shader);

            Assert.IsFalse(AvatarConverter.RequiresConversion(material, new ToonLitConvertSettings()));

            Object.DestroyImmediate(material);
        }

        /// <summary>
        /// Test that a material which is already allowed for mobile avatars is still replaced when the user
        /// explicitly configured a material replacement for it. See https://github.com/kurotu/VRCQuestTools/issues/293.
        /// </summary>
        [Test]
        public void RequiresConversion_MobileMaterialWithReplacement_ReturnsTrue()
        {
            var shader = Shader.Find(MobileToonLitShaderName);
            if (shader == null)
            {
                Assert.Ignore($"{MobileToonLitShaderName} shader not found.");
            }
            var material = new Material(shader);
            var replacement = new Material(shader);

            Assert.IsTrue(AvatarConverter.RequiresConversion(material, new MaterialReplaceSettings { material = replacement }));

            Object.DestroyImmediate(replacement);
            Object.DestroyImmediate(material);
        }

        /// <summary>
        /// Test that a material which is not allowed for mobile avatars is always converted.
        /// </summary>
        [Test]
        public void RequiresConversion_NonMobileMaterial_ReturnsTrue()
        {
            var material = new Material(Shader.Find("Standard"));

            Assert.IsTrue(AvatarConverter.RequiresConversion(material, new ToonLitConvertSettings()));

            Object.DestroyImmediate(material);
        }

        /// <summary>
        /// Test that VQT Material Swap replaces a material which is already allowed for mobile avatars.
        /// </summary>
        [Test]
        public void ConvertMaterialsForMobile_MaterialSwapOfMobileMaterial_ReplacesMaterial()
        {
            var shader = Shader.Find(MobileToonLitShaderName);
            if (shader == null)
            {
                Assert.Ignore($"{MobileToonLitShaderName} shader not found.");
            }
            var original = new Material(shader) { name = "Original" };
            var replacement = new Material(shader) { name = "Replacement" };

            var root = new GameObject("AvatarRoot");
            var swap = root.AddComponent<MaterialSwap>();
            swap.materialMappings = new List<MaterialSwap.MaterialMapping>
            {
                new MaterialSwap.MaterialMapping
                {
                    originalMaterial = original,
                    replacementMaterial = replacement,
                },
            };

            var converter = new AvatarConverter(new MaterialWrapperBuilder());
            var settingsMap = converter.CreateMaterialConvertSettingsMap(root, new Material[] { original });
            var converted = converter.ConvertMaterialsForMobile(settingsMap, false, string.Empty, null, false, root);

            Assert.IsTrue(converted.ContainsKey(original), "Mobile material specified as a swap target should be converted.");
            Assert.AreEqual(replacement, converted[original]);

            Object.DestroyImmediate(root);
            Object.DestroyImmediate(replacement);
            Object.DestroyImmediate(original);
        }

        /// <summary>
        /// Test that material replacement reaches both branches of a nested blend tree.
        /// </summary>
        [Test]
        public void ApplyConvertedMaterials_NestedSiblingBlendTrees_ReplacesBothBranches()
        {
            var avatar = new GameObject("AvatarRoot");
            var original = new Material(Shader.Find("Standard")) { name = "Original" };
            var replacement = new Material(Shader.Find("Standard")) { name = "Replacement" };
            var assets = new List<Object> { avatar, original, replacement };
            var binding = EditorCurveBinding.PPtrCurve("Body", typeof(SkinnedMeshRenderer), "m_Materials.Array.data[0]");

            try
            {
                var clipA = CreateClip("Clip A");
                var clipB = CreateClip("Clip B");
                var rootTree = CreateTree("Root", CreateTree("Parent A", CreateTree("Child A", clipA)), CreateTree("Parent B", CreateTree("Child B", clipB)));
                var controller = new AnimatorController { name = "Nested Materials" };
                controller.AddParameter("Blend", AnimatorControllerParameterType.Float);
                controller.AddLayer("Base Layer");
                var stateMachine = controller.layers[0].stateMachine;
                var state = stateMachine.AddState("Nested Materials");
                state.motion = rootTree;
                assets.AddRange(new Object[] { controller, stateMachine, state });

                var descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
                descriptor.baseAnimationLayers = new[]
                {
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = controller },
                };

                var progress = new AvatarConverter.ProgressCallback
                {
                    onAnimationClipProgress = (_, _, _, converted) => assets.Add(converted),
                    onRuntimeAnimatorProgress = (_, _, _, converted) => assets.Add(converted),
                };
                new AvatarConverter(null).ApplyConvertedMaterials(avatar, new Dictionary<Material, Material> { [original] = replacement }, false, string.Empty, progress);

                var convertedController = (AnimatorController)descriptor.baseAnimationLayers[0].animatorController;
                var convertedStateMachine = convertedController.layers[0].stateMachine;
                var convertedState = convertedStateMachine.states.Single().state;
                assets.AddRange(new Object[] { convertedStateMachine, convertedState });
                assets.AddRange(UnityAnimationUtility.GetBlendTrees(convertedController));

                Assert.AreEqual(2, convertedController.animationClips.Length);
                foreach (var clip in convertedController.animationClips)
                {
                    Assert.AreEqual(replacement, AnimationUtility.GetObjectReferenceCurve(clip, binding).Single().value, clip.name);
                }
                Assert.AreEqual(original, AnimationUtility.GetObjectReferenceCurve(clipA, binding).Single().value);
                Assert.AreEqual(original, AnimationUtility.GetObjectReferenceCurve(clipB, binding).Single().value);
            }
            finally
            {
                foreach (var asset in assets.Distinct().Where(asset => asset != null))
                {
                    Object.DestroyImmediate(asset);
                }
            }

            AnimationClip CreateClip(string name)
            {
                var clip = new AnimationClip { name = name };
                assets.Add(clip);
                AnimationUtility.SetObjectReferenceCurve(clip, binding, new[] { new ObjectReferenceKeyframe { value = original } });
                return clip;
            }

            BlendTree CreateTree(string name, params Motion[] motions)
            {
                var tree = new BlendTree { name = name };
                assets.Add(tree);
                foreach (var motion in motions)
                {
                    tree.AddChild(motion);
                }
                return tree;
            }
        }

        /// <summary>
        /// Test that converted copies of nested blend trees are saved as assets and keep the original structure.
        /// </summary>
        /// <param name="treeStorage">Where the original blend trees are stored.</param>
        [TestCase("Controller")]
        [TestCase("SeparateAssets")]
        [TestCase("HiddenSubAssets")]
        [TestCase("SubAssetsWithSameName")]
        [TestCase("SubAssets")]
        public void ApplyConvertedMaterials_NestedBlendTreesSavedAsAsset_PersistsAllTreeCopies(string treeStorage)
        {
            var tempFolder = $"{TempRoot}/{System.Guid.NewGuid():N}";
            Directory.CreateDirectory(tempFolder);
            AssetDatabase.Refresh();
            var avatar = new GameObject("AvatarRoot");
            var binding = EditorCurveBinding.PPtrCurve("Body", typeof(SkinnedMeshRenderer), "m_Materials.Array.data[0]");

            try
            {
                var original = CreateMaterial("Original");
                var replacement = CreateMaterial("Replacement");
                Directory.CreateDirectory($"{tempFolder}/Original");
                AssetDatabase.Refresh();
                var controllerPath = $"{tempFolder}/Original/Nested.controller";
                var treesPath = $"{tempFolder}/Original/Trees.asset";
                if (treeStorage.Contains("SubAssets"))
                {
                    // CreateAsset renames the main object to the file name, so the trees are added as sub-assets.
                    AssetDatabase.CreateAsset(new Mesh(), treesPath);
                }
                var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddParameter("Blend", AnimatorControllerParameterType.Float);

                var clipA = CreateClip("Clip A");
                var clipB = CreateClip("Clip B");
                var sharedChild = CreateTree("Shared Child", clipB);
                var rootTree = CreateTree("Root", CreateTree("Parent A", CreateTree("Child A", clipA), sharedChild), CreateTree("Parent B", sharedChild));
                controller.layers[0].stateMachine.AddState("Nested Materials").motion = rootTree;
                AssetDatabase.SaveAssets();

                var descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
                descriptor.baseAnimationLayers = new[]
                {
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = controller },
                };

                var progress = new AvatarConverter.ProgressCallback
                {
                    onAnimationClipProgress = (_, _, _, _) => { },
                    onRuntimeAnimatorProgress = (_, _, _, _) => { },
                };
                new AvatarConverter(null).ApplyConvertedMaterials(avatar, new Dictionary<Material, Material> { [original] = replacement }, true, $"{tempFolder}/Output", progress);

                var loadedController = descriptor.baseAnimationLayers[0].animatorController;
                var convertedPath = AssetDatabase.GetAssetPath(loadedController);
                Assert.AreNotEqual(controllerPath, convertedPath);

                // Unload the converted assets and load them again so that the assertions check what was written to disk.
                // The unsaved name shows whether the controller really comes from disk.
                AssetDatabase.SaveAssets();
                loadedController.name = "Unsaved";
                var outputPaths = AssetDatabase.FindAssets(string.Empty, new[] { $"{tempFolder}/Output" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                foreach (var asset in outputPaths.SelectMany(AssetDatabase.LoadAllAssetsAtPath))
                {
                    Resources.UnloadAsset(asset);
                }
                var convertedController = AssetDatabase.LoadAssetAtPath<AnimatorController>(convertedPath);
                Assert.AreNotEqual("Unsaved", convertedController.name, "The converted controller should be loaded from disk.");

                var convertedTrees = UnityAnimationUtility.GetBlendTrees(convertedController);
                Assert.AreEqual(5, convertedTrees.Length);
                foreach (var tree in convertedTrees)
                {
                    Assert.IsTrue(EditorUtility.IsPersistent(tree), $"{tree.name} is not saved as an asset.");
                    Assert.IsFalse(AssetDatabase.GetAssetPath(tree).StartsWith($"{tempFolder}/Original/"), tree.name);
                }
                var convertedRoot = (BlendTree)convertedController.layers[0].stateMachine.states.Single().state.motion;
                Assert.AreEqual(GetStructure(rootTree), GetStructure(convertedRoot));

                // The shared child tree is reached from both parents, so animationClips lists its clip twice.
                var convertedClips = convertedController.animationClips.Distinct().ToArray();
                Assert.AreEqual(2, convertedClips.Length);
                foreach (var clip in convertedClips)
                {
                    Assert.AreEqual(replacement, AnimationUtility.GetObjectReferenceCurve(clip, binding).Single().value, clip.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(avatar);
                AssetDatabase.DeleteAsset(tempFolder);
            }

            Material CreateMaterial(string name)
            {
                var material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, $"{tempFolder}/{name}.mat");
                return material;
            }

            AnimationClip CreateClip(string name)
            {
                var clip = new AnimationClip();
                AnimationUtility.SetObjectReferenceCurve(clip, binding, new[] { new ObjectReferenceKeyframe { value = AssetDatabase.LoadAssetAtPath<Material>($"{tempFolder}/Original.mat") } });
                AssetDatabase.CreateAsset(clip, $"{tempFolder}/{name}.anim");
                return clip;
            }

            BlendTree CreateTree(string name, params Motion[] motions)
            {
                var tree = new BlendTree { name = treeStorage == "SubAssetsWithSameName" ? "Blend Tree" : name };
                if (treeStorage == "Controller" || treeStorage == "HiddenSubAssets")
                {
                    tree.hideFlags = HideFlags.HideInHierarchy;
                }
                switch (treeStorage)
                {
                    case "Controller":
                        AssetDatabase.AddObjectToAsset(tree, $"{tempFolder}/Original/Nested.controller");
                        break;
                    case "SeparateAssets":
                        AssetDatabase.CreateAsset(tree, $"{tempFolder}/Original/{name}.asset");
                        break;
                    default:
                        AssetDatabase.AddObjectToAsset(tree, $"{tempFolder}/Original/Trees.asset");
                        break;
                }
                foreach (var motion in motions)
                {
                    tree.AddChild(motion);
                }
                return tree;
            }

            string GetStructure(Motion motion)
            {
                if (motion is BlendTree tree)
                {
                    return $"[{string.Join(",", tree.children.Select(child => GetStructure(child.motion)))}]";
                }
                return motion.name.Split(new[] { "_from_", "(Clone)" }, System.StringSplitOptions.None)[0];
            }
        }

        /// <summary>
        /// Invokes AvatarConverter.ApplyPlatformGameObjectRemoversForAndroid by reflection.
        /// </summary>
        /// <param name="avatarObject">Avatar root object.</param>
        private static void InvokeApplyPlatformGameObjectRemoversForAndroid(GameObject avatarObject)
        {
            var type = typeof(AvatarConverter);
            var method = type.GetMethod("ApplyPlatformGameObjectRemoversForAndroid", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "ApplyPlatformGameObjectRemoversForAndroid method should exist.");
            method.Invoke(null, new object[] { avatarObject });
        }

        /// <summary>
        /// Creates a mesh with vertex colors.
        /// </summary>
        /// <param name="name">Mesh name.</param>
        /// <param name="vertexCount">Vertex count, which identifies the mesh in assertions.</param>
        /// <returns>Created mesh.</returns>
        private static Mesh CreateMeshWithVertexColors(string name, int vertexCount)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = Enumerable.Range(0, vertexCount)
                .Select(i => Quaternion.Euler(0f, 0f, 360f * i / vertexCount) * Vector3.right)
                .ToArray();
            mesh.triangles = Enumerable.Range(1, vertexCount - 2)
                .SelectMany(i => new[] { 0, i, i + 1 })
                .ToArray();
            mesh.colors32 = Enumerable.Repeat(new Color32(255, 0, 0, 255), vertexCount).ToArray();
            return mesh;
        }

        /// <summary>
        /// Creates a child object which renders the mesh.
        /// </summary>
        /// <param name="root">Parent object.</param>
        /// <param name="name">Object name.</param>
        /// <param name="mesh">Mesh to render.</param>
        /// <returns>Created mesh filter.</returns>
        private static MeshFilter CreateMeshObject(GameObject root, string name, Mesh mesh)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform);
            obj.AddComponent<MeshRenderer>();
            var filter = obj.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            return filter;
        }

        /// <summary>
        /// Invokes AvatarConverter.RemoveVertexColor by reflection.
        /// </summary>
        /// <param name="converter">AvatarConverter instance.</param>
        /// <param name="avatarObject">Avatar root object.</param>
        /// <param name="assetsDirectory">Output directory.</param>
        private static void InvokeRemoveVertexColor(AvatarConverter converter, GameObject avatarObject, string assetsDirectory)
        {
            var method = typeof(AvatarConverter).GetMethod("RemoveVertexColor", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "RemoveVertexColor method should exist.");
            method.Invoke(converter, new object[] { avatarObject, assetsDirectory });
        }

        /// <summary>
        /// Invokes AvatarConverter.ApplyVRCQuestToolsComponents by reflection.
        /// </summary>
        /// <param name="converter">AvatarConverter instance.</param>
        /// <param name="settings">AvatarConverterSettings instance.</param>
        /// <param name="avatarObject">Avatar root object.</param>
        /// <param name="saveAssetsAsFile">Whether manual conversion mode is used.</param>
        private static void InvokeApplyVRCQuestToolsComponents(AvatarConverter converter, AvatarConverterSettings settings, GameObject avatarObject, bool saveAssetsAsFile)
        {
            var type = typeof(AvatarConverter);
            var method = type.GetMethod("ApplyVRCQuestToolsComponents", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "ApplyVRCQuestToolsComponents method should exist.");
            method.Invoke(converter, new object[] { settings, avatarObject, saveAssetsAsFile });
        }
    }
}
