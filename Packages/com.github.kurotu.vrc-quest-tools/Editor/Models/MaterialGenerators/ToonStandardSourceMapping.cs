// <copyright file="ToonStandardSourceMapping.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using UnityEngine;
using UnityEngine.Rendering;
using static KRT.VRCQuestTools.Models.ToonStandardGenerator;

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Maps a source material to Toon Standard specific values.
    /// Shader-neutral values are read through the source interfaces (<see cref="IAlbedoSource"/> etc.) instead.
    /// </summary>
    internal abstract class ToonStandardSourceMapping
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ToonStandardSourceMapping"/> class.
        /// </summary>
        /// <param name="settings">Convert settings.</param>
        /// <param name="sharedBlackTexture">Shared black texture to disable emission.</param>
        protected ToonStandardSourceMapping(ToonStandardConvertSettings settings, Texture2D sharedBlackTexture)
        {
            Settings = settings;
            SharedBlackTexture = sharedBlackTexture;
        }

        /// <summary>
        /// Gets the settings for the material conversion.
        /// </summary>
        protected ToonStandardConvertSettings Settings { get; }

        /// <summary>
        /// Gets the shared black texture to disable emission.
        /// </summary>
        protected Texture2D SharedBlackTexture { get; }

        /// <summary>
        /// Creates the Toon Standard mapping for the material.
        /// </summary>
        /// <param name="material">Source material.</param>
        /// <param name="settings">Convert settings.</param>
        /// <param name="sharedBlackTexture">Shared black texture to disable emission.</param>
        /// <returns>The mapping, or null when the material has no Toon Standard mapping.</returns>
        internal static ToonStandardSourceMapping Create(MaterialBase material, ToonStandardConvertSettings settings, Texture2D sharedBlackTexture)
        {
            if (material is LilToonMaterial lilMaterial)
            {
                return new LilToonToonStandardMapping(lilMaterial, settings, sharedBlackTexture);
            }

            if (material is PoiyomiMaterial poiyomiMaterial)
            {
                return new PoiyomiToonStandardMapping(poiyomiMaterial, settings, sharedBlackTexture);
            }

            return null;
        }

        /// <summary>
        /// Converts internal material to Toon Standard.
        /// </summary>
        /// <returns>Toon Standard Material.</returns>
        internal abstract Material ConvertToToonStandard();

        /// <summary>
        /// Gets the main color of the material.
        /// </summary>
        /// <returns>Main color.</returns>
        internal abstract Color GetMainColor();

        /// <summary>
        /// Gets the normal map texture scale and offset of the material.
        /// </summary>
        /// <returns>Scale and offset.</returns>
        internal abstract (Vector2 Scale, Vector2 Offset) GetNormalMapST();

        /// <summary>
        /// Gets the culling mode of the material.
        /// </summary>
        /// <returns>Culling mode.</returns>
        internal abstract CullMode GetCulling();

        /// <summary>
        /// Gets the material should use shadow.
        /// </summary>
        /// <returns>True if the material should use shadow ramp.</returns>
        internal abstract bool GetUseShadowRamp();

        /// <summary>
        /// Gets how much the main color tints shadows when the shadow ramp is generated.
        /// </summary>
        /// <returns>Shadow tint.</returns>
        internal virtual float GetShadowTint()
        {
            return 0.0f;
        }

        /// <summary>
        /// Gets the min brightness of the material.
        /// </summary>
        /// <returns>Minimum brightness.</returns>
        internal abstract float GetMinBrightness();

        /// <summary>
        /// Darkens the main color by <see cref="GetMinBrightness"/>, so that a fully lit surface is as bright as in the source
        /// shader.
        /// </summary>
        /// <param name="mainColor">Main color in sRGB.</param>
        /// <returns>Main color in sRGB.</returns>
        internal Color CompensateMinBrightness(Color mainColor)
        {
            // The source shaders raise the light to the min brightness only when it is darker, while Toon Standard always
            // adds the min brightness to the light.
            var minBrightness = GetMinBrightness();
            return minBrightness > 0.0f ? ScaleRGB(mainColor.linear, 1.0f / (1.0f + minBrightness)).gamma : mainColor;
        }

        /// <summary>
        /// Gets the occulusion map texture scale and offset of the material.
        /// </summary>
        /// <returns>Scale and offset.</returns>
        internal abstract (Vector2 Scale, Vector2 Offset) GetOcculusionMapST();

        /// <summary>
        /// Gets the material should use specular.
        /// </summary>
        /// <returns>True if the material should use specular.</returns>
        internal abstract bool GetUseSpecular();

        /// <summary>
        /// Gets the material should use metallic map.
        /// </summary>
        /// <returns>True if the material should use metallic map.</returns>
        internal abstract bool GetUseMetallicMap();

        /// <summary>
        /// Gets the metallic map texture scale and offset of the material.
        /// </summary>
        /// <returns>Scale and offset.</returns>
        internal abstract (Vector2 Scale, Vector2 Offset) GetMetallicMapST();

        /// <summary>
        /// Gets the metallic strength of the material.
        /// </summary>
        /// <returns>Metallic strength.</returns>
        internal abstract float GetMetallicStrength();

        /// <summary>
        /// Gets the material should use gloss map.
        /// </summary>
        /// <returns>True if the material should use gloss map.</returns>
        internal abstract bool GetUseGlossMap();

        /// <summary>
        /// Gets the gloss map texture scale and offset of the material.
        /// </summary>
        /// <returns>Scale and offset.</returns>
        internal abstract (Vector2 Scale, Vector2 Offset) GetGlossMapST();

        /// <summary>
        /// Gets the gloss strength of the material.
        /// </summary>
        /// <returns>Gloss strength.</returns>
        internal abstract float GetGlossStrength();

        /// <summary>
        /// Gets the sharpness of the material.
        /// </summary>
        /// <returns>Sharpness.</returns>
        internal abstract float GetSharpness();

        /// <summary>
        /// Gets the reflectance of the material.
        /// </summary>
        /// <returns>Reflectance.</returns>
        internal abstract float GetReflectance();

        /// <summary>
        /// Gets the material should use matcap.
        /// </summary>
        /// <returns>True if the material should use matcap.</returns>
        internal abstract bool GetUseMatcap();

        /// <summary>
        /// Gets the material should use matcap mask.
        /// </summary>
        /// <returns>True if the material should use matcap mask.</returns>
        internal abstract bool GetUseMatcapMask();

        /// <summary>
        /// Gets the matcap mask texture scale and offset of the material.
        /// </summary>
        /// <returns>Scale and offset.</returns>
        internal abstract (Vector2 Scale, Vector2 Offset) GetMatcapMaskST();

        /// <summary>
        /// Gets the matcap mask strength of the material.
        /// </summary>
        /// <returns>Matcap mask strength.</returns>
        internal abstract float GetMatcapMaskStrength();

        /// <summary>
        /// Gets the material should use rim lighting.
        /// </summary>
        /// <returns>True if the material should use rim lighting.</returns>
        internal abstract bool GetUseRimLighting();

        /// <summary>
        /// Gets the rim color of the material.
        /// </summary>
        /// <returns>Rim color.</returns>
        internal abstract Color GetRimColor();

        /// <summary>
        /// Gets the rim albedo tint of the material.
        /// </summary>
        /// <returns>Rim Albedo Tint.</returns>
        internal abstract float GetRimAlbedoTint();

        /// <summary>
        /// Gets the rim intensity of the material.
        /// </summary>
        /// <returns>Rim Intensity.</returns>
        internal abstract float GetRimIntensity();

        /// <summary>
        /// Gets the rim range of the material.
        /// </summary>
        /// <returns>Rim range.</returns>
        internal abstract float GetRimRange();

        /// <summary>
        /// Gets the rim softness of the material.
        /// </summary>
        /// <returns>Rim softness.</returns>
        internal abstract float GetRimSoftness();

        /// <summary>
        /// Gets the rim environmental of the material.
        /// </summary>
        /// <returns>Rim environment.</returns>
        internal abstract bool GetRimEnvironmental();

        /// <summary>
        /// Gets the matcap type of the material.
        /// </summary>
        /// <returns>Matcap type.</returns>
        internal abstract ToonStandardMaterialWrapper.MatcapTypeMode GetMapcapType();

        /// <summary>
        /// Generates the shadow ramp of the material.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GenerateShadowRamp(Action<Texture2D> completion);

        /// <summary>
        /// Generates the metallic map of the material.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GenerateMetallicMap(Action<Texture2D> completion);

        /// <summary>
        /// Generates the gloss map of the material.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GenerateGlossMap(Action<Texture2D> completion);

        /// <summary>
        /// Generates the matcap of the material.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GenerateMatcap(Action<Texture2D> completion);

        /// <summary>
        /// Generates the matcap mask of the material.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GenerateMatcapMask(Action<Texture2D> completion);

        /// <summary>
        /// Generates a packed mask texture from the given texture pack.
        /// </summary>
        /// <param name="pack">Texture pack configuration.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Async callback request.</returns>
        internal abstract AsyncCallbackRequest GeneratePackedMask(TexturePack pack, Action<Texture2D> completion);

        /// <summary>
        /// Gets the source textures of the matcap, the most representative one first.
        /// </summary>
        /// <returns>Source textures without null. Empty when no texture is used.</returns>
        internal abstract Texture[] GetMatcapSourceTextures();

        /// <summary>
        /// Gets the source textures which the packed mask is baked from, in the order of the masks in the pack.
        /// </summary>
        /// <param name="pack">Texture pack configuration.</param>
        /// <returns>Source textures without null. Empty when no texture is used.</returns>
        internal abstract Texture[] GetPackedMaskSourceTextures(TexturePack pack);

        /// <summary>
        /// Gets the platform override settings for matcap.
        /// </summary>
        /// <returns>Platform override settings, or null if none.</returns>
        internal abstract (int MaxTextureSize, TextureFormat Format)? GetMatcapPlatformOverride();

        /// <summary>
        /// Gets the platform override settings for packed mask.
        /// </summary>
        /// <param name="pack">The texture pack for which to get overrides.</param>
        /// <returns>Platform override settings, or null if none.</returns>
        internal abstract (int MaxTextureSize, TextureFormat Format)? GetPackedMaskPlatformOverride(TexturePack pack);

        /// <summary>
        /// Darkens the color of an additive matcap which is multiplied by the albedo in the source shader, because Toon
        /// Standard cannot multiply an additive matcap by the albedo.
        /// </summary>
        /// <param name="linearColor">Linear color of the matcap.</param>
        /// <param name="albedoMix">Ratio by which the matcap is multiplied by the albedo (0-1).</param>
        /// <returns>Linear color.</returns>
        protected static Color DarkenMatcapByAlbedoMix(Color linearColor, float albedoMix)
        {
            // The attenuation is defined for sRGB values.
            const float attenuation = 0.8f;
            return ScaleRGB(linearColor, Mathf.GammaToLinearSpace(1.0f - (Mathf.Clamp01(albedoMix) * attenuation)));
        }

        /// <summary>
        /// Multiplies RGB of a color.
        /// </summary>
        /// <param name="color">Color.</param>
        /// <param name="scale">Scale.</param>
        /// <returns>Scaled color with the same alpha.</returns>
        protected static Color ScaleRGB(Color color, float scale)
        {
            return new Color(color.r * scale, color.g * scale, color.b * scale, color.a);
        }

        /// <summary>
        /// Splits a lilToon rim light into the color and the intensity of Toon Standard. lilToon adds the color as it is, so
        /// the intensity is 1 for an opaque color. Toon Standard cannot add more than 1, so a brighter rim is limited to it.
        /// </summary>
        /// <param name="linearColor">Linear rim color, whose alpha is the strength. The color can exceed 1.</param>
        /// <param name="averageTexture">
        /// Average linear color of the rim texture multiplied by its alpha. Toon Standard has no rim texture, so it is applied
        /// to the whole rim.
        /// </param>
        /// <returns>Rim color in sRGB and rim intensity.</returns>
        protected static (Color Color, float Intensity) GetLilToonRimLight(Color linearColor, Color averageTexture)
        {
            var textureBrightness = averageTexture.maxColorComponent;
            var tint = textureBrightness > 0.0f ? averageTexture / textureBrightness : Color.white;
            var color = linearColor * tint;
            color.a = 1.0f;

            // An HDR color with a low alpha is not brighter than 1 as a whole, so the excess goes to the intensity.
            var intensity = linearColor.a * textureBrightness * Mathf.Max(1.0f, color.maxColorComponent);
            return (Utils.ColorUtility.LinearToLdr(color), Mathf.Clamp01(intensity));
        }

        /// <summary>
        /// Fits the rim range and softness of Toon Standard to a lilToon rim light.
        /// </summary>
        /// <remarks>
        /// With x = 1 - NdotV, lilToon ramps linearly from border - blur / 2 to border + blur / 2 over pow(x, fresnelPower),
        /// while Toon Standard uses smoothstep(1 - range - softness, 1 - range + softness, x). Both ramps end at the same x
        /// and have the same value where lilToon reaches 25%. The start of the lilToon ramp is not used, because it is far
        /// from where the rim becomes visible when it is close to 0.
        /// </remarks>
        /// <param name="border">Border of lilToon.</param>
        /// <param name="blur">Blur of lilToon.</param>
        /// <param name="fresnelPower">Fresnel power of lilToon.</param>
        /// <returns>Rim range and softness.</returns>
        protected static (float Range, float Softness) GetLilToonRimShape(float border, float blur, float fresnelPower)
        {
            const float matchedLevel = 0.25f;
            const float smoothstepAtMatchedLevel = 0.32635f; // smoothstep(0, 1, 0.32635) = 0.25
            const float minSoftness = 0.01f; // smoothstep is undefined for 0.

            var power = 1.0f / Mathf.Max(fresnelPower, 0.01f);
            var rampStart = Mathf.Clamp01(border - (blur * 0.5f));
            var rampEnd = Mathf.Clamp01(border + (blur * 0.5f));
            var end = Mathf.Pow(rampEnd, power);
            var matched = Mathf.Pow(Mathf.Lerp(rampStart, rampEnd, matchedLevel), power);
            var softness = Mathf.Clamp((end - matched) / (2.0f * (1.0f - smoothstepAtMatchedLevel)), minSoftness, 1.0f);
            return (Mathf.Clamp01(1.0f - end + softness), softness);
        }

        /// <summary>
        /// Uses the main texture as the emission map for an untextured emission which is multiplied by the main color,
        /// because Toon Standard multiplies only the emission map and the emission color.
        /// </summary>
        /// <param name="material">Toon Standard material.</param>
        /// <param name="mainTexture">Main texture of the source.</param>
        /// <param name="mainScale">Main texture tiling.</param>
        /// <param name="mainOffset">Main texture offset.</param>
        protected static void UseMainTextureAsEmissionMap(ToonStandardMaterialWrapper material, Texture mainTexture, Vector2 mainScale, Vector2 mainOffset)
        {
            material.EmissionMap = mainTexture;
            material.EmissionMapTextureScale = mainScale;
            material.EmissionMapTextureOffset = mainOffset;
        }

        /// <summary>
        /// Gets the constant part of an emission which is multiplied by the main color by the given ratio, for an emission
        /// map other than the main texture: the texture part cannot be multiplied, but the main color can.
        /// </summary>
        /// <param name="material">Source material.</param>
        /// <param name="strength">Ratio by which the emission is multiplied by the main color (0-1).</param>
        /// <returns>Opaque tint for the emission color in linear space.</returns>
        protected static Color GetMainColorTint(Material material, float strength)
        {
            var mainTint = Utils.ColorUtility.LimitIntensity(Utils.ColorUtility.GetLinearColor(material, "_Color"), 1.0f);
            var tint = Color.Lerp(Color.white, mainTint, Mathf.Clamp01(strength));
            tint.a = 1.0f;
            return tint;
        }

        /// <summary>
        /// Bakes a matcap texture multiplied by a color. Each pixel is clamped to 1.
        /// </summary>
        /// <param name="matcap">Matcap texture of the source. Null is treated as white.</param>
        /// <param name="linearColor">Linear color to multiply. The alpha is ignored.</param>
        /// <param name="completion">Completion action.</param>
        /// <returns>Request to wait.</returns>
        protected AsyncCallbackRequest BakeMatcap(Texture matcap, Color linearColor, Action<Texture2D> completion)
        {
            return BakeMatcap(matcap, linearColor, Color.clear, completion);
        }

        /// <summary>
        /// Bakes a matcap texture multiplied by a color over a background color. Each pixel is clamped to 1.
        /// </summary>
        /// <param name="matcap">Matcap texture of the source. Null is treated as white.</param>
        /// <param name="linearColor">Linear color to multiply. The alpha is ignored.</param>
        /// <param name="background">Color behind the transparent part of the matcap, because Toon Standard ignores the alpha of the matcap. <see cref="Color.clear"/> ignores the alpha.</param>
        /// <param name="completion">Completion action.</param>
        /// <returns>Request to wait.</returns>
        protected AsyncCallbackRequest BakeMatcap(Texture matcap, Color linearColor, Color background, Action<Texture2D> completion)
        {
            var mat = new Material(Shader.Find("Hidden/VRCQuestTools/Multiply"));
            mat.SetTexture("_Texture0", matcap);
            linearColor.a = 1.0f;
            Utils.ColorUtility.SetLinearColor(mat, "_Texture0Color", linearColor);
            mat.SetColor("_BackgroundColor", background);

            var matcapWidth = matcap ? matcap.width : 4;
            var matcapHeight = matcap ? matcap.height : 4;

            // Check platform override settings from source texture
            var platformOverride = TextureUtility.GetBestPlatformOverrideSettings(matcap);
            var matcapLimit = TextureUtility.NormalizeMaxTextureSize((int)Settings.matcapMaxTextureSize) ?? (int)Settings.maxTextureSize;
            var maxTextureSize = platformOverride?.MaxTextureSize ?? matcapLimit;

            var (width, height) = TextureUtility.AspectFitReduction(matcapWidth, matcapHeight, maxTextureSize);
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(null, rt, mat);

            return TextureUtility.RequestReadbackRenderTexture(rt, true, false, (tex) =>
            {
                UnityEngine.Object.DestroyImmediate(mat);
                RenderTexture.ReleaseTemporary(rt);
                completion?.Invoke(tex);
            });
        }
    }
}
