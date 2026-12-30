using System.Runtime.ExceptionServices;
using KRT.VRCQuestTools.Models;
using KRT.VRCQuestTools.Models.Unity;
using KRT.VRCQuestTools.Utils;
using nadena.dev.ndmf;
using UnityEngine;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Utility for NDMF plugin.
    /// </summary>
    internal static class NdmfPluginUtility
    {
        /// <summary>
        /// Manual bake with Mobile build target settings.
        /// </summary>
        /// <param name="avatar">Target avatar.</param>
        /// <returns>Baked avatar.</returns>
        internal static GameObject ManualBakeWithMobileSettings(GameObject avatar)
        {
            SetBuildTarget(Models.BuildTarget.Android);
            try
            {
                return AvatarProcessor.ProcessAvatarUI(avatar);
            }
            finally
            {
                SetBuildTarget(Models.BuildTarget.Auto);
            }
        }

        /// <summary>
        /// Handle conversion exception.
        /// </summary>
        /// <param name="exception">Exception thrown in a pass.</param>
        internal static void HandleConversionException(System.Exception exception)
        {
            SimpleError ndmfError;
            bool shouldRethrow = false;
            if (exception is IVRCQuestToolsException vqte)
            {
                switch (vqte)
                {
                    case PackageCompatibilityException e:
                        ndmfError = new PackageCompatibilityError(e);
                        break;
                    case MaterialConversionException e:
                        {
                            var matRef = NdmfObjectRegistry.GetReference(e.SourceObject);
                            if (e.InnerException is PackageCompatibilityException packageException)
                            {
                                ndmfError = new PackageCompatibilityError(packageException);
                            }
                            else
                            {
                                ndmfError = new MaterialConversionError(matRef, e);
                            }
                        }
                        break;
                    case AnimationClipConversionException e:
                        {
                            var animRef = NdmfObjectRegistry.GetReference(e.SourceObject);
                            ndmfError = new ObjectConversionError(animRef, e);
                        }
                        break;
                    case AnimatorControllerConversionException e:
                        {
                            var animRef = NdmfObjectRegistry.GetReference(e.SourceObject);
                            ndmfError = new ObjectConversionError(animRef, e);
                        }
                        break;
                    case InvalidMaterialSwapNullException e:
                        ndmfError = new MaterialSwapNullError(e.Component, e.MaterialMapping);
                        break;
                    case InvalidReplacementMaterialException e:
                        ndmfError = new ReplacementMaterialError(e.Component, e.ReplacementMaterial);
                        break;
                    case TargetMaterialNullException e:
                        ndmfError = new TargetMaterialNullError(e.Component);
                        break;
                    case ReplacementMaterialNullException e:
                        ndmfError = new ReplacementMaterialNullError(e.Component, e.TargetMaterial);
                        break;
                    default:
                        ndmfError = new SimpleStringError(
                            $"Unhandled {exception.GetType().Name}",
                            exception.Message,
                            "Report to the developer to show detailed error report.",
                            ErrorSeverity.NonFatal);
                        shouldRethrow = true;
                        Logger.LogError($"Unhandled exception type: {exception.GetType()}");
                        break;
                }
            }
            else
            {
                ndmfError = null;
                shouldRethrow = true;
            }
            if (ndmfError != null)
            {
                ErrorReport.ReportError(ndmfError);
            }

            if (exception.InnerException != null)
            {
                Logger.LogException(exception.InnerException);
            }
            if (shouldRethrow)
            {
                ExceptionDispatchInfo.Capture(exception).Throw();
            }
        }

        private static void SetBuildTarget(Models.BuildTarget target)
        {
            NdmfSessionState.BuildTarget = target;
        }
    }
}
