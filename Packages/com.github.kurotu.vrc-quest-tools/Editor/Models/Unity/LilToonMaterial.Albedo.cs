// <copyright file="LilToonMaterial.Albedo.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Utils;
using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <content>
    /// Albedo source implementation of lilToon material.
    /// </content>
    internal partial class LilToonMaterial
    {
        /// <inheritdoc/>
        internal override bool RequiresAlbedoTexture(AlbedoBakeRequest request)
        {
            if (request.FoldEmission && (UseEmission || UseEmission2nd))
            {
                return true;
            }
            return Material.mainTexture != null || UsesMatCapMaskForAlbedo(request);
        }

        /// <inheritdoc/>
        internal override Texture[] GetAlbedoSourceTextures(AlbedoBakeRequest request)
        {
            return Material.mainTexture == null && UsesMatCapMaskForAlbedo(request)
                ? new[] { MatCapMask }
                : base.GetAlbedoSourceTextures(request);
        }

        /// <inheritdoc/>
        internal override AsyncCallbackRequest GenerateAlbedo(AlbedoBakeRequest request, Action<Texture2D> completion)
        {
            if (Material.mainTexture == null && UsesMatCapMaskForAlbedo(request))
            {
                // The baked texture takes the size of the main texture, so bake a copy which has a white texture as large as
                // the mask.
                var whiteTexture = CreateWhiteTexture(MatCapMask.width, MatCapMask.height);
                var texturedMat = new LilToonMaterial(new Material(Material));
                texturedMat.Material.mainTexture = whiteTexture;
                return texturedMat.GenerateAlbedo(request, (texture) =>
                {
                    UnityEngine.Object.DestroyImmediate(texturedMat.Material);
                    UnityEngine.Object.DestroyImmediate(whiteTexture);
                    completion?.Invoke(texture);
                });
            }

            if (!request.FoldEmission)
            {
                // Bake a copy which excludes what the target renders by itself.
                var bakeMat = new LilToonMaterial(new Material(Material));
                bakeMat.UseEmission = false;
                bakeMat.UseEmission2nd = false;
                return bakeMat.BakeAlbedo(request, (texture) =>
                {
                    UnityEngine.Object.DestroyImmediate(bakeMat.Material);
                    completion?.Invoke(texture);
                });
            }
            return BakeAlbedo(request, completion);
        }

        private bool UsesMatCapMaskForAlbedo(AlbedoBakeRequest request)
        {
            return request.TargetRendersMatcap && MatCapMask != null && MatCapMainColorReplacement > 0.0f;
        }

        private AsyncCallbackRequest BakeAlbedo(AlbedoBakeRequest request, Action<Texture2D> completion)
        {
            var main = DisposableObject.New(MainBake(Material, 0));
            return EmissionBake(main.Object, Material, request, (texture) =>
            {
                main.Dispose();
                completion?.Invoke(texture);
            });
        }
    }
}
