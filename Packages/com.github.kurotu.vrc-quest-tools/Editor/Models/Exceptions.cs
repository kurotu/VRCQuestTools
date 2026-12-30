using KRT.VRCQuestTools.Components;
using UnityEngine;

#pragma warning disable SA1402 // file may only contain a single type
#pragma warning disable SA1649 // class should match with file name

namespace KRT.VRCQuestTools.Models
{
    /// <summary>
    /// Interface for VRCQuestTools exceptions.
    /// </summary>
    internal interface IVRCQuestToolsException
    {
    }

    /// <summary>
    /// Exception for conversion error.
    /// </summary>
    /// <typeparam name="T">Source object type.</typeparam>
    internal abstract class ConversionException<T> : System.Exception, IVRCQuestToolsException
    {
        /// <summary>
        /// Source object.
        /// </summary>
        public readonly T SourceObject;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConversionException{T}"/> class.
        /// </summary>
        /// <param name="source">Source.</param>
        /// <param name="message">Message.</param>
        /// <param name="innerException">Exception which was originally throwed.</param>
        public ConversionException(string message, T source, System.Exception innerException)
            : base(message, innerException)
        {
            this.SourceObject = source;
        }
    }

    /// <summary>
    /// Exception for material conversion error.
    /// </summary>
    internal class MaterialConversionException : ConversionException<Material>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MaterialConversionException"/> class.
        /// </summary>
        /// <param name="source">Source.</param>
        /// <param name="message">Message.</param>
        /// <param name="innerException">Exception which was originally throwed.</param>
        public MaterialConversionException(string message, Material source, System.Exception innerException)
            : base(message, source, innerException)
        {
        }
    }

    /// <summary>
    /// Exception for animation clip conversion error.
    /// </summary>
    internal class AnimationClipConversionException : ConversionException<AnimationClip>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AnimationClipConversionException"/> class.
        /// </summary>
        /// <param name="source">Source.</param>
        /// <param name="message">Message.</param>
        /// <param name="innerException">Exception which was originally throwed.</param>
        public AnimationClipConversionException(string message, AnimationClip source, System.Exception innerException)
            : base(message, source, innerException)
        {
        }
    }

    /// <summary>
    /// Exception for animator controller conversion error.
    /// </summary>
    internal class AnimatorControllerConversionException : ConversionException<RuntimeAnimatorController>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AnimatorControllerConversionException"/> class.
        /// </summary>
        /// <param name="source">Source.</param>
        /// <param name="message">Message.</param>
        /// <param name="innerException">Exception which was originally throwed.</param>
        public AnimatorControllerConversionException(string message, RuntimeAnimatorController source, System.Exception innerException)
            : base(message, source, innerException)
        {
        }
    }

    /// <summary>
    /// Exception for target material is null in material conversion.
    /// </summary>
    internal class TargetMaterialNullException : System.Exception, IVRCQuestToolsException
    {
        /// <summary>
        /// Component which has the error.
        /// </summary>
        public readonly Component Component;

        /// <summary>
        /// Initializes a new instance of the <see cref="TargetMaterialNullException"/> class.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="component">Component which has the error.</param>
        public TargetMaterialNullException(string message, Component component)
            : base(message)
        {
            this.Component = component;
        }
    }

    /// <summary>
    /// Exception for invalid material swap which contains null references.
    /// </summary>
    internal class InvalidMaterialSwapNullException : System.Exception, IVRCQuestToolsException
    {
        /// <summary>
        /// Component which has the error.
        /// </summary>
        public readonly MaterialSwap Component;

        private readonly int index;

        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidMaterialSwapNullException"/> class.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="materialSwap">Component which has the error.</param>
        /// <param name="index">Index of the material mapping which has the error.</param>
        public InvalidMaterialSwapNullException(string message, MaterialSwap materialSwap, int index)
            : base(message)
        {
            this.Component = materialSwap;
            this.index = index;
        }

        /// <summary>
        /// Gets the material mapping which has the error.
        /// </summary>
        public MaterialSwap.MaterialMapping MaterialMapping => Component.materialMappings[index];
    }

    /// <summary>
    /// Exception for replacement material is null in additional material convert settings.
    /// </summary>
    internal class ReplacementMaterialNullException : System.Exception, IVRCQuestToolsException
    {
        /// <summary>
        /// Component which has the error.
        /// </summary>
        public readonly Component Component;

        /// <summary>
        /// Target material whose replacement is not set.
        /// </summary>
        public readonly Material TargetMaterial;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReplacementMaterialNullException"/> class.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="component">Component which has the error.</param>
        /// <param name="targetMaterial">Target material whose replacement is not set.</param>
        public ReplacementMaterialNullException(string message, Component component, Material targetMaterial)
            : base(message)
        {
            this.Component = component;
            this.TargetMaterial = targetMaterial;
        }
    }

    /// <summary>
    /// Exception for replacement material is not allowed for mobile.
    /// </summary>
    internal class InvalidReplacementMaterialException : System.Exception, IVRCQuestToolsException
    {
        /// <summary>
        /// Component which has the error.
        /// </summary>
        public readonly Component Component;

        /// <summary>
        /// Replacement material which has the error.
        /// </summary>
        public readonly Material ReplacementMaterial;

        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidReplacementMaterialException"/> class.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="component">Component which has the error.</param>
        /// <param name="replacementMaterial">Replacement material which has the error.</param>
        public InvalidReplacementMaterialException(string message, Component component, Material replacementMaterial)
            : base(message)
        {
            this.Component = component;
            this.ReplacementMaterial = replacementMaterial;
        }
    }
}
