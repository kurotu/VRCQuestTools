// <copyright file="VRCFuryMaterialCloningPatchTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Models.VRChat;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Regression tests for material settings after a VRCFury build-time clone.
    /// </summary>
    public class VRCFuryMaterialCloningPatchTests
    {
        private readonly List<Object> objects = new List<Object>();
        private NdmfTestAvatarBuilder builder;

        /// <summary>Destroys the temporary test assets.</summary>
        [TearDown]
        public void TearDown()
        {
            VRCFuryMaterialCloningPatch.ClearSources();
            builder?.Destroy();
            builder = null;
            foreach (var obj in objects)
            {
                Object.DestroyImmediate(obj);
            }

            objects.Clear();
        }

        /// <summary>Per-material settings survive cloning; unrelated materials keep the default.</summary>
        /// <param name="onRoot">Whether the additional settings are attached to the root.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void SettingsFollowClones(bool onRoot)
        {
            builder = new NdmfTestAvatarBuilder();
            var source = CreateMaterial();
            var clone = CreateMaterial();
            var anotherClone = CreateMaterial();
            var unrelated = CreateMaterial();
            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, source);
            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(anotherClone, clone);
            var mesh = new Mesh();
            objects.Add(mesh);
            var renderer = builder.AddSkinnedMeshRenderer("Body", mesh, clone, anotherClone, unrelated);
            var settings = builder.Root.AddComponent<AvatarConverterSettings>();
            var defaultSettings = new ToonStandardConvertSettings { maxTextureSize = TextureSizeLimit.Max256x256 };
            settings.defaultMaterialConvertSettings = defaultSettings;
            var customSettings = new ToonStandardConvertSettings { maxTextureSize = TextureSizeLimit.Max1024x1024 };
            var additional = new AdditionalMaterialConvertSettings
            {
                targetMaterial = source,
                materialConvertSettings = customSettings,
            };
            if (onRoot)
            {
                settings.additionalMaterialConvertSettings = new[] { additional };
            }
            else
            {
                var childSettings = renderer.gameObject.AddComponent<MaterialConversionSettings>();
                childSettings.additionalMaterialConvertSettings = new[] { additional };
            }

            using (new ObjectRegistryScope(new ObjectRegistry(builder.Root.transform)))
            {
                AvatarConverterPassUtility.TrackObjectRegistryForMaterialConversion(builder.AvatarDescriptor);
            }

            var converter = new AvatarConverter(new MaterialWrapperBuilder());
            var map = converter.CreateMaterialConvertSettingsMap(builder.Root, new[] { clone, anotherClone, unrelated });
            Assert.AreSame(customSettings, map[clone]);
            Assert.AreSame(customSettings, map[anotherClone]);
            Assert.AreSame(defaultSettings, map[unrelated]);
        }

        /// <summary>Preserves replacement settings across both NDMF and VRCFury copies.</summary>
        [Test]
        public void MaterialSwapFollowsNdmfAndVrcFuryClones()
        {
            builder = new NdmfTestAvatarBuilder();
            var source = CreateMaterial();
            var intermediate = CreateMaterial();
            var clone = CreateMaterial();
            var mesh = new Mesh();
            objects.Add(mesh);
            builder.AddSkinnedMeshRenderer("Body", mesh, clone);
            var replacement = CreateMaterial();
            var swap = builder.Root.AddComponent<MaterialSwap>();
            swap.materialMappings.Add(new MaterialSwap.MaterialMapping
            {
                originalMaterial = source,
                replacementMaterial = replacement,
            });
            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, intermediate);
            using (new ObjectRegistryScope(new ObjectRegistry(builder.Root.transform)))
            {
                ObjectRegistry.RegisterReplacedObject(source, intermediate);
                AvatarConverterPassUtility.TrackObjectRegistryForMaterialSwaps(builder.AvatarDescriptor);
            }

            Assert.AreSame(replacement, swap.materialMappings.Single(m => m.originalMaterial == clone).replacementMaterial);
        }

        /// <summary>Settings survive a registered NDMF replacement of a VRCFury clone.</summary>
        [Test]
        public void SettingsFollowNdmfReplacementOfVrcFuryClone()
        {
            builder = new NdmfTestAvatarBuilder();
            var source = CreateMaterial();
            var clone = CreateMaterial();
            var replaced = CreateMaterial();
            var mesh = new Mesh();
            objects.Add(mesh);
            builder.AddSkinnedMeshRenderer("Body", mesh, replaced);
            var settings = builder.Root.AddComponent<AvatarConverterSettings>();
            settings.defaultMaterialConvertSettings = new ToonStandardConvertSettings { maxTextureSize = TextureSizeLimit.Max256x256 };
            var customSettings = new ToonStandardConvertSettings { maxTextureSize = TextureSizeLimit.Max1024x1024 };
            settings.additionalMaterialConvertSettings = new[]
            {
                new AdditionalMaterialConvertSettings
                {
                    targetMaterial = source,
                    materialConvertSettings = customSettings,
                },
            };

            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, source);
            using (new ObjectRegistryScope(new ObjectRegistry(builder.Root.transform)))
            {
                ObjectRegistry.RegisterReplacedObject(clone, replaced);
                AvatarConverterPassUtility.TrackObjectRegistryForMaterialConversion(builder.AvatarDescriptor);
            }

            var converter = new AvatarConverter(new MaterialWrapperBuilder());
            var map = converter.CreateMaterialConvertSettingsMap(builder.Root, new[] { replaced });
            Assert.AreSame(customSettings, map[replaced]);
        }

        /// <summary>Clone records are cleared even when the Optimizing pass skips conversion.</summary>
        /// <param name="hasSettings">Whether to skip because conversion is assigned to Transforming.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void SkippedOptimizingPassClearsCloneProvenance(bool hasSettings)
        {
            builder = new NdmfTestAvatarBuilder();
            var source = CreateMaterial();
            var clone = CreateMaterial();
            if (hasSettings)
            {
                var settings = builder.Root.AddComponent<AvatarConverterSettings>();
                settings.ndmfPhase = AvatarConverterNdmfPhase.Transforming;
            }

            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, source);
            Assert.AreEqual(source, VRCFuryMaterialCloningPatch.GetOriginalMaterial(clone));

            var context = new BuildContext(builder.Root, null);
            using (new ObjectRegistryScope(context.ObjectRegistry))
            {
                AvatarConverterOptimizingPass.Instance.RunForTest(context);
                Assert.AreEqual(clone, VRCFuryMaterialCloningPatch.GetOriginalMaterial(clone));
            }
        }

        /// <summary>Validates the real optional Harmony hook when VRCFury is installed.</summary>
        [Test]
        public void RealVrcFuryProvenanceHookRecordsCopy()
        {
            var targetType = AccessTools.TypeByName("VF.Utils.ObjectExtensions");
            if (targetType == null)
            {
                Assert.Ignore("VRCFury is not installed.");
            }

            var method = targetType.GetMethod("MarkClonedFrom", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Object), typeof(Object) }, null);
            Assert.NotNull(method);
            var patch = Harmony.GetPatchInfo(method);
            Assert.NotNull(patch);
            Assert.IsTrue(patch.Postfixes.Any(p => p.owner == "com.github.kurotu.vrc-quest-tools.vrcfury-material-cloning"));

            var source = CreateMaterial();
            var clonerType = AccessTools.TypeByName("VF.Utils.VrcfObjectCloner");
            Assert.NotNull(clonerType);
            var cloneMethod = clonerType.GetMethod("Clone", BindingFlags.Public | BindingFlags.Static);
            Assert.NotNull(cloneMethod);
            var clone = (Material)cloneMethod.MakeGenericMethod(typeof(Material)).Invoke(null, new object[] { source, true });
            objects.Add(clone);
            Assert.AreNotSame(source, clone);
            Assert.AreSame(source, VRCFuryMaterialCloningPatch.GetOriginalMaterial(clone));
        }

        /// <summary>Preserves the source when a cloned material is saved as a controller sub-asset and imported.</summary>
        [Test]
        public void CloneProvenanceSurvivesControllerSubAssetImport()
        {
            var path = $"Assets/test_tmp_{GUID.Generate()}.controller";
            var source = CreateMaterial();
            try
            {
                var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                var clone = new Material(source) { name = "GeneratedMaterial" };
                VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, source);
                AssetDatabase.AddObjectToAsset(clone, controller);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Single();
                Assert.AreEqual(clone, saved);
                Assert.AreEqual(source, VRCFuryMaterialCloningPatch.GetOriginalMaterial(saved));
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        private Material CreateMaterial()
        {
            var material = new Material(Shader.Find("Standard")) { name = "SameName" };
            objects.Add(material);
            return material;
        }
    }
}
