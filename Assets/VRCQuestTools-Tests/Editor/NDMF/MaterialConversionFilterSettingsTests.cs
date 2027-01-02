// <copyright file="MaterialConversionFilterSettingsTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf;
using nadena.dev.ndmf.preview;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Tests that the preview follows the per-material settings of every component in the avatar, and that it shows
    /// the same materials as the build.
    /// </summary>
    internal class MaterialConversionFilterSettingsTests
    {
        private readonly List<Object> objects = new List<Object>();
        private NdmfTestAvatarBuilder builder;
        private GameObject child;
        private Material source;
        private Material upstream;
        private Material replacementA;
        private Material replacementB;
        private SkinnedMeshRenderer original;
        private SkinnedMeshRenderer proxy;
        private IRenderFilterNode node;

        /// <summary>
        /// Creates an avatar with one renderer and its preview proxy.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            builder = new NdmfTestAvatarBuilder();
            builder.Root.AddComponent<PlatformTargetSettings>().buildTarget = Models.BuildTarget.Android;
            child = new GameObject("Child");
            child.transform.SetParent(builder.Root.transform, false);

            var mesh = Track(new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 },
            });
            source = CreateMaterial("Standard", "source");
            upstream = CreateMaterial("Standard", "upstream");
            upstream.color = Color.red;
            replacementA = CreateMaterial("VRChat/Mobile/Toon Lit", "replacementA");
            replacementB = CreateMaterial("VRChat/Mobile/Toon Lit", "replacementB");

            original = builder.AddSkinnedMeshRenderer("Body", mesh, source);
            proxy = Track(new GameObject("Proxy")).AddComponent<SkinnedMeshRenderer>();
            proxy.sharedMesh = mesh;
            proxy.sharedMaterials = original.sharedMaterials;
        }

        /// <summary>
        /// Destroys the test objects.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            node?.Dispose();
            node = null;
            ComputeContext.FlushInvalidates();
            builder.Destroy();
            foreach (var obj in objects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }
            objects.Clear();
        }

        /// <summary>
        /// The preview must be updated when any setting which affects the conversion is edited.
        /// </summary>
        /// <param name="edit">What is edited.</param>
        /// <param name="refreshed">Whether the preview node was reused for a new pipeline generation before the edit.</param>
        /// <returns>Enumerator.</returns>
        [UnityTest]
        public IEnumerator EditingSettings_InvalidatesPreview(
            [Values("root", "child", "besideConverter", "swap", "addToChild", "unsetTargetOnChild", "equalContentTarget", "removeExtraSlots", "childOnly")] string edit,
            [Values(false, true)] bool refreshed)
        {
            var root = edit == "childOnly" ? null : AddConverterSettings();
            var settings = root as Component;
            Action apply;
            switch (edit)
            {
                case "root":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    apply = () => root.additionalMaterialConvertSettings = new[] { Replace(source, replacementB) };
                    break;
                case "child":
                case "childOnly":
                case "besideConverter":
                case "unsetTargetOnChild":
                    var conversion = (edit == "besideConverter" ? builder.Root : child).AddComponent<MaterialConversionSettings>();
                    conversion.additionalMaterialConvertSettings = new[] { Replace(edit == "unsetTargetOnChild" ? null : source, replacementA) };
                    settings = conversion;
                    apply = () => conversion.additionalMaterialConvertSettings = new[] { Replace(source, replacementB) };
                    break;
                case "swap":
                    var swap = AddSwap(source, replacementA);
                    settings = swap;
                    apply = () => swap.materialMappings[0].replacementMaterial = replacementB;
                    break;
                case "addToChild":
                    apply = () => Undo.AddComponent<MaterialConversionSettings>(child);
                    break;
                case "equalContentTarget":
                    root.additionalMaterialConvertSettings = new[] { Replace(Track(new Material(source)), replacementA) };
                    apply = () => root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    break;
                case "removeExtraSlots":
                    apply = () => root.removeExtraMaterialSlots = !root.removeExtraMaterialSlots;
                    break;
                default:
                    throw new ArgumentException(edit);
            }

            // NDMF may process the creation of the test objects late, which invalidates the first previews.
            ComputeContext context = null;
            for (var i = 0; i < 5 && (context == null || context.IsInvalidated); i++)
            {
                node?.Dispose();
                context = new ComputeContext("preview settings test");
                node = Instantiate(context);
                if (refreshed)
                {
                    context = new ComputeContext("refreshed preview settings test");
                    Assert.AreSame(node, node.Refresh(new[] { ((Renderer)original, (Renderer)proxy) }, context, RenderAspects.Shapes).Result);
                }
                yield return WaitUntil(() => context.IsInvalidated, 20);
            }
            Assert.IsFalse(context.IsInvalidated, "The preview must be stable without edits.");

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(settings, "Edit settings");
            apply();
            Undo.FlushUndoRecordObjects();
            yield return WaitUntil(() => context.IsInvalidated, 60);
            Assert.IsTrue(context.IsInvalidated, "The edit must invalidate the preview.");
        }

        /// <summary>
        /// The preview must show the same material as the build.
        /// </summary>
        /// <param name="config">Avatar configuration.</param>
        /// <param name="expected">Expected material. "converted" is the default conversion.</param>
        [TestCase("default", "converted")]
        [TestCase("root", "replacementA")]
        [TestCase("child", "replacementA")]
        [TestCase("swap", "replacementA")]
        [TestCase("childOnly", "replacementA")]
        [TestCase("swapOnly", "replacementA")]
        [TestCase("childOnlyOtherTarget", "source")]
        [TestCase("nestedConverterOnly", "source")]
        [TestCase("unsetTargetOnRoot", "replacementA")]
        [TestCase("unsetTargetOnChild", "replacementA")]
        [TestCase("unsetReplacement", "replacementA")]
        [TestCase("unsetReplacementOfSource", "converted")]
        [TestCase("unsetSwap", "replacementA")]
        [TestCase("disallowedReplacement", "source")]
        [TestCase("emptySlot", "replacementA")]
        [TestCase("upstreamDefault", "converted")]
        [TestCase("upstreamRoot", "replacementA")]
        [TestCase("upstreamChild", "replacementA")]
        [TestCase("upstreamSwap", "replacementA")]
        [TestCase("upstreamUnsetReplacement", "converted")]
        [TestCase("upstreamTargetedByRootAndSourceByChild", "replacementA")]
        public void Preview_MatchesBuild(string config, string expected)
        {
            // Errors of broken settings are logged in addition to the error report.
            LogAssert.ignoreFailingMessages = true;
            var isUpstream = Configure(config);
            proxy.sharedMaterials = isUpstream ? new[] { upstream } : original.sharedMaterials;

            var registry = new ObjectRegistry(builder.Root.transform);
            if (isUpstream)
            {
                RegisterUpstream(registry);
            }
            node = Instantiate(new ComputeContext("preview parity test"), registry);
            node?.OnFrame(original, proxy);
            var previewed = proxy.sharedMaterials;
            var previewedNames = previewed.Select(Describe).ToArray();

            switch (expected)
            {
                case "replacementA":
                    Assert.AreSame(replacementA, previewed[0]);
                    break;
                case "source":
                    Assert.AreSame(source, previewed[0]);
                    break;
                default:
                    Assert.AreEqual("VRChat/Mobile/Toon Lit", previewed[0].shader.name);
                    Assert.AreNotSame(replacementA, previewed[0]);
                    break;
            }

            if (isUpstream)
            {
                original.sharedMaterials = new[] { upstream };
            }
            Build(isUpstream);
            foreach (var m in original.sharedMaterials)
            {
                TrackIfGenerated(m);
            }

            CollectionAssert.AreEqual(original.sharedMaterials.Select(Describe).ToArray(), previewedNames);
        }

        /// <summary>
        /// The build must report unset settings as errors, which block uploading.
        /// </summary>
        /// <param name="config">Avatar configuration.</param>
        /// <param name="expected">Expected error type.</param>
        [TestCase("unsetTargetOnRoot", typeof(TargetMaterialNullError))]
        [TestCase("unsetTargetOnChild", typeof(TargetMaterialNullError))]
        [TestCase("unsetReplacement", typeof(ReplacementMaterialNullError))]
        [TestCase("upstreamUnsetReplacement", typeof(ReplacementMaterialNullError))]
        [TestCase("unsetSwap", typeof(MaterialSwapNullError))]
        public void Build_UnsetSetting_ReportsError(string config, Type expected)
        {
            LogAssert.ignoreFailingMessages = true;
            var isUpstream = Configure(config);
            if (isUpstream)
            {
                original.sharedMaterials = new[] { upstream };
            }

            var errors = Build(isUpstream);
            TrackIfGenerated(original.sharedMaterial);

            Assert.AreEqual(1, errors.Count);
            Assert.IsInstanceOf(expected, errors[0].TheError);
            Assert.AreEqual(ErrorSeverity.Error, ((SimpleError)errors[0].TheError).Severity);
        }

        /// <summary>
        /// Without a primary component, the preview toggle of a child component must work for other build targets.
        /// </summary>
        /// <param name="force">Whether the toggle is on.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ChildOnly_PcTarget_FollowsForcePreview(bool force)
        {
            builder.Root.GetComponent<PlatformTargetSettings>().buildTarget = Models.BuildTarget.PC;
            var settings = child.AddComponent<MaterialConversionSettings>();
            settings.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
            settings.forceMaterialPreview = force;

            node = Instantiate(new ComputeContext("force preview test"));
            node.OnFrame(original, proxy);

            Assert.AreSame(force ? replacementA : source, proxy.sharedMaterial);
        }

        /// <summary>
        /// Converting an invisible lilToon material explicitly must display it, even when the previous preview of the
        /// same content and equal settings is still alive.
        /// </summary>
        [Test]
        public void InvisibleMaterial_ExplicitSetting_IsDisplayed()
        {
            IgnoreWithoutSupportedLilToon();
            source.shader = Shader.Find("lilToon");
            source.SetFloat("_Invisible", 1.0f);
            var root = AddConverterSettings();

            node = Instantiate(new ComputeContext("invisible preview test"));
            node.OnFrame(original, proxy);
            Assert.AreEqual("VRChat/Mobile/Particles/Additive", proxy.sharedMaterial.shader.name);

            root.additionalMaterialConvertSettings = new[]
            {
                new AdditionalMaterialConvertSettings
                {
                    targetMaterial = source,
                    materialConvertSettings = new ToonLitConvertSettings { generateQuestTextures = false },
                },
            };
            var newNode = Instantiate(new ComputeContext("visible preview test"));
            try
            {
                proxy.sharedMaterials = original.sharedMaterials;
                newNode.OnFrame(original, proxy);
                Assert.AreEqual("VRChat/Mobile/Toon Lit", proxy.sharedMaterial.shader.name);
            }
            finally
            {
                newNode.Dispose();
            }
        }

        /// <summary>
        /// An explicit setting must also display an invisible lilToon material which another preview filter replaced.
        /// </summary>
        /// <param name="hasRoot">Whether the avatar has a primary component.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void InvisibleMaterial_ReplacedByUpstream_ExplicitSetting_IsDisplayed(bool hasRoot)
        {
            IgnoreWithoutSupportedLilToon();
            source.shader = Shader.Find("lilToon");
            source.SetFloat("_Invisible", 1.0f);
            upstream.shader = source.shader;
            upstream.SetFloat("_Invisible", 1.0f);
            if (hasRoot)
            {
                AddConverterSettings();
            }
            AddChildSettings(new AdditionalMaterialConvertSettings
            {
                targetMaterial = source,
                materialConvertSettings = new ToonLitConvertSettings { generateQuestTextures = false },
            });
            proxy.sharedMaterials = new[] { upstream };
            var registry = new ObjectRegistry(builder.Root.transform);
            RegisterUpstream(registry);

            node = Instantiate(new ComputeContext("upstream invisible preview test"), registry);
            node.OnFrame(original, proxy);

            Assert.AreEqual("VRChat/Mobile/Toon Lit", proxy.sharedMaterial.shader.name);
        }

        private static void IgnoreWithoutSupportedLilToon()
        {
            if (Shader.Find("lilToon") == null)
            {
                Assert.Ignore("lilToon shader not found.");
            }
            if (AssetUtility.LilToonVersion < new SemVer(1, 10, 0) || AssetUtility.LilToonVersion >= new SemVer(3, 0, 0))
            {
                Assert.Ignore($"lilToon version {AssetUtility.LilToonVersion} is not supported.");
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, int maxFrames)
        {
            for (var i = 0; i < maxFrames && !condition(); i++)
            {
                yield return null;
                ComputeContext.FlushInvalidates();
            }
        }

        private static AdditionalMaterialConvertSettings Replace(Material target, Material replacement)
        {
            return new AdditionalMaterialConvertSettings
            {
                targetMaterial = target,
                materialConvertSettings = new MaterialReplaceSettings { material = replacement },
            };
        }

        private static string Describe(Material material)
        {
            return material == null ? "None" : $"{material.name} ({material.shader.name}, {(material.HasProperty("_Color") ? material.color : default)})";
        }

        private bool Configure(string config)
        {
            var hasRoot = !config.EndsWith("Only") && !config.StartsWith("childOnly");
            var root = hasRoot ? AddConverterSettings() : null;
            switch (config)
            {
                case "default":
                case "upstreamDefault":
                    break;
                case "root":
                case "upstreamRoot":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    break;
                case "child":
                case "childOnly":
                case "upstreamChild":
                    AddChildSettings(Replace(source, replacementA));
                    break;
                case "swap":
                case "swapOnly":
                case "upstreamSwap":
                    AddSwap(source, replacementA);
                    break;
                case "childOnlyOtherTarget":
                    AddChildSettings(Replace(upstream, replacementA));
                    break;
                case "nestedConverterOnly":
                    child.AddComponent<AvatarConverterSettings>().additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    break;
                case "unsetTargetOnRoot":
                    root.additionalMaterialConvertSettings = new[] { new AdditionalMaterialConvertSettings(), Replace(source, replacementA) };
                    break;
                case "unsetTargetOnChild":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    AddChildSettings(new AdditionalMaterialConvertSettings());
                    break;
                case "unsetReplacement":
                    root.additionalMaterialConvertSettings = new[] { Replace(upstream, null), Replace(source, replacementA) };
                    break;
                case "unsetReplacementOfSource":
                case "upstreamUnsetReplacement":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, null) };
                    break;
                case "unsetSwap":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    AddSwap(null, null);
                    break;
                case "disallowedReplacement":
                    root.additionalMaterialConvertSettings = new[] { Replace(source, upstream) };
                    break;
                case "emptySlot":
                    root.removeExtraMaterialSlots = false;
                    root.additionalMaterialConvertSettings = new[] { Replace(source, replacementA) };
                    original.sharedMaterials = new[] { source, null };
                    break;
                case "upstreamTargetedByRootAndSourceByChild":
                    root.additionalMaterialConvertSettings = new[] { Replace(upstream, replacementB) };
                    AddChildSettings(Replace(source, replacementA));
                    break;
                default:
                    throw new ArgumentException(config);
            }
            return config.StartsWith("upstream");
        }

        private AvatarConverterSettings AddConverterSettings()
        {
            var settings = builder.Root.AddComponent<AvatarConverterSettings>();
            settings.ndmfPhase = AvatarConverterNdmfPhase.Optimizing;
            settings.defaultMaterialConvertSettings = new ToonLitConvertSettings { generateQuestTextures = false };
            return settings;
        }

        private void AddChildSettings(AdditionalMaterialConvertSettings setting)
        {
            child.AddComponent<MaterialConversionSettings>().additionalMaterialConvertSettings = new[] { setting };
        }

        private MaterialSwap AddSwap(Material target, Material replacement)
        {
            var swap = child.AddComponent<MaterialSwap>();
            swap.materialMappings.Add(new MaterialSwap.MaterialMapping { originalMaterial = target, replacementMaterial = replacement });
            return swap;
        }

        /// <summary>
        /// Instantiates the preview in the way NDMF does, from the groups of the filters of both phases.
        /// </summary>
        private IRenderFilterNode Instantiate(ComputeContext context, ObjectRegistry registry = null)
        {
#if VQT_NDMF_HAS_PROP_CACHE_DEBUG
            // GetAvatarRoots() is cached until NDMF receives a hierarchy event, which does not occur within a test.
            PropCacheDebug.InvalidateAllCaches();
            var groups = new[] { AvatarConverterNdmfPhase.Transforming, AvatarConverterNdmfPhase.Optimizing }
                .Select(phase => new MaterialConversionFilter(phase))
                .SelectMany(filter => filter.GetTargetGroups(new ComputeContext("groups")).Select(group => (filter, group)))
                .Where(pair => pair.group.Renderers.Contains(original))
                .ToArray();
#else
            // The caches cannot be cleared before NDMF 1.10.0, so make the group which GetTargetGroups would return.
            var component = (Component)ComponentUtility.GetPrimaryMaterialConversionComponent(builder.Root);
            var filter = new MaterialConversionFilter(AvatarConverterPassUtility.ResolveAvatarConverterNdmfPhase(builder.Root));
            var groups = new[] { (filter, group: RenderGroup.For(original).WithData<Component>(component != null ? component : builder.Root.transform)) };
#endif
            Assert.LessOrEqual(groups.Length, 1);
            if (groups.Length == 0)
            {
                return null;
            }

            using (new ObjectRegistryScope(registry ?? new ObjectRegistry(builder.Root.transform)))
            {
                return groups[0].filter.Instantiate(groups[0].group, new[] { ((Renderer)original, (Renderer)proxy) }, context).Result;
            }
        }

        private List<ErrorContext> Build(bool isUpstream)
        {
            if (ModularAvatarUtility.IsLegacyVersion() || ModularAvatarUtility.IsBreakingVersion())
            {
                Assert.Ignore("The build does not convert avatars with unsupported versions of Modular Avatar.");
            }

            var context = new BuildContext(builder.Root, null);
            using (new ObjectRegistryScope(context.ObjectRegistry))
            {
                if (isUpstream)
                {
                    RegisterUpstream(context.ObjectRegistry);
                }
                return ErrorReport.CaptureErrors(() =>
                {
                    AvatarConverterTransformingPass.Instance.RunForTest(context);
                    AvatarConverterOptimizingPass.Instance.RunForTest(context);
                });
            }
        }

        private void RegisterUpstream(IObjectRegistry registry)
        {
            using (new ObjectRegistryScope(registry))
            {
                ObjectRegistry.RegisterReplacedObject(source, upstream);
            }
        }

        private Material CreateMaterial(string shaderName, string name)
        {
            var shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader);
            return Track(new Material(shader) { name = name });
        }

        private T Track<T>(T obj)
            where T : Object
        {
            objects.Add(obj);
            return obj;
        }

        private void TrackIfGenerated(Material material)
        {
            if (material != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material)))
            {
                Track(material);
            }
        }
    }
}
