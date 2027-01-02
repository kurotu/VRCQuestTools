// <copyright file="InvisibleMaterialConversionTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace KRT.VRCQuestTools.Models.VRChat
{
    /// <summary>
    /// Tests for conversion of materials which draw nothing, such as lilToon materials whose Invisible is enabled.
    /// </summary>
    public class InvisibleMaterialConversionTests
    {
        private const string InvisibleShaderName = "VRChat/Mobile/Particles/Additive";
        private const string VisibleShaderName = "VRChat/Mobile/Toon Lit";

        private readonly List<Object> objects = new List<Object>();
        private GameObject avatar;
        private AvatarConverterSettings settings;
        private Material visible;
        private Material invisible;

        /// <summary>
        /// Creates an avatar and lilToon materials.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            TestUtils.AssertIgnoreOnMissingShader("lilToon");
            var version = AssetUtility.LilToonVersion;
            if (version < new SemVer(1, 10, 0) || version >= new SemVer(3, 0, 0))
            {
                Assert.Ignore($"lilToon version {version} is not supported.");
            }
            if (ModularAvatarUtility.IsLegacyVersion() || ModularAvatarUtility.IsBreakingVersion())
            {
                Assert.Ignore("Avatars are not converted with unsupported versions of Modular Avatar.");
            }

            avatar = Track(new GameObject("Avatar"));
            avatar.AddComponent<VRCAvatarDescriptor>().baseAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
            settings = avatar.AddComponent<AvatarConverterSettings>();
            settings.defaultMaterialConvertSettings = new ToonLitConvertSettings { generateQuestTextures = false };

            visible = Track(new Material(Shader.Find("lilToon")) { name = "Visible" });
            invisible = Track(new Material(Shader.Find("lilToon")) { name = "Hidden" });
            invisible.SetFloat("_Invisible", 1.0f);
        }

        /// <summary>
        /// Destroys the created objects.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var obj in objects.Where(obj => obj != null))
            {
                Object.DestroyImmediate(obj);
            }
            objects.Clear();
        }

        /// <summary>
        /// Test that invisible materials are removed at the end of slots and stay invisible in other slots.
        /// </summary>
        /// <param name="slots">Slots of the original renderer. V: visible, I: invisible, N: no material.</param>
        /// <param name="expected">Slots of the converted renderer.</param>
        [TestCase("V", "V")]
        [TestCase("VI", "V")]
        [TestCase("VII", "V")]
        [TestCase("IV", "IV")]
        [TestCase("VIVI", "VIV")]
        [TestCase("VIN", "VIN")]
        [TestCase("I", "")]
        public void Convert_InvisibleSlots_AreNotDrawn(string slots, string expected)
        {
            var skinned = AddRenderer<SkinnedMeshRenderer>("Skinned", slots);
            var mesh = AddRenderer<MeshRenderer>("Mesh", slots);

            Convert();

            Assert.AreEqual(expected, Describe(skinned));
            Assert.AreEqual(expected, Describe(mesh));
        }

        /// <summary>
        /// Test that Poiyomi materials hidden outside mirrors and cameras are not drawn.
        /// </summary>
        /// <param name="regular">Normal (Outside Mirror/Camera) of Mirror/Camera Visibility.</param>
        /// <param name="expected">Slots of the converted renderer.</param>
        [TestCase(0, "IV")]
        [TestCase(1, "VVV")]
        public void Convert_PoiyomiMirrorCameraVisibility(int regular, string expected)
        {
            TestUtils.AssertIgnoreOnMissingShader(".poiyomi/Poiyomi Toon");
            invisible = Track(new Material(Shader.Find(".poiyomi/Poiyomi Toon")) { name = "Hidden" });
            invisible.SetFloat("_EnableMirrorOptions", 1.0f);
            invisible.SetFloat("_VisibilityVRCRegular", regular);
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "IVI");

            Convert();

            Assert.AreEqual(expected, Describe(renderer));
        }

        /// <summary>
        /// Test that invisible materials are converted in the same way with every default convert setting.
        /// </summary>
        /// <param name="type">Type of the convert settings.</param>
        [TestCase(typeof(ToonLitConvertSettings))]
        [TestCase(typeof(MatCapLitConvertSettings))]
        [TestCase(typeof(ToonStandardConvertSettings))]
        [TestCase(typeof(StandardLiteConvertSettings))]
        public void Convert_AnyDefaultSettings_DrawsNothing(System.Type type)
        {
            var convertSettings = (IMaterialConvertSettings)System.Activator.CreateInstance(type);
            convertSettings.LoadDefaultAssets();
            settings.defaultMaterialConvertSettings = convertSettings;
            var map = new Dictionary<Material, IMaterialConvertSettings> { [invisible] = convertSettings };

            var converted = Track(new AvatarConverter(new Unity.MaterialWrapperBuilder()).ConvertMaterialsForMobile(map, false, string.Empty, null, false, avatar)[invisible]);

            Assert.AreEqual(InvisibleShaderName, converted.shader.name);
            var texture = Track(converted.mainTexture as Texture2D);
            Assert.IsNotNull(texture);
            Assert.AreEqual(Color.black, TestUtils.CopyTextureAsReadable(texture).GetPixel(0, 0));
        }

        /// <summary>
        /// Test that an explicit per-material setting converts the material normally.
        /// </summary>
        [Test]
        public void Convert_ExplicitSetting_TakesPriority()
        {
            settings.additionalMaterialConvertSettings = new[]
            {
                new AdditionalMaterialConvertSettings
                {
                    targetMaterial = invisible,
                    materialConvertSettings = new ToonLitConvertSettings { generateQuestTextures = false },
                },
            };
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "VI");

            Convert();

            Assert.AreEqual("VV", Describe(renderer));
        }

        /// <summary>
        /// Test that slots whose material is changed by animation clips are kept.
        /// </summary>
        /// <param name="path">Animated path.</param>
        /// <param name="slot">Animated slot.</param>
        /// <param name="expected">Slots of the converted renderer.</param>
        [TestCase("Parent/Body", 1, "VI")]
        [TestCase("Parent/Body", 0, "V")]
        [TestCase("Parent/Other", 1, "V")]
        [TestCase("dy", 1, "V")]
        public void Convert_AnimatedSlot_IsKept(string path, int slot, string expected)
        {
            SetFxClip(avatar.GetComponent<VRCAvatarDescriptor>(), CreateClip(path, slot));
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "VI");
            var parent = new GameObject("Parent");
            parent.transform.SetParent(avatar.transform, false);
            renderer.transform.SetParent(parent.transform, false);

            Convert();

            Assert.AreEqual(expected, Describe(renderer));
        }

        /// <summary>
        /// Test that slots are kept when an Animator of a child object changes them.
        /// </summary>
        /// <param name="path">Animated path relative to the child object.</param>
        [TestCase("")]
        [TestCase("Body")]
        public void Convert_SlotAnimatedByChildAnimator_IsKept(string path)
        {
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "VI");
            var item = renderer.gameObject;
            if (path.Length > 0)
            {
                item = new GameObject("Item");
                item.transform.SetParent(avatar.transform, false);
                renderer.transform.SetParent(item.transform, false);
            }
            item.AddComponent<Animator>().runtimeAnimatorController = CreateController(CreateClip(path, 1));

            Convert();

            Assert.AreEqual("VI", Describe(renderer));
        }

        /// <summary>
        /// Test that slots are kept when a special layer such as Sitting changes them.
        /// </summary>
        [Test]
        public void Convert_SlotAnimatedBySpecialLayer_IsKept()
        {
            avatar.GetComponent<VRCAvatarDescriptor>().specialAnimationLayers = new[]
            {
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Sitting, animatorController = CreateController(CreateClip("Body", 1)) },
            };
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "VI");

            Convert();

            Assert.AreEqual("VI", Describe(renderer));
        }

        /// <summary>
        /// Test that the texture of invisible materials is black on the GPU, including its mip maps.
        /// </summary>
        /// <param name="size">Size of the render target.</param>
        [TestCase(4)]
        [TestCase(1)]
        public void Convert_InvisibleMaterial_IsDrawnInBlack(int size)
        {
            var renderer = AddRenderer<SkinnedMeshRenderer>("Body", "IV");

            Convert();

            var renderTexture = RenderTexture.GetTemporary(size, size, 0);
            var active = RenderTexture.active;
            try
            {
                Graphics.Blit(renderer.sharedMaterials[0].mainTexture, renderTexture);
                RenderTexture.active = renderTexture;
                var result = Track(new Texture2D(size, size));
                result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                foreach (var pixel in result.GetPixels32())
                {
                    Assert.AreEqual(new Color32(0, 0, 0, 255), pixel);
                }
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(renderTexture);
            }
        }

        private static string Describe(Renderer renderer)
        {
            return string.Concat(renderer.sharedMaterials.Select(m =>
            {
                if (m == null)
                {
                    return "N";
                }
                switch (m.shader.name)
                {
                    case InvisibleShaderName:
                        return "I";
                    case VisibleShaderName:
                        return "V";
                    default:
                        return $"({m.shader.name})";
                }
            }));
        }

        private void Convert()
        {
            VRCQuestTools.AvatarConverter.ConvertForQuestInPlace(
                new VRChatAvatar(avatar.GetComponent<VRCAvatarDescriptor>()),
                VRCQuestTools.ComponentRemover,
                false,
                string.Empty,
                new AvatarConverter.ProgressCallback
                {
                    onTextureProgress = (_, _, _, converted) => Track(converted),
                    onAnimationClipProgress = (_, _, _, converted) => Track(converted),
                    onRuntimeAnimatorProgress = (_, _, _, converted) => Track(converted),
                });
        }

        private T AddRenderer<T>(string name, string slots)
            where T : Renderer
        {
            var mesh = Track(new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                subMeshCount = slots.Length,
            });
            for (var i = 0; i < slots.Length; i++)
            {
                mesh.SetTriangles(new[] { 0, 1, 2 }, i);
            }

            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(avatar.transform, false);
            var renderer = gameObject.AddComponent<T>();
            if (renderer is MeshRenderer)
            {
                gameObject.AddComponent<MeshFilter>();
            }
            RendererUtility.SetSharedMesh(renderer, mesh);
            renderer.sharedMaterials = slots.Select(s => s == 'V' ? visible : s == 'I' ? invisible : null).ToArray();
            return renderer;
        }

        private AnimationClip CreateClip(string path, int slot)
        {
            var clip = Track(new AnimationClip { name = "Swap" });
            var binding = EditorCurveBinding.PPtrCurve(path, typeof(SkinnedMeshRenderer), $"m_Materials.Array.data[{slot}]");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, new[] { new ObjectReferenceKeyframe { value = visible } });
            return clip;
        }

        private AnimatorController CreateController(AnimationClip clip)
        {
            var controller = Track(new AnimatorController { name = "Swap" });
            controller.AddLayer("Base Layer");
            controller.layers[0].stateMachine.AddState("Swap").motion = clip;
            return controller;
        }

        private void SetFxClip(VRCAvatarDescriptor descriptor, AnimationClip clip)
        {
            descriptor.baseAnimationLayers = new[]
            {
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = CreateController(clip) },
            };
        }

        private T Track<T>(T obj)
            where T : Object
        {
            objects.Add(obj);
            return obj;
        }
    }
}
