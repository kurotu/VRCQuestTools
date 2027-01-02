using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KRT.VRCQuestTools.Models;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Utility class for handling textures.
    /// </summary>
    internal static class TextureUtility
    {
        private const int MinimumTextureSize = 4; // needs 4x4 for DXT.

        private static readonly HashSet<TextureFormat> UncompressedFormats = new HashSet<TextureFormat>
        {
            TextureFormat.Alpha8,
            TextureFormat.ARGB32,
            TextureFormat.ARGB4444,
            TextureFormat.BGRA32,
            TextureFormat.R16,
            TextureFormat.R8,
            TextureFormat.RFloat,
            TextureFormat.RG16,
            TextureFormat.RG32,
            TextureFormat.RGB24,
            TextureFormat.RGB48,
            TextureFormat.RGB565,
            TextureFormat.RGB9e5Float,
            TextureFormat.RGBA32,
            TextureFormat.RGBA4444,
            TextureFormat.RGBA64,
            TextureFormat.RGBAFloat,
            TextureFormat.RGBAHalf,
            TextureFormat.RGFloat,
            TextureFormat.RGHalf,
            TextureFormat.RHalf,
            TextureFormat.YUY2,
        };

        // https://docs.unity3d.com/2022.3/Documentation/Manual/class-TextureImporterOverride.html
        private static readonly HashSet<TextureFormat> WindowsFormats = new HashSet<TextureFormat>
        {
            TextureFormat.BC4,
            TextureFormat.BC5,
            TextureFormat.BC6H,
            TextureFormat.BC7,
            TextureFormat.DXT1,
            TextureFormat.DXT1Crunched,
            TextureFormat.DXT5,
            TextureFormat.DXT5Crunched,
        };

        // https://docs.unity3d.com/2022.3/Documentation/Manual/class-TextureImporterOverride.html
        // Contains "partial" formats to simplify.
        private static readonly HashSet<TextureFormat> AndroidFormats = new HashSet<TextureFormat>
        {
            TextureFormat.ASTC_4x4,
            TextureFormat.ASTC_5x5,
            TextureFormat.ASTC_6x6,
            TextureFormat.ASTC_8x8,
            TextureFormat.ASTC_10x10,
            TextureFormat.ASTC_12x12,
            TextureFormat.ASTC_HDR_4x4,
            TextureFormat.ASTC_HDR_5x5,
            TextureFormat.ASTC_HDR_6x6,
            TextureFormat.ASTC_HDR_8x8,
            TextureFormat.ASTC_HDR_10x10,
            TextureFormat.ASTC_HDR_12x12,
            TextureFormat.ETC2_RGB,
            TextureFormat.ETC2_RGBA1,
            TextureFormat.ETC2_RGBA8,
            TextureFormat.ETC2_RGBA8Crunched,
            TextureFormat.ETC_RGB4,
            TextureFormat.ETC_RGB4Crunched,
            TextureFormat.EAC_R,
            TextureFormat.EAC_R_SIGNED,
            TextureFormat.EAC_RG,
            TextureFormat.EAC_RG_SIGNED,
        };

        // https://docs.unity3d.com/2022.3/Documentation/Manual/class-TextureImporterOverride.html
        // Contains "partial" formats to simplify.
        private static readonly HashSet<TextureFormat> IosFormats = new HashSet<TextureFormat>
        {
            TextureFormat.ASTC_4x4,
            TextureFormat.ASTC_5x5,
            TextureFormat.ASTC_6x6,
            TextureFormat.ASTC_8x8,
            TextureFormat.ASTC_10x10,
            TextureFormat.ASTC_12x12,
            TextureFormat.ASTC_HDR_4x4,
            TextureFormat.ASTC_HDR_5x5,
            TextureFormat.ASTC_HDR_6x6,
            TextureFormat.ASTC_HDR_8x8,
            TextureFormat.ASTC_HDR_10x10,
            TextureFormat.ASTC_HDR_12x12,
            TextureFormat.ETC2_RGB,
            TextureFormat.ETC2_RGBA1,
            TextureFormat.ETC2_RGBA8,
            TextureFormat.ETC2_RGBA8Crunched,
            TextureFormat.ETC_RGB4,
            TextureFormat.ETC_RGB4Crunched,
            TextureFormat.EAC_R,
            TextureFormat.EAC_R_SIGNED,
            TextureFormat.EAC_RG,
            TextureFormat.EAC_RG_SIGNED,
            TextureFormat.PVRTC_RGB2,
            TextureFormat.PVRTC_RGB4,
            TextureFormat.PVRTC_RGBA2,
            TextureFormat.PVRTC_RGBA4,
        };

        /// <summary>
        /// Get the TextureFormat to use for compression, with fallback to ASTC_6x6 for NoOverride.
        /// </summary>
        /// <param name="format">Mobile texture format.</param>
        /// <returns>TextureFormat to use for compression.</returns>
        internal static TextureFormat GetCompressionFormat(MobileTextureFormat format)
        {
            return format == MobileTextureFormat.NoOverride ? TextureFormat.ASTC_6x6 : (TextureFormat)format;
        }

        /// <summary>
        /// Creates a minimum empty texture.
        /// </summary>
        /// <returns>Created texture object.</returns>
        internal static Texture2D CreateMinimumEmptyTexture()
        {
            return new Texture2D(MinimumTextureSize, MinimumTextureSize);
        }

        /// <summary>
        /// Saves Texture2D as png asset.
        /// </summary>
        /// <param name="path">Path to save.</param>
        /// <param name="texture">Texture to save.</param>
        /// <param name="mobileFormat">Texture format for mobile build target.</param>
        /// <param name="isSRGB">Texture is sRGB.</param>
        /// <returns>Saved texture asset.</returns>
        internal static Texture2D SaveUncompressedTexture(string path, Texture2D texture, TextureFormat? mobileFormat, bool isSRGB = true, int? maxTextureSize = null)
        {
            var src = texture.isReadable ? texture : CopyAsReadable(texture, isSRGB);
            var png = src.EncodeToPNG();
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path);
            ConfigureTextureImporter(path, mobileFormat, isSRGB, maxTextureSize);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Configures TextureImporter for the texture.
        /// </summary>
        /// <param name="path">Texture path.</param>
        /// <param name="mobileFormat">Texture format for mobile build target.</param>
        /// <param name="isSRGB">Texture is sRGB.</param>
        /// <param name="maxTextureSize">Optional max texture size override for platform settings.</param>
        internal static void ConfigureTextureImporter(string path, TextureFormat? mobileFormat, bool isSRGB = true, int? maxTextureSize = null)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = isSRGB;
            importer.sRGBTexture = isSRGB;
            if (importer.mipmapEnabled)
            {
                importer.streamingMipmaps = true;
            }
            if (mobileFormat.HasValue)
            {
                var androidSettings = new TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = maxTextureSize ?? importer.maxTextureSize,
                    format = (TextureImporterFormat)mobileFormat.Value,
                };
                var iosSettings = new TextureImporterPlatformSettings
                {
                    name = "iPhone",
                    overridden = androidSettings.overridden,
                    maxTextureSize = androidSettings.maxTextureSize,
                    format = androidSettings.format,
                };
                importer.SetPlatformTextureSettings(androidSettings);
                importer.SetPlatformTextureSettings(iosSettings);
            }
            else
            {
                RemovePlatformOverrides(importer);
            }
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Configure TextureImporter for normal map.
        /// </summary>
        /// <param name="path">Texture path.</param>
        /// <param name="mobileFormat">Texture format for mobile build target.</param>
        /// <param name="maxTextureSize">Optional max texture size override for platform settings.</param>
        internal static void ConfigureNormalMapImporter(string path, TextureFormat? mobileFormat, int? maxTextureSize = null)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            importer.alphaIsTransparency = false;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            if (mobileFormat.HasValue)
            {
                var androidSettings = new TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = maxTextureSize ?? importer.maxTextureSize,
                    format = (TextureImporterFormat)mobileFormat.Value,
                };
                var iosSettings = new TextureImporterPlatformSettings
                {
                    name = "iPhone",
                    overridden = androidSettings.overridden,
                    maxTextureSize = androidSettings.maxTextureSize,
                    format = androidSettings.format,
                };
                importer.SetPlatformTextureSettings(androidSettings);
                importer.SetPlatformTextureSettings(iosSettings);
            }
            else
            {
                RemovePlatformOverrides(importer);
            }
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Removes platform-specific overrides from a texture importer.
        /// </summary>
        /// <param name="importer">The texture importer to modify.</param>
        private static void RemovePlatformOverrides(TextureImporter importer)
        {
            var androidSettings = new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = false,
            };
            var iosSettings = new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = false,
            };
            importer.SetPlatformTextureSettings(androidSettings);
            importer.SetPlatformTextureSettings(iosSettings);
        }

        /// <summary>
        /// Loads uncompressed image as Texture2D.
        /// </summary>
        /// <param name="texture">original texture.</param>
        /// <returns>Loaded texture.</returns>
        internal static Texture LoadUncompressedTexture(Texture texture)
        {
            if (texture == null)
            {
                return null;
            }

            if (texture is RenderTexture rt)
            {
                // Depth-only runtime inputs have no color buffer to read back.
                // Keep the input available to the bake shader without trying to convert it.
                if (rt.graphicsFormat == UnityEngine.Experimental.Rendering.GraphicsFormat.None)
                {
                    return rt;
                }

                if (!rt.IsCreated())
                {
                    rt.Create();
                }

                Texture2D newTex = null;
                var request = RequestReadbackRenderTexture(rt, rt.mipmapCount > 1, !rt.isDataSRGB, (result) =>
                {
                    newTex = result;
                });
                request.WaitForCompletion();
                return newTex;
            }

            var path = AssetDatabase.GetAssetPath(texture);

            if (path == "Resources/unity_builtin_extra")
            {
                return (Texture2D)UnityEngine.Object.Instantiate(texture);
            }

            if (!(texture is Texture2D))
            {
                return UnityEngine.Object.Instantiate(texture);
            }

            // unsaved asset
            if (string.IsNullOrEmpty(path))
            {
                return texture;
            }

            // Generated assets may serialize Texture2D objects as sub-assets of a non-texture
            // container. In that case the path belongs to the container and has no TextureImporter.
            if (!(AssetImporter.GetAtPath(path) is TextureImporter))
            {
                return texture;
            }

            var tex2 = LoadUncompressedTexture(path, false);
            tex2.wrapMode = texture.wrapMode;
            return tex2;
        }

        /// <summary>
        /// Loads uncompressed image as Texture2D.
        /// </summary>
        /// <see href="https://github.com/lilxyzw/lilToon/issues/17">lilxyzw/lilToon#17.</see>
        /// <param name="path">path to image.</param>
        /// <param name="makeReadable">instanciate a readable one.</param>
        /// <returns>Loaded texture.</returns>
        internal static Texture2D LoadUncompressedTexture(string path, bool makeReadable)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new ArgumentException($"{path} does not have a TextureImporter", nameof(path));
            }

            var extension = Path.GetExtension(path).ToLower();
            if (extension == ".png" || extension == ".jpg" || extension == ".jpeg")
            {
                var isLinear = !importer.sRGBTexture;
                var tex = new Texture2D(MinimumTextureSize, MinimumTextureSize, TextureFormat.RGBA32, Texture.GenerateAllMips, linear: isLinear);
                var bytes = File.ReadAllBytes(Path.GetFullPath(path));
                tex.LoadImage(bytes);
                tex.filterMode = FilterMode.Bilinear;
                return tex;
            }

            if (!makeReadable)
            {
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            const string AndroidPlatform = "Android";
            const string StandalonePlatform = "Standalone";
            var isReadable = importer.isReadable;
            var textureCompression = importer.textureCompression;
            var standaloneTextureSettings = importer.GetPlatformTextureSettings(StandalonePlatform);
            var androidTextureSettings = importer.GetPlatformTextureSettings(AndroidPlatform);

            // Set uncompressed settings.
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (standaloneTextureSettings.overridden)
            {
                var tmp = new TextureImporterPlatformSettings();
                standaloneTextureSettings.CopyTo(tmp);
                tmp.overridden = false;
                importer.SetPlatformTextureSettings(tmp);
            }
            if (androidTextureSettings.overridden)
            {
                var tmp = new TextureImporterPlatformSettings();
                androidTextureSettings.CopyTo(tmp);
                tmp.overridden = false;
                importer.SetPlatformTextureSettings(tmp);
            }
            importer.SaveAndReimport();

            var psd = AssetDatabase.LoadAssetAtPath<Texture>(path);
            var ret = UnityEngine.Object.Instantiate(psd);

            // Restore compression settings.
            importer.isReadable = isReadable;
            importer.textureCompression = textureCompression;
            if (standaloneTextureSettings.overridden)
            {
                importer.SetPlatformTextureSettings(standaloneTextureSettings);
            }
            if (androidTextureSettings.overridden)
            {
                importer.SetPlatformTextureSettings(androidTextureSettings);
            }
            importer.SaveAndReimport();

            if (!(ret is Texture2D))
            {
                throw new ArgumentException($"{path} is {ret.GetType().Name}");
            }

            return (Texture2D)ret;
        }

        /// <summary>
        /// Creates a single color texture.
        /// </summary>
        /// <param name="color">Color to use.</param>
        /// <param name="width">Texture width.</param>
        /// <param name="height">Texture height.</param>
        /// <returns>Created texture.</returns>
        internal static Texture2D CreateColorTexture(Color32 color, int width, int height)
        {
            var tex = new Texture2D(width, height);
            var pixels = tex.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            tex.SetPixels32(pixels);

            // Upload the pixels and mip maps. Otherwise the texture can be drawn in gray until it is saved as an asset.
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Copy a texture as readable.
        /// </summary>
        /// <param name="texture">Texture to copy.</param>
        /// <param name="linear">Texture is linear.</param>
        /// <returns>Readable texture.</returns>
        internal static Texture2D CopyAsReadable(Texture2D texture, bool linear)
        {
            var copy = new Texture2D(texture.width, texture.height, texture.format, texture.mipmapCount > 1, linear);
            var data = texture.GetRawTextureData();
            copy.LoadRawTextureData(data);
            copy.Apply(); // Do not use arguments to keep readable.
            return copy;
        }

        /// <summary>
        /// Bake a texture to a new one.
        /// </summary>
        /// <param name="input">Input texture.</param>
        /// <param name="isDataSRGB">Texture is sRGB.</param>
        /// <param name="width">Desired width.</param>
        /// <param name="height">Desired height.</param>
        /// <param name="useMipmap">Use mip map.</param>
        /// <param name="material">Material to bake with Graphics.Blit.</param>
        /// <param name="completion">Completion action.</param>
        /// <returns>Request to wait.</returns>
        internal static AsyncCallbackRequest BakeTexture(Texture input, bool isDataSRGB, int width, int height, bool useMipmap, Material material, Action<Texture2D> completion)
        {
            return BakeTexture(input, isDataSRGB, width, height, useMipmap, material, false, completion);
        }

        /// <summary>
        /// Bake a texture to a new one.
        /// </summary>
        /// <param name="input">Input texture.</param>
        /// <param name="isDataSRGB">Texture is sRGB.</param>
        /// <param name="width">Desired width.</param>
        /// <param name="height">Desired height.</param>
        /// <param name="useMipmap">Use mip map.</param>
        /// <param name="material">Material to bake with Graphics.Blit.</param>
        /// <param name="clearRenderTarget">Clear the render target to transparent before baking (for blended shaders).</param>
        /// <param name="completion">Completion action.</param>
        /// <returns>Request to wait.</returns>
        internal static AsyncCallbackRequest BakeTexture(Texture input, bool isDataSRGB, int width, int height, bool useMipmap, Material material, bool clearRenderTarget, Action<Texture2D> completion)
        {
            var desc = new RenderTextureDescriptor(input.width, input.height, RenderTextureFormat.ARGB32, 0, useMipmap ? input.mipmapCount : 1);
            desc.sRGB = isDataSRGB;

            var rt = RenderTexture.GetTemporary(desc);

            desc.width = width;
            desc.height = height;
            desc.mipCount = useMipmap ? GetFullMipCount(width, height) : 1;
            var rt2 = RenderTexture.GetTemporary(desc);
            var renderTextures = new List<RenderTexture> { rt, rt2 };

            var activeRT = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                if (clearRenderTarget)
                {
                    GL.Clear(true, true, Color.clear);
                }
                if (material)
                {
                    Graphics.Blit(input, rt, material);
                }
                else
                {
                    Graphics.Blit(input, rt);
                }

                DownscaleBlit(rt, isDataSRGB, rt2);

                return RequestReadbackRenderTexture(rt2, useMipmap, (result) =>
                {
                    foreach (var r in renderTextures)
                    {
                        RenderTexture.ReleaseTemporary(r);
                    }
                    completion?.Invoke(result);
                });
            }
            finally
            {
                RenderTexture.active = activeRT;
            }
        }

        /// <summary>
        /// Downscale a texture to a smaller one.
        /// </summary>
        /// <param name="input">Input texture.</param>
        /// <param name="isDataSRGB">Texture is sRGB.</param>
        /// <param name="output">RenderTexture to write output.</param>
        internal static void DownscaleBlit(Texture input, bool isDataSRGB, RenderTexture output)
        {
            var width = output.width;
            var height = output.height;
            var desc = new RenderTextureDescriptor(input.width, input.height, RenderTextureFormat.ARGB32, 0);
            desc.sRGB = isDataSRGB;

            var rt = RenderTexture.GetTemporary(desc);
            var renderTextures = new List<RenderTexture> { rt };

            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(input, rt);
                while (desc.width > width || desc.height > height)
                {
                    desc.width /= 2;
                    desc.height /= 2;
                    if (desc.width < width || desc.height < height)
                    {
                        desc.width = width;
                        desc.height = height;
                    }
                    var rt2 = RenderTexture.GetTemporary(desc);
                    RenderTexture.active = rt2;
                    Graphics.Blit(renderTextures.Last(), rt2);
                    renderTextures.Add(rt2);
                }
                Graphics.Blit(renderTextures.Last(), output);
            }
            finally
            {
                foreach (var r in renderTextures)
                {
                    RenderTexture.ReleaseTemporary(r);
                }
                RenderTexture.active = prev;
            }
        }

        /// <summary>
        /// Gets the average color of a texture. The texture is downscaled first, so the average is approximate.
        /// </summary>
        /// <param name="texture">Texture. It does not have to be readable.</param>
        /// <param name="selector">Converts the linear color of each pixel before averaging.</param>
        /// <returns>Average of the converted colors.</returns>
        internal static Color GetAverageColor(Texture texture, Func<Color, Color> selector)
        {
            var (pixels, _, _) = GetDownscaledPixels(texture);
            var sum = Color.clear;
            foreach (var pixel in pixels)
            {
                sum += selector(pixel.linear);
            }
            return sum / pixels.Length;
        }

        /// <summary>
        /// Gets the average color of a matcap texture in the circle which is displayed on a sphere. The corners are never displayed.
        /// </summary>
        /// <param name="matcap">Matcap texture. It does not have to be readable. Null is treated as white.</param>
        /// <returns>Average linear color. RGB is multiplied by the alpha of each pixel.</returns>
        internal static Color GetMatcapAverageColor(Texture matcap)
        {
            if (matcap == null)
            {
                return Color.white;
            }

            var (pixels, width, height) = GetDownscaledPixels(matcap);
            var sum = Color.clear;
            var count = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                var x = ((((i % width) + 0.5f) / width) * 2.0f) - 1.0f;
                var y = ((((i / width) + 0.5f) / height) * 2.0f) - 1.0f;
                if ((x * x) + (y * y) <= 1.0f)
                {
                    var pixel = pixels[i].linear;
                    sum += new Color(pixel.r * pixel.a, pixel.g * pixel.a, pixel.b * pixel.a, pixel.a);
                    count++;
                }
            }
            return sum / count;
        }

        /// <summary>
        /// Request readback of a render texture.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Readback request to wait.</returns>
        internal static AsyncCallbackRequest RequestReadbackRenderTexture(RenderTexture renderTexture, bool useMipmap, Action<Texture2D> completion)
        {
            if (ShouldUseAsyncGPUReadback())
            {
                return new TextureGPUReadbackRequest(renderTexture, useMipmap, completion);
            }
            else
            {
                return new TextureCPUReadbackRequest(renderTexture, useMipmap, completion);
            }
        }

        /// <summary>
        /// Request readback of a render texture.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="linear">Whether to use linear color space for the result texture.</param>
        /// <param name="completion">Completion callback.</param>
        /// <returns>Readback request to wait.</returns>
        internal static AsyncCallbackRequest RequestReadbackRenderTexture(RenderTexture renderTexture, bool useMipmap, bool linear, Action<Texture2D> completion)
        {
            if (ShouldUseAsyncGPUReadback())
            {
                return new TextureGPUReadbackRequest(renderTexture, useMipmap, linear, completion);
            }
            else
            {
                return new TextureCPUReadbackRequest(renderTexture, useMipmap, linear, completion);
            }
        }

        /// <summary>
        /// Resizes a texture to desired size.
        /// </summary>
        /// <param name="texture">Texture to resize.</param>
        /// <param name="isDataSRGB">Texture is sRGB.</param>
        /// <param name="width">Width.</param>
        /// <param name="height">Height.</param>
        /// <param name="completion">Completion action.</param>
        /// <returns>Request to wait.</returns>
        internal static AsyncCallbackRequest ResizeTexture(Texture2D texture, bool isDataSRGB, int width, int height, Action<Texture2D> completion)
        {
            return BakeTexture(texture, isDataSRGB, width, height, texture.mipmapCount > 1, null, completion);
        }

        /// <summary>
        /// Resolves the texture format that is actually used to compress a texture for a build target, given the
        /// configured mobile format. Used both by the compression facade methods (<see cref="CompressTextureForBuildTarget"/>,
        /// <see cref="CompressNormalMap"/>) and by cache key computation (<see cref="MaterialGeneratorUtility"/>),
        /// so the two stay in sync instead of independently re-deriving the same "isMobile ? mobileFormat : fallback"
        /// logic.
        /// </summary>
        /// <param name="buildTarget">Build target. Usually it's EditorUserBuildSettings.activeBuildTarget.</param>
        /// <param name="mobileFormat">Format for mobile (Android/iOS) build targets.</param>
        /// <param name="isNormalMap">Whether the texture is a normal map. Non-mobile normal maps are left
        /// uncompressed (null) since <see cref="UnityEditor.TextureGenerator"/> handles them; non-mobile color
        /// textures fall back to <see cref="TextureFormat.DXT5"/>.</param>
        /// <returns>Effective compression format, or null when the texture is left uncompressed.</returns>
        internal static TextureFormat? ResolveEffectiveCompressionFormat(UnityEditor.BuildTarget buildTarget, TextureFormat mobileFormat, bool isNormalMap)
        {
            var isMobile = buildTarget == UnityEditor.BuildTarget.Android || buildTarget == UnityEditor.BuildTarget.iOS;
            if (isMobile)
            {
                return mobileFormat;
            }
            return isNormalMap ? (TextureFormat?)null : TextureFormat.DXT5;
        }

        /// <summary>
        /// Compresses a texture for the build target.
        /// </summary>
        /// <param name="texture">Texture to compress.</param>
        /// <param name="buildTarget">Build target. Usually it's EditorUserBuildSettings.activeBuildTarget.</param>
        /// <param name="mobileFormat">Format for mobile build target.</param>
        /// <param name="maxTextureSize">Optional max texture size. When provided, the texture is resized before compression.</param>
        /// <returns>Compressed texture. May be a new texture if resized. IMPORTANT: the compressor backend may also
        /// replace the texture during compression itself -- e.g. the astcenc path (<see cref="AstcencTextureCompressor"/>)
        /// always destroys <paramref name="texture"/> on success and returns a new instance, unlike
        /// <see cref="UnityTextureCompressor"/> which compresses in place and returns the same reference. Callers must
        /// always use the returned value and must never keep using <paramref name="texture"/> (or any reference derived
        /// from it before this call) afterwards.</returns>
        internal static Texture2D CompressTextureForBuildTarget(Texture2D texture, UnityEditor.BuildTarget buildTarget, TextureFormat mobileFormat, int? maxTextureSize = null)
        {
            if (maxTextureSize.HasValue)
            {
                var (w, h) = AspectFitReduction(texture.width, texture.height, maxTextureSize.Value);
                if (w != texture.width || h != texture.height)
                {
                    var original = texture;
                    texture = ResizeTextureImmediate(texture, w, h);

                    // ResizeTextureImmediate returns a distinct new instance; the pre-resize one is no longer
                    // referenced by this method (texture was just reassigned above) or, per this method's own
                    // contract, by the caller (which must use the returned value and stop using its input), so
                    // it would otherwise leak.
                    DestroyTexture(original);
                }
            }

            // isNormalMap: false, so the result is always non-null (DXT5 fallback on non-mobile).
            var format = ResolveEffectiveCompressionFormat(buildTarget, mobileFormat, false).Value;
            if (format == TextureFormat.DXT5)
            {
                if (texture.width % 4 != 0 || texture.height % 4 != 0)
                {
                    Logger.LogWarning($"Texture {texture.name} is not a multiple of 4. Not compressed to DXT5.", texture);
                    return texture;
                }
            }
            Texture2D result = null;
            TextureCompressorProvider.GetCompressor(format).CompressTexture(texture, format, (t) => result = t).WaitForCompletion();
            return result;
        }

        /// <summary>
        /// Compresses a normal map texture.
        /// </summary>
        /// <param name="texture">Normal map texture (RGB).</param>
        /// <param name="buildTarget">Build target. Usually it's EditorUserBuildSettings.activeBuildTarget.</param>
        /// <param name="mobileFormat">Format for mobile build target.</param>
        /// <param name="readable">Whether to make output texture readable.</param>
        /// <param name="maxTextureSize">Optional max texture size override.</param>
        /// <returns>Compressed normal map.</returns>
        internal static Texture2D CompressNormalMap(Texture2D texture, UnityEditor.BuildTarget buildTarget, TextureFormat mobileFormat, bool readable = false, int? maxTextureSize = null)
        {
            var format = ResolveEffectiveCompressionFormat(buildTarget, mobileFormat, true);
            Texture2D result = null;
            TextureCompressorProvider.GetCompressor(format).CompressNormalMap(texture, format, readable, maxTextureSize, (t) => result = t).WaitForCompletion();
            return result;
        }

        /// <summary>
        /// Re-uploads an in-memory texture into a fresh same-format copy so that it can be displayed in the editor.
        /// Textures produced by <see cref="UnityEditor.TextureGenerator"/> (e.g. <see cref="CompressNormalMap"/>)
        /// are not uploaded to the GPU, so a freshly generated normal map renders incorrectly in the editor
        /// preview until re-uploaded (the editor displays the compressed normal map correctly once uploaded).
        /// </summary>
        /// <param name="texture">Texture to re-upload.</param>
        /// <returns>A newly created copy that the caller is responsible for destroying, or null when input is null.</returns>
        internal static Texture2D ReuploadForEditorDisplay(Texture2D texture)
        {
            if (texture == null)
            {
                return null;
            }

            var copy = new Texture2D(texture.width, texture.height, texture.format, texture.mipmapCount > 1, !texture.isDataSRGB);
            copy.LoadRawTextureData(texture.GetRawTextureData());
            copy.Apply(false, true);
            copy.name = texture.name;
            copy.wrapMode = texture.wrapMode;
            copy.filterMode = texture.filterMode;
            copy.anisoLevel = texture.anisoLevel;
            return copy;
        }

        /// <summary>
        /// Creates a single color 4x4 texture.
        /// </summary>
        /// <param name="color">Color to use.</param>
        /// <returns>Created texture.</returns>
        internal static Texture2D CreateColorTexture(Color32 color)
        {
            return CreateColorTexture(color, 4, 4);
        }

        /// <summary>
        /// Returns whether the texture format is known by the tool.
        /// </summary>
        /// <param name="format">Texture format.</param>
        /// <returns>true when the format is known by the tool.</returns>
        internal static bool IsKnownTextureFormat(TextureFormat format)
        {
            return UncompressedFormats.Contains(format) || WindowsFormats.Contains(format) || AndroidFormats.Contains(format) || IosFormats.Contains(format);
        }

        /// <summary>
        /// Returns whether the texture format is supported by the build target.
        /// </summary>
        /// <param name="format">Texture format.</param>
        /// <param name="buildTarget">Build target.</param>
        /// <returns>true when the format is supported.</returns>
        internal static bool IsSupportedTextureFormat(TextureFormat format, UnityEditor.BuildTarget buildTarget)
        {
            switch (buildTarget)
            {
                case UnityEditor.BuildTarget.StandaloneWindows:
                case UnityEditor.BuildTarget.StandaloneWindows64:
                    return UncompressedFormats.Contains(format) || WindowsFormats.Contains(format);
                case UnityEditor.BuildTarget.Android:
                    return UncompressedFormats.Contains(format) || AndroidFormats.Contains(format);
                case UnityEditor.BuildTarget.iOS:
                    return UncompressedFormats.Contains(format) || IosFormats.Contains(format);
                default:
                    throw new NotSupportedException($"Unsupported build target: {buildTarget}");
            }
        }

        /// <summary>
        /// Returns whether the texture format is uncompressed.
        /// </summary>
        /// <param name="format">Texture format.</param>
        /// <returns>true when the format is for uncompressed.</returns>
        internal static bool IsUncompressedFormat(TextureFormat format)
        {
            return UncompressedFormats.Contains(format);
        }

        /// <summary>
        /// Sets whether the texture uses streaming mipmaps.
        /// </summary>
        /// <param name="texture">Texture.</param>
        /// <param name="useStreamingMipmaps">Streaming Mipmaps.</param>
        internal static void SetStreamingMipMaps(Texture2D texture, bool useStreamingMipmaps)
        {
            var so = new SerializedObject(texture);
            so.Update();
            var streamingMipmaps = so.FindProperty("m_StreamingMipmaps");
            streamingMipmaps.boolValue = useStreamingMipmaps;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Gets whether the texture is a normal map asset.
        /// </summary>
        /// <param name="texture">Texture.</param>
        /// <returns>true when the texture is a normal map. false when it's not an asset.</returns>
        internal static bool IsNormalMapAsset(Texture texture)
        {
            var path = AssetDatabase.GetAssetPath(texture);
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return false;
            }
            return importer.textureType == TextureImporterType.NormalMap;
        }

        /// <summary>
        /// Destroys a texture if it's not an asset.
        /// </summary>
        /// <param name="texture">Texture.</param>
        internal static void DestroyTexture(Texture texture)
        {
            if (texture == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(texture)))
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// Downscale normal map using compute shader.
        /// </summary>
        /// <param name="source">Source texture.</param>
        /// <param name="outputRGB">Output is RGB format.</param>
        /// <param name="targetWidth">Target width.</param>
        /// <param name="targetHeight">Target height.</param>
        /// <returns>Generated normal map.</returns>
        internal static Texture2D DownscaleNormalMap(Texture2D source, bool outputRGB, int targetWidth, int targetHeight)
        {
            // Input and output are RenderTextures
            var d = new RenderTextureDescriptor(source.width, source.height, RenderTextureFormat.ARGB32)
            {
                useMipMap = false,
                sRGB = false,
                depthBufferBits = 0,
                enableRandomWrite = true,
            };
            RenderTexture srcRT = RenderTexture.GetTemporary(d);
            srcRT.Create();

            // Decode in the shader like rendering does. The format doesn't tell in which channels x and y are.
            var unpackMaterial = new Material(Shader.Find("Hidden/VRCQuestTools/UnpackNormal"));
            try
            {
                Graphics.Blit(source, srcRT, unpackMaterial);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(unpackMaterial);
            }

            d.width = targetWidth;
            d.height = targetHeight;
            RenderTexture dstRT = RenderTexture.GetTemporary(d);
            dstRT.Create();

            // ComputeShader
            var shaderGUID = "dfdb9399f59780a47b40e0be254b49af";
            var path = AssetDatabase.GUIDToAssetPath(shaderGUID);
            var computeShader = AssetDatabase.LoadAssetAtPath<ComputeShader>(path);

            int kernel = computeShader.FindKernel("CSMain");
            computeShader.SetTexture(kernel, "_Input", srcRT);
            computeShader.SetTexture(kernel, "_Result", dstRT);
            computeShader.SetInts("_InputSize", source.width, source.height);
            computeShader.SetInts("_OutputSize", targetWidth, targetHeight);

            int threadGroupsX = Mathf.CeilToInt(targetWidth / 8.0f);
            int threadGroupsY = Mathf.CeilToInt(targetHeight / 8.0f);
            computeShader.Dispatch(kernel, threadGroupsX, threadGroupsY, 1);

            // Convert result to Texture2D
            var prevActive = RenderTexture.active;
            RenderTexture.active = dstRT;
            Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false, true);
            result.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
            result.Apply();
            RenderTexture.active = prevActive;

            RenderTexture.ReleaseTemporary(srcRT);
            RenderTexture.ReleaseTemporary(dstRT);

            return result;
        }

        /// <summary>
        /// Reduces the size of a texture while maintaining its aspect ratio.
        /// </summary>
        /// <param name="width">Original width.</param>
        /// <param name="height">Original height.</param>
        /// <param name="maxSize">Maximum allowed size. 0 or less means no limit.</param>
        /// <returns>Reduced size while maintaining aspect ratio. Returned width and height are clamped to at least 1.</returns>
        internal static (int Width, int Height) AspectFitReduction(int width, int height, int maxSize)
        {
            var safeWidth = Math.Max(1, width);
            var safeHeight = Math.Max(1, height);

            if (maxSize <= 0)
            {
                return (safeWidth, safeHeight);
            }

            var scale = (float)maxSize / Math.Max(safeWidth, safeHeight);
            if (scale > 1.0f)
            {
                return (safeWidth, safeHeight);
            }
            var newWidth = Math.Max(1, (int)Math.Round(safeWidth * scale));
            var newHeight = Math.Max(1, (int)Math.Round(safeHeight * scale));
            return (newWidth, newHeight);
        }

        /// <summary>
        /// Converts max texture size value to nullable valid limit.
        /// </summary>
        /// <param name="maxTextureSize">Max texture size value. 0 or less means no limit.</param>
        /// <returns>Valid max texture size or null when no limit.</returns>
        internal static int? NormalizeMaxTextureSize(int? maxTextureSize)
        {
            if (!maxTextureSize.HasValue || maxTextureSize.Value <= 0)
            {
                return null;
            }

            return maxTextureSize.Value;
        }

        /// <summary>
        /// Gets the minimum value from valid max texture sizes.
        /// </summary>
        /// <param name="first">First max texture size.</param>
        /// <param name="second">Second max texture size.</param>
        /// <returns>Minimum of both when both are valid; otherwise the valid one; null when both are no limit.</returns>
        internal static int? MinDefinedMaxTextureSize(int? first, int? second)
        {
            var a = NormalizeMaxTextureSize(first);
            var b = NormalizeMaxTextureSize(second);
            if (a.HasValue && b.HasValue)
            {
                return Math.Min(a.Value, b.Value);
            }

            return a ?? b;
        }

        /// <summary>
        /// Resizes a texture immediately (synchronously) using GPU blit.
        /// </summary>
        /// <remarks>
        /// Internal (not private) so <see cref="Models.MaterialGeneratorUtility"/>'s progressive NDMF preview
        /// path can apply the same maxTextureSize resize step to a placeholder texture before enqueueing it for
        /// background compression, mirroring what <see cref="CompressTextureForBuildTarget"/> does inline for the
        /// synchronous path.
        /// </remarks>
        /// <param name="texture">Texture to resize.</param>
        /// <param name="width">Target width.</param>
        /// <param name="height">Target height.</param>
        /// <returns>Resized texture.</returns>
        internal static Texture2D ResizeTextureImmediate(Texture2D texture, int width, int height)
        {
            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 0);
            desc.sRGB = texture.isDataSRGB;
            var rt = RenderTexture.GetTemporary(desc);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                var result = new Texture2D(width, height, TextureFormat.RGBA32, texture.mipmapCount > 1, !desc.sRGB);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                result.Apply();
                result.name = texture.name;
                return result;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>
        /// Requests the image content hash of a texture.
        /// </summary>
        /// <param name="texture">The texture to compute the content hash for.</param>
        /// <returns>Contents Hash.</returns>
        internal static Hash128 GetImageContentsHash(Texture texture)
        {
            switch (texture)
            {
                case null:
                    return default;
                case RenderTexture:
                    // RenderTexture's imageContentsHash is 0, so we generate a random hash.
                    return Hash128.Compute(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
                default:
                    return texture.imageContentsHash;
            }
        }

        /// <summary>
        /// Gets the best platform-specific texture override settings from multiple textures and returns the optimal resolution and compression format.
        /// Analyzes Android and iOS platform overrides from texture importers and selects the maximum resolution and highest quality ASTC format.
        /// Only ASTC compression formats are considered, as per VRCQuestTools mobile texture format requirements.
        /// Non-ASTC override formats will be ignored.
        /// HDR ASTC formats are mapped to their non-HDR equivalents.
        /// </summary>
        /// <param name="textures">Source textures to analyze.</param>
        /// <returns>A tuple containing the maximum resolution and the best mobile texture format from the overrides, or null if no overrides exist or if no ASTC formats are found.</returns>
        internal static (int MaxTextureSize, TextureFormat Format)? GetBestPlatformOverrideSettings(params Texture[] textures)
        {
            if (textures == null || textures.Length == 0)
            {
                return null;
            }

            int? maxResolution = null;
            TextureFormat? bestFormat = null;

            foreach (var texture in textures)
            {
                if (texture == null)
                {
                    continue;
                }

                var path = AssetDatabase.GetAssetPath(texture);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                // Check Android and iOS overrides
                var androidSettings = importer.GetPlatformTextureSettings("Android");
                var iosSettings = importer.GetPlatformTextureSettings("iPhone");

                // Process Android override if it exists
                if (androidSettings.overridden)
                {
                    var resolution = androidSettings.maxTextureSize;
                    var format = GetMobileTextureFormatFromImporterFormat(androidSettings.format);

                    if (format.HasValue)
                    {
                        maxResolution = maxResolution.HasValue ? Math.Max(maxResolution.Value, resolution) : resolution;
                        bestFormat = GetBetterASTCFormat(bestFormat, format.Value);
                    }
                }

                // Process iOS override if it exists
                if (iosSettings.overridden)
                {
                    var resolution = iosSettings.maxTextureSize;
                    var format = GetMobileTextureFormatFromImporterFormat(iosSettings.format);

                    if (format.HasValue)
                    {
                        maxResolution = maxResolution.HasValue ? Math.Max(maxResolution.Value, resolution) : resolution;
                        bestFormat = GetBetterASTCFormat(bestFormat, format.Value);
                    }
                }
            }

            if (maxResolution.HasValue && bestFormat.HasValue)
            {
                return (maxResolution.Value, bestFormat.Value);
            }

            return null;
        }

        /// <summary>
        /// Gets the sRGB pixels of a texture downscaled to the max size or less.
        /// </summary>
        /// <param name="texture">Texture. It does not have to be readable.</param>
        /// <param name="maxSize">Max width and height.</param>
        /// <returns>Pixels and their size.</returns>
        internal static (Color[] Pixels, int Width, int Height) GetDownscaledPixels(Texture texture, int maxSize = 64)
        {
            var (width, height) = AspectFitReduction(texture.width, texture.height, maxSize);
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            try
            {
                DownscaleBlit(texture, true, rt);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);

                return (readable.GetPixels(), width, height);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readable);
            }
        }

        /// <summary>
        /// Converts TextureImporterFormat to TextureFormat.
        /// HDR ASTC formats are mapped to their non-HDR equivalents.
        /// </summary>
        /// <param name="importerFormat">The TextureImporterFormat to convert.</param>
        /// <returns>The corresponding TextureFormat, or null if the format is not a supported ASTC format.</returns>
        private static TextureFormat? GetMobileTextureFormatFromImporterFormat(TextureImporterFormat importerFormat)
        {
            // Only handle ASTC formats as per requirements
            // HDR ASTC formats are mapped to their non-HDR equivalents
            switch (importerFormat)
            {
                case TextureImporterFormat.ASTC_4x4:
                case TextureImporterFormat.ASTC_HDR_4x4:
                    return TextureFormat.ASTC_4x4;
                case TextureImporterFormat.ASTC_5x5:
                case TextureImporterFormat.ASTC_HDR_5x5:
                    return TextureFormat.ASTC_5x5;
                case TextureImporterFormat.ASTC_6x6:
                case TextureImporterFormat.ASTC_HDR_6x6:
                    return TextureFormat.ASTC_6x6;
                case TextureImporterFormat.ASTC_8x8:
                case TextureImporterFormat.ASTC_HDR_8x8:
                    return TextureFormat.ASTC_8x8;
                case TextureImporterFormat.ASTC_10x10:
                case TextureImporterFormat.ASTC_HDR_10x10:
                    return TextureFormat.ASTC_10x10;
                case TextureImporterFormat.ASTC_12x12:
                case TextureImporterFormat.ASTC_HDR_12x12:
                    return TextureFormat.ASTC_12x12;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Compares two ASTC formats and returns the higher quality one (smaller block size = higher quality).
        /// </summary>
        /// <param name="current">The current best format, or null.</param>
        /// <param name="candidate">The candidate format to compare.</param>
        /// <returns>The higher quality ASTC format.</returns>
        private static TextureFormat GetBetterASTCFormat(TextureFormat? current, TextureFormat candidate)
        {
            if (!current.HasValue)
            {
                return candidate;
            }

            // Get quality scores (lower block size = higher quality)
            var currentQuality = GetASTCQualityScore(current.Value);
            var candidateQuality = GetASTCQualityScore(candidate);

            // Return the format with lower block size (higher quality)
            return candidateQuality < currentQuality ? candidate : current.Value;
        }

        /// <summary>
        /// Gets a quality score for an ASTC format (lower is better quality).
        /// The score is based on the block size: 4x4 = 16, 5x5 = 25, etc.
        /// </summary>
        /// <param name="format">The ASTC format.</param>
        /// <returns>Quality score (lower is better).</returns>
        private static int GetASTCQualityScore(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.ASTC_4x4:
                    return 16;
                case TextureFormat.ASTC_5x5:
                    return 25;
                case TextureFormat.ASTC_6x6:
                    return 36;
                case TextureFormat.ASTC_8x8:
                    return 64;
                case TextureFormat.ASTC_10x10:
                    return 100;
                case TextureFormat.ASTC_12x12:
                    return 144;
                default:
                    return int.MaxValue;
            }
        }

        private static bool ShouldUseAsyncGPUReadback()
        {
            return SystemInfo.supportsAsyncGPUReadback;
        }

        /// <summary>
        /// Gets the mip count of a full mip chain for the given size.
        /// Unity 6 fails to create a RenderTexture whose mip count exceeds this value.
        /// </summary>
        /// <param name="width">Texture width.</param>
        /// <param name="height">Texture height.</param>
        /// <returns>Mip count.</returns>
        private static int GetFullMipCount(int width, int height)
        {
            var size = Math.Max(width, height);
            var count = 1;
            while (size > 1)
            {
                size >>= 1;
                count++;
            }
            return count;
        }
    }
}
