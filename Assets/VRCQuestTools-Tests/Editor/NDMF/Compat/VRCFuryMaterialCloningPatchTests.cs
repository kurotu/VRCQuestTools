// <copyright file="VRCFuryMaterialCloningPatchTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Tests for <see cref="VRCFuryMaterialCloningPatch"/>.
    /// </summary>
    public class VRCFuryMaterialCloningPatchTests
    {
        private readonly List<Object> objects = new List<Object>();

        /// <summary>Destroys the temporary test assets.</summary>
        [TearDown]
        public void TearDown()
        {
            MaterialOriginTracker.Clear();
            foreach (var obj in objects)
            {
                Object.DestroyImmediate(obj);
            }

            objects.Clear();
        }

        /// <summary>The postfix registers material clones and ignores other objects.</summary>
        [Test]
        public void PostfixRegistersOnlyMaterials()
        {
            var source = CreateMaterial();
            var clone = CreateMaterial();
            var mesh = new Mesh();
            objects.Add(mesh);

            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, mesh);
            Assert.AreSame(clone, MaterialOriginTracker.GetOriginalMaterial(clone));
            Assert.DoesNotThrow(() => VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(mesh, source));
            Assert.DoesNotThrow(() => VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(null, null));

            VRCFuryMaterialCloningPatch.MarkClonedFromPostfix(clone, source);
            Assert.AreSame(source, MaterialOriginTracker.GetOriginalMaterial(clone));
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
            Assert.AreSame(source, MaterialOriginTracker.GetOriginalMaterial(clone));
        }

        private Material CreateMaterial()
        {
            var material = new Material(Shader.Find("Standard")) { name = "SameName" };
            objects.Add(material);
            return material;
        }
    }
}
