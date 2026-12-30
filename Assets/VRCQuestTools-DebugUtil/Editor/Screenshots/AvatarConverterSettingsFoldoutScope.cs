using System;
using KRT.VRCQuestTools.Inspector;

namespace KRT.VRCQuestTools.Debug.Screenshots
{
    /// <summary>
    /// Forces the AvatarConverterSettings Inspector's "Avatar Dynamics Settings" foldout open and
    /// every other foldout closed for the duration of the scope, restoring the developer's original
    /// foldout state on Dispose.
    /// That state lives in a <c>ScriptableSingleton</c> (<see cref="AvatarConverterSettingsEditorState"/>)
    /// persisted across the whole Editor session, so without saving/restoring it, running the
    /// screenshot tool would permanently change the foldout state of every real
    /// AvatarConverterSettings Inspector the developer opens afterward.
    /// </summary>
    /// <remarks>
    /// "Material Conversion Settings" is deliberately closed: the default "Toon Standard"
    /// conversion settings it reveals are themselves several nested foldouts deep (mask/MatCap
    /// texture settings, fallback shading, features, ...), so forcing it open would require an
    /// impractically tall screenshot just to reach the "Additional Material Conversion Settings"
    /// sample entry underneath it. It defaults to open, so it must be closed explicitly.
    /// </remarks>
    internal sealed class AvatarConverterSettingsFoldoutScope : IDisposable
    {
        private readonly bool originalFoldOutMaterialSettings;
        private readonly bool originalFoldOutAvatarDynamics;
        private readonly bool originalFoldOutEstimatedPerf;
        private readonly bool originalFoldOutAdvancedSettings;
        private readonly bool originalFoldOutManualConversion;
        private bool disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="AvatarConverterSettingsFoldoutScope"/> class.
        /// </summary>
        internal AvatarConverterSettingsFoldoutScope()
        {
            var state = AvatarConverterSettingsEditorState.instance;
            originalFoldOutMaterialSettings = state.foldOutMaterialSettings;
            originalFoldOutAvatarDynamics = state.foldOutAvatarDynamics;
            originalFoldOutEstimatedPerf = state.foldOutEstimatedPerf;
            originalFoldOutAdvancedSettings = state.foldOutAdvancedSettings;
            originalFoldOutManualConversion = state.foldOutManualConversion;
            state.foldOutMaterialSettings = false;
            state.foldOutAvatarDynamics = true;
            state.foldOutEstimatedPerf = false;
            state.foldOutAdvancedSettings = false;
            state.foldOutManualConversion = false;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            var state = AvatarConverterSettingsEditorState.instance;
            state.foldOutMaterialSettings = originalFoldOutMaterialSettings;
            state.foldOutAvatarDynamics = originalFoldOutAvatarDynamics;
            state.foldOutEstimatedPerf = originalFoldOutEstimatedPerf;
            state.foldOutAdvancedSettings = originalFoldOutAdvancedSettings;
            state.foldOutManualConversion = originalFoldOutManualConversion;
        }
    }
}
