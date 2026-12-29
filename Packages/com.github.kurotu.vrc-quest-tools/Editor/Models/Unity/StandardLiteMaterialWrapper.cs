// <copyright file="StandardLiteMaterialWrapper.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using UnityEngine;

namespace KRT.VRCQuestTools.Models.Unity
{
    /// <summary>
    /// Wrapper for VRChat/Mobile/Standard Lite material.
    /// </summary>
    /// <remarks>
    /// Standard Lite samples every secondary texture (metallic/smoothness, normal, occlusion, emission) with
    /// <c>_MainTex_ST</c>, so those textures must be authored in the main texture's UV space.
    /// </remarks>
    internal class StandardLiteMaterialWrapper
    {
        /// <summary>
        /// Shader name of Standard Lite.
        /// </summary>
        internal const string ShaderName = "VRChat/Mobile/Standard Lite";

        private readonly Material material;

        /// <summary>
        /// Initializes a new instance of the <see cref="StandardLiteMaterialWrapper"/> class.
        /// </summary>
        /// <param name="material">Material to wrap.</param>
        internal StandardLiteMaterialWrapper(Material material)
        {
            this.material = material;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="StandardLiteMaterialWrapper"/> class with a new Standard Lite material.
        /// </summary>
        internal StandardLiteMaterialWrapper()
        {
            material = new Material(Shader.Find(ShaderName))
            {
                enableInstancing = true,
            };
            Metallic = 0.0f;
            Smoothness = 0.0f;
            SpecularHighlights = false;
            GlossyReflections = false;
            Emission = false;

            // Do not enable DISABLE_VERTEX_COLORING even though Standard Lite multiplies the albedo by vertex colors.
            // It is a fragment-only shader_feature which changes the surface shader's Input usage, so the vertex and
            // fragment programs disagree on interpolators and the material renders with garbled colors.
            // The SDK's ShaderGUI never enables it either.

            // Keep the keyword consistent with the property default (enabled), as the SDK's ShaderGUI does.
            SetKeyword("_ENABLE_GEOMETRIC_SPECULAR_AA", material.GetFloat("_EnableGeometricSpecularAA") > 0.5f);
        }

        /// <summary>
        /// Gets or sets the material name.
        /// </summary>
        internal string Name
        {
            get => material.name;
            set => material.name = value;
        }

        /// <summary>
        /// Gets or sets the albedo texture.
        /// </summary>
        internal Texture Albedo
        {
            get => material.GetTexture("_MainTex");
            set => material.SetTexture("_MainTex", value);
        }

        /// <summary>
        /// Gets or sets the albedo texture scale. It is shared with all other textures.
        /// </summary>
        internal Vector2 AlbedoTextureScale
        {
            get => material.GetTextureScale("_MainTex");
            set => material.SetTextureScale("_MainTex", value);
        }

        /// <summary>
        /// Gets or sets the albedo texture offset. It is shared with all other textures.
        /// </summary>
        internal Vector2 AlbedoTextureOffset
        {
            get => material.GetTextureOffset("_MainTex");
            set => material.SetTextureOffset("_MainTex", value);
        }

        /// <summary>
        /// Gets or sets the albedo color.
        /// </summary>
        internal Color AlbedoColor
        {
            get => material.GetColor("_Color");
            set => material.SetColor("_Color", value);
        }

        /// <summary>
        /// Gets or sets the metallic (R) smoothness (A) map.
        /// </summary>
        internal Texture MetallicSmoothnessMap
        {
            get => material.GetTexture("_MetallicGlossMap");
            set
            {
                material.SetTexture("_MetallicGlossMap", value);
                SetKeyword("_METALLICGLOSSMAP", value != null);
            }
        }

        /// <summary>
        /// Gets or sets the metallic value.
        /// </summary>
        internal float Metallic
        {
            get => material.GetFloat("_Metallic");
            set => material.SetFloat("_Metallic", value);
        }

        /// <summary>
        /// Gets or sets the smoothness value.
        /// </summary>
        internal float Smoothness
        {
            get => material.GetFloat("_Glossiness");
            set => material.SetFloat("_Glossiness", value);
        }

        /// <summary>
        /// Gets or sets the normal map.
        /// </summary>
        internal Texture NormalMap
        {
            get => material.GetTexture("_BumpMap");
            set
            {
                material.SetTexture("_BumpMap", value);
                SetKeyword("_NORMALMAP", value != null);
            }
        }

        /// <summary>
        /// Gets or sets the normal map scale.
        /// </summary>
        internal float NormalMapScale
        {
            get => material.GetFloat("_BumpScale");
            set => material.SetFloat("_BumpScale", value);
        }

        /// <summary>
        /// Gets or sets the occlusion map. Standard Lite reads the G channel.
        /// </summary>
        internal Texture OcclusionMap
        {
            get => material.GetTexture("_OcclusionMap");
            set => material.SetTexture("_OcclusionMap", value);
        }

        /// <summary>
        /// Gets or sets the occlusion strength.
        /// </summary>
        internal float OcclusionStrength
        {
            get => material.GetFloat("_OcclusionStrength");
            set => material.SetFloat("_OcclusionStrength", value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the material has emission enabled.
        /// </summary>
        internal bool Emission
        {
            get => material.IsKeywordEnabled("_EMISSION");
            set
            {
                SetKeyword("_EMISSION", value);

                // Avatars are not static, so the GI mode does not affect rendering. Realtime keeps _EMISSION enabled
                // when the SDK's ShaderGUI runs MaterialEditor.FixupEmissiveFlag on a black emission color (e.g. animated
                // from black), while Baked would turn emission off.
                material.globalIlluminationFlags = value
                    ? MaterialGlobalIlluminationFlags.RealtimeEmissive
                    : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
        }

        /// <summary>
        /// Gets or sets the emission map.
        /// </summary>
        internal Texture EmissionMap
        {
            get => material.GetTexture("_EmissionMap");
            set => material.SetTexture("_EmissionMap", value);
        }

        /// <summary>
        /// Gets or sets the emission color.
        /// </summary>
        internal Color EmissionColor
        {
            get => material.GetColor("_EmissionColor");
            set => material.SetColor("_EmissionColor", value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the material uses specular highlights.
        /// </summary>
        internal bool SpecularHighlights
        {
            get => material.GetFloat("_SpecularHighlights") > 0.5f;
            set
            {
                material.SetFloat("_SpecularHighlights", value ? 1.0f : 0.0f);
                SetKeyword("_SPECULARHIGHLIGHTS_OFF", !value);
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the material uses glossy reflections.
        /// </summary>
        internal bool GlossyReflections
        {
            get => material.GetFloat("_GlossyReflections") > 0.5f;
            set
            {
                material.SetFloat("_GlossyReflections", value ? 1.0f : 0.0f);
                SetKeyword("_GLOSSYREFLECTIONS_OFF", !value);
            }
        }

        /// <summary>
        /// Implicitly converts a StandardLiteMaterialWrapper to a Material.
        /// </summary>
        /// <param name="m">This material wrapper.</param>
        public static implicit operator Material(StandardLiteMaterialWrapper m) => m.material;

        /// <summary>
        /// Converts a color whose components are in linear space to the value to assign to a material color
        /// property, which Unity linearizes before passing to the shader when the project uses linear color space.
        /// </summary>
        /// <param name="linear">Color in linear space.</param>
        /// <returns>Color to assign to a material property.</returns>
        internal static Color ToMaterialColor(Color linear)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                var a = linear.a;
                var c = linear.gamma;
                c.a = a;
                return c;
            }
            return linear;
        }

        private void SetKeyword(string keyword, bool enabled)
        {
            if (enabled)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }
        }
    }
}
