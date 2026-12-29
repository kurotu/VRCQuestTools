using System.Linq;
using KRT.VRCQuestTools.Models;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace KRT.VRCQuestTools.Components
{
    /// <summary>
    /// Component to configure avatar conversion.
    /// </summary>
    [AddComponentMenu("VRCQuestTools/VQT Avatar Converter Settings")]
    [HelpURL("https://kurotu.github.io/VRCQuestTools/docs/references/components/avatar-converter-settings?lang=auto")]
    public class AvatarConverterSettings : VRCQuestToolsEditorOnly, IMaterialConversionComponent
    {
        /// <summary>
        /// Default material convert setting.
        /// </summary>
        [SerializeReference]
        public IMaterialConvertSettings defaultMaterialConvertSettings =
            ToonStandardConvertSettings.Default;

        /// <summary>
        /// Additional material convert settings.
        /// </summary>
        [SerializeReference]
        public AdditionalMaterialConvertSettings[] additionalMaterialConvertSettings = { };

        /// <summary>
        /// Whether to remove avatar dynamics components.
        /// </summary>
        [SerializeField]
        public bool removeAvatarDynamics = true;

        /// <summary>
        /// Where the Avatar Dynamics settings are stored. Data of version 2.x has entries in the keep lists while
        /// this field has the default value, so use <see cref="UsesAvatarDynamicsKeepList"/> to get the effective one.
        /// </summary>
        [SerializeField]
        public AvatarDynamicsStorage avatarDynamicsStorage = AvatarDynamicsStorage.PlatformComponentRemover;

        /// <summary>
        /// PhysBones to keep while conversion.
        /// </summary>
        [SerializeField]
        public VRCPhysBone[] physBonesToKeep = { };

        /// <summary>
        /// PhysBone colliders to keep while conversion.
        /// </summary>
        [SerializeField]
        public VRCPhysBoneCollider[] physBoneCollidersToKeep = { };

        /// <summary>
        /// Contact senders and receivers to keep while conversion.
        /// </summary>
        [SerializeField]
        public ContactBase[] contactsToKeep = { };

        /// <summary>
        /// Whether to remove vertex color.
        /// </summary>
        [SerializeField]
        public bool removeVertexColor = true;

        /// <summary>
        /// Whether to remove redundant material slots that are greater than the number of submeshes.
        /// </summary>
        [SerializeField]
        public bool removeExtraMaterialSlots = true;

        /// <summary>
        /// Whether to resize expressions menu icons on mobile build target.
        /// </summary>
        [SerializeField]
        public bool resizeExpressionsMenuIcons = true;

        /// <summary>
        /// Resize mode for expressions menu icons on mobile build target.
        /// </summary>
        [SerializeField]
        public MenuIconResizer.TextureResizeMode expressionsMenuIconResizeMode = MenuIconResizer.TextureResizeMode.Max128x128;

        /// <summary>
        /// Whether to compress existing expressions menu icons if they are uncompressed.
        /// </summary>
        [SerializeField]
        public bool compressExpressionsMenuIcons = true;

        /// <summary>
        /// Mobile texture format for expressions menu icon compression.
        /// </summary>
        [SerializeField]
        public MobileTextureFormat expressionsMenuIconMobileTextureFormat = MobileTextureFormat.ASTC_8x8;

        /// <summary>
        /// Whether to assign network IDs to PhysBones during build.
        /// </summary>
        [SerializeField]
        public bool assignNetworkIds = true;

        /// <summary>
        /// NDMF phase to convert the avatar.
        /// </summary>
        [SerializeField]
        public AvatarConverterNdmfPhase ndmfPhase = AvatarConverterNdmfPhase.Auto;

        /// <summary>
        /// Whether to enable material preview in the editor.
        /// </summary>
        [SerializeField]
        public bool enableMaterialPreview = true;

        /// <summary>
        /// Temporarily force enabling material preview for NDMF preview (non-serialized).
        /// </summary>
        [System.NonSerialized]
        public bool forceMaterialPreview = false;

        /// <summary>
        /// Deprecated serialized field retained for backward compatibility.
        /// </summary>
        /// <remarks>
        /// Deprecated: the animation override feature has been removed.
        /// The field remains only to keep existing serialized data.
        /// </remarks>
        [SerializeField]
        private AnimatorOverrideController[] animatorOverrideControllers;

        /// <summary>
        /// Serialized schema version for forward compatibility.
        /// </summary>
        [SerializeField]
#pragma warning disable CS0414
        private int serializedVersion = 1;
#pragma warning restore CS0414

        /// <summary>
        /// Gets avatar descriptor of the avatar root object.
        /// </summary>
        public VRC_AvatarDescriptor AvatarDescriptor => gameObject.GetComponent<VRC_AvatarDescriptor>();

        /// <inheritdoc/>
        public IMaterialConvertSettings DefaultMaterialConvertSettings => defaultMaterialConvertSettings;

        /// <inheritdoc/>
        public AdditionalMaterialConvertSettings[] AdditionalMaterialConvertSettings
        {
            get => additionalMaterialConvertSettings;
            set => additionalMaterialConvertSettings = value;
        }

        /// <inheritdoc/>
        public bool RemoveExtraMaterialSlots => removeExtraMaterialSlots;

        /// <inheritdoc/>
        public AvatarConverterNdmfPhase NdmfPhase => ndmfPhase;

        /// <inheritdoc/>
        public bool IsPrimaryRoot => true;

        /// <inheritdoc/>
        public bool EnableMaterialPreview => enableMaterialPreview;

        /// <summary>
        /// Gets a value indicating whether the temporary force preview is enabled.
        /// </summary>
        public bool ForceMaterialPreview => forceMaterialPreview;

        /// <summary>
        /// Gets a value indicating whether this component has avatar dynamics settings saved by version 2.x: the storage has never been chosen,
        /// but <see cref="physBonesToKeep"/>, <see cref="physBoneCollidersToKeep"/>, or <see cref="contactsToKeep"/> contain non-null entries.
        /// </summary>
        public bool HasLegacyAvatarDynamicsSettings =>
            avatarDynamicsStorage != AvatarDynamicsStorage.AvatarConverterSettings && (
            physBonesToKeep.Any(x => x != null) ||
            physBoneCollidersToKeep.Any(x => x != null) ||
            contactsToKeep.Any(x => x != null));

        /// <summary>
        /// Gets a value indicating whether avatar dynamics components are removed unless they are listed in
        /// <see cref="physBonesToKeep"/>, <see cref="physBoneCollidersToKeep"/>, or <see cref="contactsToKeep"/>.
        /// </summary>
        public bool UsesAvatarDynamicsKeepList =>
            avatarDynamicsStorage == AvatarDynamicsStorage.AvatarConverterSettings || HasLegacyAvatarDynamicsSettings;

        /// <summary>
        /// Gets the material convert settings for the specified material.
        /// </summary>
        /// <param name="material">Material to convert.</param>
        /// <returns>Resolved IMaterialConvertSettings.</returns>
        public IMaterialConvertSettings GetMaterialConvertSettings(Material material)
        {
            foreach (var setting in additionalMaterialConvertSettings)
            {
                if (setting.targetMaterial == material)
                {
                    return setting.materialConvertSettings;
                }
            }
            return defaultMaterialConvertSettings;
        }

        private void Reset()
        {
            defaultMaterialConvertSettings.LoadDefaultAssets();
        }
    }
}
