// <copyright file="AsyncCallbackRequestTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Models.VRChat;
using NUnit.Framework;
using UnityEngine;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Tests that failures in texture readback callbacks reach the caller.
    /// </summary>
    public class AsyncCallbackRequestTests
    {
        /// <summary>
        /// Test that an exception thrown from the completion callback is rethrown on every wait.
        /// </summary>
        [Test]
        public void TextureGPUReadbackRequest_ThrowingCompletion_IsRethrownByWaitForCompletion()
        {
            WithRenderTexture((rt) =>
            {
                var request = new TextureGPUReadbackRequest(rt, false, (tex) =>
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                    throw new NotSupportedException("test");
                });

                var e = Assert.Throws<NotSupportedException>(() => request.WaitForCompletion());
                Assert.AreEqual("test", e.Message);
                Assert.Throws<NotSupportedException>(() => request.WaitForCompletion());
            });
        }

        /// <summary>
        /// Test that an exception passes through a request which is waited for in the callback of another request.
        /// </summary>
        [Test]
        public void TextureGPUReadbackRequest_ThrowingNestedCompletion_IsRethrownByOuterRequest()
        {
            WithRenderTexture((rt) =>
            {
                var request = new TextureGPUReadbackRequest(rt, false, (outer) =>
                {
                    UnityEngine.Object.DestroyImmediate(outer);
                    new TextureGPUReadbackRequest(rt, false, (inner) =>
                    {
                        UnityEngine.Object.DestroyImmediate(inner);
                        throw new NotSupportedException("test");
                    }).WaitForCompletion();
                });

                Assert.Throws<NotSupportedException>(() => request.WaitForCompletion());
            });
        }

        /// <summary>
        /// Test that a successful request does not throw.
        /// </summary>
        [Test]
        public void TextureGPUReadbackRequest_Success_DoesNotThrow()
        {
            WithRenderTexture((rt) =>
            {
                Texture2D result = null;
                Assert.DoesNotThrow(() => new TextureGPUReadbackRequest(rt, false, (tex) => result = tex).WaitForCompletion());
                using var disposable = DisposableObject.New(result);
                Assert.AreEqual(4, result.width);
            });
        }

        /// <summary>
        /// Test that a failure after the readback of a generated texture is reported as a failure of the material.
        /// </summary>
        [Test]
        public void ConvertMaterialsForMobile_FailureInReadbackCallback_ThrowsMaterialConversionException()
        {
            // A cached texture would complete without the readback.
            CacheManager.Texture.Clear();

            using var texture = DisposableObject.New(new Texture2D(4, 4));
            using var material = DisposableObject.New(new Material(Shader.Find("Standard")) { mainTexture = texture.Object });
            var map = new Dictionary<Material, IMaterialConvertSettings> { [material.Object] = new ToonLitConvertSettings() };
            var converter = new AvatarConverter(new MaterialWrapperBuilder());

            var e = Assert.Throws<MaterialConversionException>(() => converter.ConvertMaterialsForMobile(map, false, string.Empty, FailOnConverted, false));
            Assert.AreEqual(material.Object, e.SourceObject);
            Assert.IsInstanceOf<NotSupportedException>(e.InnerException);

            void FailOnConverted(int total, int index, Material original, Material converted)
            {
                if (converted != null)
                {
                    UnityEngine.Object.DestroyImmediate(converted.mainTexture);
                    UnityEngine.Object.DestroyImmediate(converted);
                    throw new NotSupportedException("test");
                }
            }
        }

        private static void WithRenderTexture(Action<RenderTexture> action)
        {
            var rt = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(Texture2D.whiteTexture, rt);
                action(rt);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
