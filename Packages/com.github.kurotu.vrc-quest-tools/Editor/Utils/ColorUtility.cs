using UnityEngine;
using UnityEngine.Rendering;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Utility class for color operations.
    /// </summary>
    internal static class ColorUtility
    {
        /// <summary>
        /// Calculates Rec.709 grayscale value from a color.
        /// </summary>
        /// <param name="color">Input color.</param>
        /// <returns>Grayscale value.</returns>
        internal static float GetRec709Grayscale(Color color)
        {
            return color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
        }

        /// <summary>
        /// Converts HDR color to LDR color.
        /// </summary>
        /// <param name="color">HDR color.</param>
        /// <returns>Converted LDR color if the color is HDR.</returns>
        internal static Color HdrToLdr(Color color)
        {
            var maxColorComponent = color.maxColorComponent;
            if (maxColorComponent > 1.0f)
            {
                var ldr = color / maxColorComponent;
                ldr.a = color.a; // Preserve alpha
                ldr.r = Mathf.Pow(ldr.r, 1.0f / 2.2f);
                ldr.g = Mathf.Pow(ldr.g, 1.0f / 2.2f);
                ldr.b = Mathf.Pow(ldr.b, 1.0f / 2.2f);
                return ldr;
            }
            return color;
        }

        /// <summary>
        /// Gets a color property as the linear value which Unity passes to the shader.
        /// The value can exceed 1. The alpha is not converted.
        /// </summary>
        /// <param name="material">Material.</param>
        /// <param name="propertyName">Color property name.</param>
        /// <returns>Linear color.</returns>
        internal static Color GetLinearColor(Material material, string propertyName)
        {
            var color = material.GetColor(propertyName);
            return IsLinearizedByUnity(material.shader, propertyName) ? color.linear : color;
        }

        /// <summary>
        /// Sets a color property so that Unity passes the linear value to the shader as it is.
        /// </summary>
        /// <param name="material">Material.</param>
        /// <param name="propertyName">Color property name.</param>
        /// <param name="linearColor">Linear color. The value can exceed 1. The alpha is not converted.</param>
        internal static void SetLinearColor(Material material, string propertyName, Color linearColor)
        {
            material.SetColor(propertyName, IsLinearizedByUnity(material.shader, propertyName) ? linearColor.gamma : linearColor);
        }

        /// <summary>
        /// Gets whether Unity converts the color property from sRGB to linear when it passes the value to the shader.
        /// Unity passes [HDR] colors as they are, but still converts the ones which also have [Gamma].
        /// </summary>
        /// <param name="shader">Shader which has the property.</param>
        /// <param name="propertyName">Color property name.</param>
        /// <returns>True when Unity converts the color.</returns>
        private static bool IsLinearizedByUnity(Shader shader, string propertyName)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear)
            {
                return false;
            }

            var index = shader.FindPropertyIndex(propertyName);
            if (index < 0)
            {
                return true;
            }

            var flags = shader.GetPropertyFlags(index);
            return (flags & ShaderPropertyFlags.HDR) == 0 || (flags & ShaderPropertyFlags.Gamma) != 0;
        }
    }
}
