// <copyright file="GeneratedTextureRegistrationTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Tests that textures generated in the build are registered to NDMF's <see cref="ObjectRegistry"/> with their source textures,
    /// so that other tools which run after VRCQuestTools can find the original.
    /// </summary>
    public class GeneratedTextureRegistrationTests
    {
        private readonly List<Object> objects = new List<Object>();
        private NdmfTestAvatarBuilder builder;

        /// <summary>
        /// Cleans up objects created during the test.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            builder?.Destroy();
            builder = null;
            foreach (var o in objects)
            {
                Object.DestroyImmediate(o);
            }
            objects.Clear();
        }

        /// <summary>
        /// Each generated texture must be traced back to the texture of its own material, and a texture replaced by an upstream
        /// tool must be traced back to the original.
        /// </summary>
        [Test]
        public void Convert_RegistersGeneratedTextures()
        {
            if (ModularAvatarUtility.IsLegacyVersion() || ModularAvatarUtility.IsBreakingVersion())
            {
                Assert.Ignore("Avatars are not converted with unsupported Modular Avatar.");
            }

            builder = new NdmfTestAvatarBuilder();
            builder.Root.AddComponent<PlatformTargetSettings>().buildTarget = Models.BuildTarget.Android;
            var settings = builder.Root.AddComponent<AvatarConverterSettings>();
            settings.ndmfPhase = AvatarConverterNdmfPhase.Optimizing;
            settings.defaultMaterialConvertSettings = new ToonLitConvertSettings();
            settings.removeExtraMaterialSlots = false; // The mesh of this test has no submeshes.

            var texture1 = Track(new Texture2D(8, 8) { name = "texture1" });
            var texture2 = Track(new Texture2D(8, 8) { name = "texture2" });
            var upstreamTexture = Track(new Texture2D(8, 8) { name = "upstream" });
            var mesh = Track(new Mesh());
            var smr = builder.AddSkinnedMeshRenderer("Body", mesh, CreateMaterial(texture1), CreateMaterial(upstreamTexture), CreateMaterial(null));

            var context = new BuildContext(builder.Root, null);
            using (new ObjectRegistryScope(context.ObjectRegistry))
            {
                ObjectRegistry.RegisterReplacedObject(texture2, upstreamTexture);
                AvatarConverterOptimizingPass.Instance.RunForTest(context);

                var materials = smr.sharedMaterials;
                foreach (var material in materials)
                {
                    Assert.AreEqual("VRChat/Mobile/Toon Lit", material.shader.name);
                    Track(material);
                    Track(material.mainTexture);
                }

                Assert.AreNotSame(texture1, materials[0].mainTexture);
                Assert.AreSame(texture1, ObjectRegistry.GetReference(materials[0].mainTexture).Object);
                Assert.AreNotSame(upstreamTexture, materials[1].mainTexture);
                Assert.AreSame(texture2, ObjectRegistry.GetReference(materials[1].mainTexture).Object);
                Assert.AreSame(materials[2].mainTexture, ObjectRegistry.GetReference(materials[2].mainTexture).Object, "A texture without a source is not registered.");
            }
        }

        private Material CreateMaterial(Texture mainTexture)
        {
            return Track(new Material(Shader.Find("Standard")) { mainTexture = mainTexture });
        }

        private T Track<T>(T obj)
            where T : Object
        {
            objects.Add(obj);
            return obj;
        }
    }
}
