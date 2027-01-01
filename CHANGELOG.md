# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Material conversion to Standard Lite. Normal map, emission, occlusion, metallic and smoothness of lilToon and Poiyomi materials are converted. Minimum brightness, matcap, rim light, double-sided rendering and Poiyomi stylized reflections are not supported.
- Added "Settings Storage" to "Avatar Dynamics Settings" of `VQT Avatar Converter Settings`. `Avatar Converter Settings` stores the PhysBones, PhysBone Colliders and Contacts to keep in the lists of `VQT Avatar Converter Settings` in the same way as version 2.x, without adding `VQT Platform Component Remover` to each GameObject. The default is `Platform Component Remover`.

### Changed
- The "Apply" button of `Avatar Dynamics Selector` now saves the settings to the lists of `VQT Avatar Converter Settings` instead of migrating them to `VQT Platform Component Remover` when the avatar still has the Avatar Dynamics settings of version 2.x. To migrate them, change "Settings Storage".
- [NDMF] Components not in the lists are now removed at the beginning of the build when the avatar still has the Avatar Dynamics settings of version 2.x. PhysBones and Contacts which other tools generate during the build are no longer removed.
- Manual conversion now also applies `VQT Platform Component Remover` when the avatar still has the Avatar Dynamics settings of version 2.x.
- `PhysBones Remover` now shows and saves the lists of `VQT Avatar Converter Settings` when the selected avatar stores the components to keep there.
- Toon Standard conversion which bakes emission into the main texture now applies the platform-specific override settings (compression format and max texture size) of lilToon emission textures to the generated main texture, in the same way as Toon Lit conversion.
- Emission of lilToon and Poiyomi materials brighter than intensity 1 now keeps its brightness up to intensity 2 in Toon Standard conversion. When the emission is baked into a texture, two or more emission layers also keep the ratio of their brightness. Materials whose emission is brighter than intensity 1 look brighter after they are converted again.
- `VQT Avatar Converter Settings` and `Setup Avatar for Mobile` no longer suggest adding `MA Sync Parameter Sequence` when VRChat SDK 3.11.0 or later is used. The component is unnecessary because VRChat matches synced parameters by name.

### Fixed
- Fixed metallic, gloss, occlusion and matcap mask values becoming lower than intended in Toon Standard conversion. It happened when the texture cache was reused, and always in manual conversion. Manually converted avatars look different after they are converted again.
- Fixed normal map, occlusion, metallic, gloss and matcap mask textures being tiled differently from lilToon in Toon Standard conversion when the main texture of the lilToon material has tiling or offset.
- Fixed occlusion converted from lilToon materials not matching the darkness of lilToon's shadow colors when the 2nd shadow color or the alpha of the shadow color is used.
- Fixed the shadow baked from the normal map of lilToon materials not matching lilToon's shadow colors in Toon Lit and MatCap Lit conversion. Areas where the 2nd or 3rd shadow overlaps were too dark, a dark band appeared at the border of unused 2nd and 3rd shadows, and the alpha of the 1st shadow color weakened the shadow. Manually converted avatars look different after they are converted again.
- Fixed the shadow of Poiyomi materials whose Lighting Type is `Multilayer Math` not matching Poiyomi. In Toon Lit and MatCap Lit conversion, the shadow generated from the normal map was black when Color Tex of the shadow layers is not set, and Shadow Strength was ignored. In these conversions and in the shadow ramp of Toon Standard conversion, the alpha of the 2nd and 3rd shadow colors and the border color were ignored. Manually converted avatars look different after they are converted again.
- Fixed metallic of lilToon materials and Poiyomi materials with lilToon-style stylized reflections being too strong in Toon Standard conversion.
- Fixed highlights of lilToon materials and Poiyomi materials with lilToon-style stylized reflections disappearing in Toon Standard conversion when Reflectance is low, as it is by default. Toon highlights now keep their sharp edge, but are smaller than the original when Smoothness is low. Realistic highlights now have a soft edge and follow Reflectance. Converted materials also reflect their surroundings more than before.
- Fixed wrong metallic and smoothness in Toon Standard conversion of Poiyomi materials when a Packed Maps channel is White, or Invert Metallic or Invert Smoothness is enabled.
- Fixed the reflection mask of Packed Maps and Reflection Visibility of Poiyomi materials being ignored in Toon Standard conversion, which made the masked metallic areas too dark.
- Fixed matcaps of Poiyomi materials being almost invisible in Toon Standard conversion. The matcap now follows the amounts of Replace, Multiply, Add, Mixed, Screen and Unlit Add, and Intensity, Base Color Mix and the alpha of its color. Replace now hides the main texture. Poiyomi materials with a matcap look different after they are converted again.
- Fixed matcaps of lilToon and Poiyomi materials becoming darker than intended in Toon Standard conversion when the matcap color is not white.
- Fixed matcaps of lilToon materials whose Blending Mode is Normal looking too bright in Toon Standard conversion. The matcap was added to the main texture instead of hiding it. Main Color Power, transparent parts of the matcap texture and the mask are also reflected. The higher Main Color Power is, the fainter the pattern of the matcap becomes, and at 1 only its average color remains. Without texture generation, a masked matcap still does not hide the main texture. lilToon materials with such a matcap look different after they are converted again.
- Fixed transparent parts of the matcap texture of lilToon materials whose Blending Mode is Add, Screen or Multiply being ignored in Toon Standard conversion. Colors hidden in the transparent parts could turn the whole material white or black. Without texture generation, the whole matcap becomes fainter depending on how transparent the texture is, in the Normal mode as well. lilToon materials with such a matcap look different after they are converted again.
- Fixed Invert of the matcap mask of Poiyomi materials being ignored in Toon Standard conversion. Without texture generation, a matcap with an inverted mask is not converted.
- Fixed transparent parts of the matcap texture of Poiyomi materials being ignored in Toon Standard conversion. Colors hidden in the transparent parts could cover the whole material. When the matcap uses Replace and its texture has both opaque and transparent parts, the main texture is darkened evenly, so the result is only close to Poiyomi. Without texture generation, the whole matcap becomes fainter depending on how transparent the texture is. Poiyomi materials with such a matcap look different after they are converted again.
- Fixed Poiyomi materials whose AO map strengths are all 0 being converted with occlusion.
- Fixed the emission color of Poiyomi materials with two or more emission channels being replaced with white in Toon Standard conversion.
- Fixed the emission of Poiyomi materials using Base Color as Map not following the colors and detail of the main texture in Toon Standard conversion.
- Fixed the emission of lilToon materials using Main Color Power not following the colors of the main texture in Toon Standard conversion. A white emission turned the whole material white, and a generated emission texture was blurred.
- Fixed the max size override of lilToon emission textures changing the size of the generated main texture even when emission is not baked into it, such as in Toon Standard conversion.
- Fixed textures of disabled emission layers of lilToon materials and disabled emission channels of Poiyomi materials changing the size or compression of the emission texture generated in Toon Standard conversion.
- Fixed issues in Toon Standard conversion of lilToon materials without texture generation: rim light and matcap strength differing from conversion with texture generation, the normal map being enabled without a texture, and no emission when only the 2nd emission is enabled.
- Fixed emission spreading over the whole material in Toon Standard conversion without texture generation when the emission of a lilToon or Poiyomi material has a mask but no emission texture. The mask is now used as the emission texture.
- Fixed Poiyomi materials using the emission texture of a disabled emission channel in Toon Standard conversion without texture generation.
- Fixed the emission of lilToon materials ignoring the emission blend and the alpha of the emission color in Toon Standard conversion when the emission is not baked into a texture.
- Fixed emission textures of lilToon materials which use UV1 being displayed on UV0 in Toon Standard conversion without texture generation.
- Fixed emission textures generated in Toon Standard conversion not following the tiling and offset of the main texture, for lilToon emission which multiplies the main color or uses a blend mask, and for Poiyomi emission which uses Base Color as Map.
- Fixed the emission of lilToon and Poiyomi materials having different brightness and colors from the original in Toon Standard conversion when the emission color is not white. A gray emission became darker when it was not baked into a texture, and an emission color brighter than intensity 1 lost its saturation when it was baked.
- Fixed the emission of Unity Standard materials and Standard particle materials becoming brighter than the original when it is baked into the main texture, such as in Toon Lit conversion. Avatars using these materials look different after they are converted again.
- Fixed the emission of Standard particle materials disappearing after conversion when it has no emission texture, or when the Rendering Mode of the material is Opaque. An emission which is turned off no longer glows after conversion even if its color and texture remain in the material. The emission of Subtractive and Modulate particles is still not converted. Avatars using such materials look different after they are converted again.
- Fixed the 2nd emission of lilToon materials ignoring the alpha of its color and mask when the emission is baked into a texture. A 2nd emission weakened by the alpha became brighter than the original. Avatars using such materials look different after they are converted again.
- Fixed the 1st emission of lilToon materials using Main Color Power being weakened by the alpha of the main texture when the emission is baked into a texture. The alpha was applied even to opaque materials, where it is not visible in lilToon. Avatars using such materials look brighter after they are converted again.
- Fixed the emission of lilToon materials becoming darker than the original when its blend mode is "Normal" or "Multiply" and its blend is less than 1. An emission with a blend of 0 turned black instead of disappearing. This happened when the emission is baked into the main texture, such as in Toon Lit conversion, and where two emissions overlap. Avatars using such materials look different after they are converted again.
- Fixed the whole surface of lilToon materials glowing in Toon Standard conversion when the blend mode of the emission is "Multiply" and it has no emission texture or mask. Such an emission no longer glows, and its color is multiplied to the main color like in lilToon. Avatars using such materials look different after they are converted again.
- Fixed lilToon materials without a main texture becoming darker than the original in Toon Lit and MatCap Lit conversion. Avatars using such materials look brighter after they are converted again.
- Fixed the max size override of lilToon main textures being ignored when it is larger than the max texture size of the conversion settings.
- Fixed converting lilToon materials destroying their textures that are not saved as assets, such as textures generated by other tools during the build, so that later conversions could not use them.
- Fixed the rim light of Poiyomi 10 materials becoming as soft as possible in Toon Standard conversion. Poiyomi 10 replaced Sharpness of the rim light with Blur.
- Fixed the rim light of lilToon materials, and Poiyomi materials with the lilToon rim style, becoming darker and more blurred than the source in Toon Standard conversion. The rim keeps its brightness up to 1. A low Enable Lighting no longer hides it. Avatars with such a rim light look different after they are converted again.
- Fixed the rim color texture of lilToon materials, and Poiyomi materials with the lilToon rim style, being ignored in Toon Standard conversion. Toon Standard cannot mask the rim light, so the average color of the texture is applied to the whole rim light.
- Fixed the edge of lilToon materials, and Poiyomi materials with the lilToon rim style, being lit up in Toon Standard conversion when the blend mode of the rim light is Multiply. Toon Standard cannot darken the edge, so such a rim light is no longer converted.
- Fixed the estimated Avatar Dynamics performance rank counting PhysBones, PhysBone Colliders and Contacts on GameObjects which `VQT Platform GameObject Remover` removes, and their children.
- [NDMF] Fixed the preview destroying textures which are not saved as assets, such as textures generated by other tools, when it converts materials without texture generation.
- [NDMF] Fixed "Additional Material Conversion Settings" and `VQT Material Swap` sometimes not being applied during the build when VRCFury is installed in the project. (by @UzkiS)
- Fixed an error when the "Avatar Dynamics Settings" button of `VQT Avatar Converter Settings` is pressed on a GameObject which is not an avatar. The button is now disabled.
- [NDMF] Fixed errors in the Inspector of `VQT Avatar Converter Settings` when it is attached to a GameObject which is not an avatar.
- [NDMF] Fixed the material conversion preview not being updated when `VQT Material Conversion Settings` on a child object or `VQT Material Swap` is added or edited, or when "Remove Extra Material Slots" is changed.
- [NDMF] Fixed the material conversion preview ignoring "Additional Material Conversion Settings" and `VQT Material Swap` for materials which other NDMF tools replaced in the preview.
- [NDMF] Fixed the material conversion preview not being displayed when the avatar root has no conversion settings, although the build converts materials specified by `VQT Material Conversion Settings` or `VQT Material Swap` on child objects.
- [NDMF] Fixed the material conversion preview of the whole avatar disappearing when a material slot is empty.
- [NDMF] Fixed the material conversion preview of the whole avatar disappearing when a material is not set in "Additional Material Conversion Settings" or `VQT Material Swap`. The build also skips only the incomplete setting now, and still reports it as an error.
- [NDMF] Fixed an unclear exception during the build when "Replacement Material" is not set in "Additional Material Conversion Settings". It is now reported as an error which shows the component and the target material.
- [NDMF] Fixed Avatar Compressor (by limitex) not reducing the size of textures generated by the conversion. Excluding a texture in Avatar Compressor also excludes the textures generated mainly from it. Shadow ramps and other textures generated without a source texture are still not compressed.
- Fixed a conversion being treated as successful when it failed to generate a texture, which left materials without textures. The failure is now displayed as an error. The NDMF preview does not show the converted materials of the avatar in this case.
- Fixed blend trees, animation clips, materials and other converted assets being lost on rare occasions in manual conversion, which left the converted avatar without them. It happened without any error when Unity did not import a file which was just saved. The file is now imported again, and an error is displayed if it still cannot be loaded.

## [3.0.6] - 2026-12-17

### Fixed
- Fixed meshes sometimes disappearing when they share a material with a particle system, Trail Renderer, or Line Renderer, because the material was converted with a particle shader.
- Fixed `Metallic Smoothness Map` failing to generate a map from a Smoothness texture alone.
- Fixed `Metallic Smoothness Map` losing the detail of the larger texture when the Metallic and Smoothness textures have different sizes.
- [NDMF] Fixed preview errors when material conversion settings are missing.

## [3.0.5] - 2026-12-06

### Changed
- The estimated Avatar Dynamics performance rank no longer counts Contacts on `EditorOnly` objects and their children.

### Fixed
- Fixed material swap animations in some branches of nested Blend Trees keeping the original materials after conversion. (by @UzkiS)
- Fixed nested Blend Trees in Animator Controllers converted with "Manual Conversion" losing their child motions after the project is reopened.
- Fixed Blend Trees stored as sub-assets of an `.asset` file being removed from the converted states, or overwriting each other when they have the same name, with "Manual Conversion".

## [3.0.4] - 2026-11-23

### Fixed
- Fixed texture generation failing when downscaling textures in Unity 6.
- Worked around a VRChat SDK 3.10.6+ bug where some fields of `VRC Avatar Descriptor`, such as the "Use All Tracking Keys" toggle, become unclickable when VRCQuestTools components are on the avatar root.

## [3.0.3] - 2026-11-08

### Fixed
- Fixed an error when saving a mesh with vertex colors removed if the mesh name contains characters that cannot be used in file names. (by @armadavalor)

## [3.0.2] - 2026-10-25

### Fixed
- [NDMF] Fixed preview material errors when reopening an already opened scene file.
- Fixed the "Build Target" option of `VQT Platform Target Settings` showing `Android` instead of `Mobile`.

## [3.0.1] - 2026-10-13

### Fixed
- [NDMF] Fixed material conversion preview throwing an exception when an additional material conversion setting uses material replacement.

## [3.0.0] - 2026-10-10

### Added
- Options for Toon Standard conversion settings.
    - "Generate shadow ramp": generates a ramp texture for shadow settings.
    - "Feature Settings": selects the features to apply to the converted material, as opt-in or opt-out.
    - "Mask Texture Settings": sets the max resolution and compression format of mask textures separately.
    - "MatCap Settings": sets the max resolution and compression format of MatCap textures separately.
- Material conversion dedicated to particle shaders, particle systems, Trail Renderers, and Line Renderers.
- `No Override` option for texture compression format. It sets no platform-specific override and follows Unity's default settings. The default value of material conversion settings is now `No Override`.
- Apply platform-specific override settings (compression format and max texture size) of source textures to generated textures.
- Wireframe preview when selecting Avatar Dynamics components to keep.
- Button in `PhysBones Remover` to apply the current keep/remove selection to `VQT Platform Component Remover` components.
- Warning logs when uploading for Mobile if an Avatar Dynamics category is rated Very Poor.
- Menu icon compression and resize settings in `VQT Avatar Converter Settings`.
- "Assign Network IDs" option in the advanced settings of `VQT Avatar Converter Settings`.
- Warning in `VQT Avatar Converter Settings` when the avatar has no `MA Sync Parameter Sequence` or `AAO Trace and Optimize` component.
- `VQT Fallback Avatar` component. It automatically sets the avatar as a fallback avatar after upload when the performance rank for Mobile is Good or better.
- iOS Build Support check in `Unity Settings for Mobile`.
- `Migrate Legacy Avatar Dynamics Settings` menu under `Tools/VRCQuestTools`.
- `Enable Debug Log` menu under `Tools/VRCQuestTools/Settings`.
- Simplified Chinese (简体中文) translation. (by @Saukiya)
- [NDMF] Preview for material conversion and vertex color removal.
- [NDMF] Preview for `VQT Platform GameObject Remover`.
- [NDMF] "Test avatar on PC" button in `VQT Avatar Converter Settings`.
- [NDMF] `[NDMF] Build and Test for PC with Mobile Settings` context menu.
- (Experimental) Material conversion from Poiyomi to Toon Standard.

### Changed
- Changed the default material conversion settings to Toon Standard.
- Improved the appearance when converting lilToon normal mode MatCap to Toon Standard.
- Improved the error message of material conversion when using an unsupported version of lilToon.
- Unsupported materials that already have a conversion method set are no longer warned in `VQT Avatar Converter Settings` and `VQT Material Conversion Settings`.
- Vertex color removal during avatar conversion now uses `.vqtmesh` assets instead of `VQT Vertex Color Remover` components.
- ASTC texture compression now uses the bundled astcenc (Windows/Linux) or a system-installed astcenc (macOS). When astcenc is not available, Unity's compressor is used as before.
- Moved the texture cache from the user folder to the project's Library folder.
- Changed the default texture cache size limit from 128MB to 1GB.
- Changed the texture cache format from base64 JSON to binary.
- `Avatar Dynamics Selector` now saves keep/remove settings to `VQT Platform Component Remover` components instead of the settings of `VQT Avatar Converter Settings`.
- Grouped the component lists of `Avatar Dynamics Selector` and `PhysBones Remover` by prefab.
- Improved the layout of the `VQT Avatar Converter Settings` inspector.
- Optimized the timing of Avatar Dynamics performance estimation in the `VQT Avatar Converter Settings` inspector.
- Manual conversion with the convert button of `VQT Avatar Converter Settings` no longer deactivates the original avatar, and places the converted avatar offset from the original along world +Z.
- Manual conversion with the convert button of `VQT Avatar Converter Settings` now applies `VQT Platform GameObject Remover` settings and removes GameObjects marked for removal on Mobile.
- Renamed the `Convert Avatar for Mobile` menu to `Setup Avatar for Mobile`. Options for Modular Avatar and Avatar Optimizer components are shown only when each package is installed, and already added ones are shown disabled.
- `Setup Avatar for Mobile` no longer adds `VQT Network ID Assigner` automatically. Use "Assign Network IDs" in the advanced settings of `VQT Avatar Converter Settings` instead.
- Unified the Android/iOS terminology to "Mobile".
- Changed the suffix appended to the converted avatar's object name from ` (Android)` to ` (Mobile)`.
- Adjusted component icons.
- Avatar conversion now fails with an error when using an unsupported version of Modular Avatar.
- Turned off Auto Referenced in asmdef.
- [NDMF] Show an error dialog and abort the build when using an unsupported version of NDMF.
- [NDMF] The `Auto` NDMF phase now converts in the Optimizing phase even when VRCFury is present. VRCQuestTools suppresses VRCFury's removal of materials unsupported on Mobile.
- [NDMF] Enabled the preview of `VQT Mesh Flipper` by default.

### Fixed
- Fixed lilToon to Toon Standard conversion producing dark results because shadow colors were not reflected in Occlusion.
- Fixed lilToon to Toon Standard conversion not converting Reflection Color to linear color space when computing Gloss/Metallic strength.
- Fixed material replacement not being applied when the source material uses a shader allowed for Mobile avatars.
- Fixed texture generation failing for materials that use a never-rendered RenderTexture as a texture.
- Fixed RenderTexture and Material memory leaks in texture generation during avatar conversion.
- Fixed texture generation failing for materials that use textures saved as sub-assets. (by @teflocarbon)
- Fixed texture generation failing for materials that use a depth-only RenderTexture. (by @teflocarbon)
- Fixed transitions from sub-state machines being lost when converting Animator Controllers. (by @CQMHV)
- Fixed the avatar conversion failure dialog becoming inoperable when the stack trace is long. The number of displayed lines is now limited.
- Fixed `Texture Cache Size (MB)` in Project Settings accepting out-of-range values, where a negative value disabled the limit.
- Fixed `InvalidMaterialSwapNullException` not returning the mapping.
- Fixed compile errors in Unity 6.

### Removed
- Removed support for Unity 2019.
- Removed support for VRCSDK earlier than 3.9.0.
- Removed support for lilToon earlier than 1.10.0.
- Removed support for NDMF earlier than 1.5.0.
- Removed the "Animation Override" feature from `VQT Avatar Converter Settings`.
- Removed the `VQT Avatar Builder` window. Use the VRChat SDK control panel to build and upload avatars, and the `[NDMF] Build and Test for PC with Mobile Settings` context menu to test on PC.

## [2.11.7] - 2026-06-27

### Fixed
- Fixed an issue where emission may not be applied when converting Poiyomi materials to Toon Lit in some cases.

## [2.11.6] - 2026-04-29

### Fixed
- Fixed an issue where UV tiling (texture scale and offset) of the main texture was not preserved when converting lilToon or Poiyomi materials to Toon Lit.
- Fixed an issue where UV tiling of the main texture, emission map, and occlusion map was not preserved when converting lilToon materials to Toon Standard.

## [2.11.5] - 2026-01-23

### Fixed
- [NDMF] Fixed missing "Streaming Mip Maps" configuration for VQT_Shared_Black textures.
- [NDMF] Fixed VQT_Shared_Black texture not being shared across multiple materials.

## [2.11.4] - 2025-10-10

### Fixed
- Fixed so that lilToon Main Color 2nd/3rd textures are not baked into the main texture when they use UVs other than UV0.
- Fixed an issue where lilToon Main Color 2nd/3rd, when used as decal and animated, were not correctly baked into the main texture. (Requires lilToon 2.3.0 or later)

## [2.11.3] - 2025-08-17

### Fixed
- Fixed an issue where lilToon emission was not correctly converted to Toon Standard.
    - Emission was not applied when only Emission 2nd was used.
    - Emission became too weak when the main color power was high.

## [2.11.2] - 2025-08-16

### Fixed
- Fixed an issue where materials with emission disabled, when converted to Toon Standard, could unintentionally show emission due to animations.
- Fixed compiler warnings that appeared with NDMF 1.8.0 and later.

## [2.11.1] - 2025-07-26

### Added
- Support for lilToon 2.0.0 and later.

## [2.11.0] - 2025-06-22

### Added
- Settings menus. (by @Tliks)
    - Enable Validation Automator
    - Enable Texture Format Check on Windows Build
- Help menu to open the documentation site.

### Changed
- [NDMF] No longer check texture formats on Windows build target by default. (by @Tliks)

### Fixed
- Incorrect indent of Material Replacement settings inspector.

## [2.10.1] - 2025-06-02

### Fixed
- Fixed an issue where Toon Standard min brightness was not set when lilToon did not use shadow. (by @nekobako)

## [2.10.0] - 2025-05-31

### Added
- Toon Standard conversion settings. (VRCSDK 3.8.1 or later)
    - There are following limitations:
        - Only supports lilToon 1.10.0 and later. For unsupported materials, Toon Lit main texture is only used.
        - [Missing rim lighting mask](https://feedback.vrchat.com/open-beta/p/sdk-381-beta3-add-rim-lighting-mask-for-toon-standard). This might lead overbright rim lighting.
- Texture compression format option for converted textures.
- Improved `MA Convert Constraints` integration.
    - Add the component when using `Begin Converter Settings` button of `Avatar Converter for Android`.
    - Do not remove Unity constraints when `MA Convert Constraints` exists in following situation. (VRCSDK 3.8.1 or later)
        - Manual conversion.
        - `Unsupported Components` window.
    - [NDMF] Add the component when build an avatar for mobile platforms with `VQT Avatar Converter Settings`.
- [NDMF] Add `Auto` option to NDMF Phase in `VQT Avatar Converter Settings` and `VQT Material Conversion Settings` components.
    - This option automatically sets the phase based on the current avatar.
        - Default: Optimizing Phase
        - VRCFury components exist: Transforming Phase
- [NDMF] Added Overall NDMF Mesh Simplifier in the execution order constration.

### Changed
- Changed default compression format of `VQT Menu Icon Resizer` to ASTC 8x8.
- Removed experimental status of `VQT Material Conversion Settings`, `VQT Material Swap`, and `VQT Mesh Flipper` components.
- [NDMF] Default NDMF Phase in `VQT Avatar Converter Settings` and `VQT Material Conversion Settings` components is changed to `Auto`.

### Fixed
- Undo for following operations:
    - `Begin Converter Settings` button of `Convert Avatar for Android` window.
    - Component addition in `VQT Avatar Converter Settings` inspector.
    - `VQT Vertex Color Remover` component addition by `Remove All Vertex Colors` menu.

### Changed from 2.10.0-beta.5
- Require VRCSDK 3.8.1 or later for Toon Standard conversion.
- Fixed an issue where parameters other than main textures were not applied when converting to Toon Lit.
- Fixed an isuee where metallic smoothness maps were not properly generated.
- [NDMF] Added Overall NDMF Mesh Simplifier in the execution order constration.

## [2.10.0-beta.5] - 2025-05-29

### Changed
- Improved Toon Standard conversion.
    - Generate occlusion map when AO map is used in lilToon.
    - Improved normal MatCap conversion.
    - Convert HDR color to LDR in emission map conversion.

### Fixed
- Missing emission map of Toon Standard when lilToon material uses emission mask only.

## [2.10.0-beta.4] - 2025-05-26

### Added
- [NDMF] Add `Auto` option to NDMF Phase in `VQT Avatar Converter Settings` and `VQT Material Conversion Settings` components.
    - This option automatically sets the phase based on the current avatar.
        - Default: Optimizing Phase
        - VRCFury components exist: Transforming Phase

### Changed
- Toon Standard mask textures are packed into a single texture as well as possible.
- Improved metallic map and gloss map conversion for Toon Standard materials.
- Removed experimental status of `VQT Material Conversion Settings`, `VQT Material Swap`, and `VQT Mesh Flipper` components.
- [NDMF] Default NDMF Phase in `VQT Avatar Converter Settings` and `VQT Material Conversion Settings` components is changed to `Auto`.

### Fixed
- Tiling and offset of converted Toon Standard textures not applied.
    - Normal map
    - Mask textures

## [2.10.0-beta.3] - 2025-05-24

### Added
- Improved `MA Convert Constraints` integration.
    - Add the component when using `Begin Converter Settings` button of `Avatar Converter for Android`.
    - Do not remove Unity constraints when `MA Convert Constraints` exists in following situation. (VRCSDK 3.8.1-beta.1 or later)
        - Manual conversion.
        - `Unsupported Components` window.
    - [NDMF] Add the component when build an avatar for mobile platforms with `VQT Avatar Converter Settings`.

### Changed
- Apply following parameters to converted Toon Standard materials.
    - MatCap color alpha.
    - MatCap main color power.
    - Rim lighting color alpha.

### Fixed
- Aspect ratio not kept when converting textures for Toon Standard.
- Unexpected shadow ramp when converting materials which don't use shadow to Toon Standard.
- Undo for following operations:
    - `Begin Converter Settings` button of `Convert Avatar for Android` window.
    - Component addition in `VQT Avatar Converter Settings` inspector.
    - `VQT Vertex Color Remover` component addition by `Remove All Vertex Colors` menu.

## [2.10.0-beta.2] - 2025-05-20

### Fixed
- Fixed an issue where an error would occur in the **Update Converted Android Textures** button of `VQT Avatar Converter Settings` when using materials other than lilToon.

## [2.10.0-beta.1] - 2025-05-19

### Added
- Toon Standard conversion settings. (VRCSDK 3.8.1-beta.4 or later)
    - Currenly there are following limitations:
        - Only supports lilToon 1.10.0 and later. For unsupported materials, Toon Lit main texture is only used.
        - [Missing rim lighting mask](https://feedback.vrchat.com/open-beta/p/sdk-381-beta3-add-rim-lighting-mask-for-toon-standard). This might lead overbright rim lighting.
        - Unoptimized mask textures. This may lead increased build size.
- Texture compression format option for converted textures.

### Changed
- Changed default compression format of `VQT Menu Icon Resizer` to ASTC 8x8.

## [2.9.2] - 2025-05-17

### Added
- [NDMF] Message to tell the user can use VRCSDK Control Panel to directly upload the avatar at VRCSDK 3.8.1-beta.1 or later.

### Changed
- Use the Android shader whitelist of VRCSDK. (by @KaoruBoy)
    - Toon Standard shader becomes an allowed shader for Android.
- [NDMF] Timing for the message to confirm "Copyright ownership agreement" when uploading with `VQT Avatar Builder` at VRCSDK 3.8.1-beta.2 or later.

## [2.9.1] - 2025-05-06

### Fixed
- Material Replacement accidentally shown in the default material conversion settings.
- [NDMF] Upload progress not properly reset when starting a new upload in `VQT Avatar Builder`.

## [2.9.0] - 2025-04-28

### Added
- Feature to check the installation of Android Build Support.
- `Remove Avatar Dynamics` option to `VQT Avatar Converter Settings` component.
- [NDMF] `VQT Material Conversion Settings` component to set material conversion settings.
- [NDMF] Add `NDMF Phase` option to `VQT Mesh Flipper` component.
    - Before Polygon Reduction
    - After Polygon Reduction
- [NDMF] NDMF Preview for `VQT Mesh Flipper` (disabled by default).

### Changed
- [NDMF] `VQT Material Swap` works without `VQT Avatar Converter Settings`.
- [NDMF] `VQT Mesh Flipper` works in the optimizing phase by default.

### Fixed
- Inactive animator's animator controllers not converted.
- Unexpected error logs in `VQT Avatar Converter Settings` inspector.
- Avatar conversion error when a Mesh Filter is not attached to a Mesh Renderer game object.

## [2.8.3] - 2025-04-08

### Added
- Error case for missing materials in `VQT Material Swap` component.
- [NDMF] Message to confirm "Copyright ownership agreement" when uploading with `VQT Avatar Builder`.

### Fixed
- Unhandled exception when replaced material is not set in `VQT Avatar Converter Settings`.
- [NDMF] Animation conversion error not reported to the NDMF Console.
- [NDMF] Material conversion error detail was wrongly reported in the NDMF Console.

## [2.8.2] - 2025-04-01

### Fixed
- MatCap Lit conversion not working.

## [2.8.1] - 2025-03-31

### Changed
- Allow to directly set target materials in the additional material conversion settings of `VQT Avatar Converter Settings`.
- Stopped multiplexed texture generation process and changed it to be processed sequentially as in version 2.7.2.

### Fixed
- `VQT Menu Icon Resizer` was added in manual conversion when NDMF was not installed.
- Error when converting VirtualLens2 materials.
- [NDMF] Error when there was no mesh for `VQT Mesh Flipper` to target.
- [NDMF] Error when the same replacement material was set multiple times in `VQT Material Swap`.

## [2.8.0] - 2025-03-16

### Added
- Feature to configure `VQT Menu Icon Resizer` during manual conversion when `VQT Avatar Converter Settings` is set to compress menu icons.
- Cache to accelerate the texture generation process.
- VRCQuestTools Settings screen to Unity preferences.
- [NDMF] Support offline testing on Android in VQT Avatar Builder.

### Changed
- Accelerated the texture generation process.
- Accelerated the texture generation process for lilToon materials.
- Accelerated the type resolution for optional dependencies.
- [NDMF] Disabled "Read/Write Enabled" for generated textures.

### Fixed
- [NDMF] Fixed an issue where an exception would occur when building an avatar for a build target not supported by VRCSDK.

## [2.7.2] - 2025-03-02

### Added
- Support to convert Animator Override Controllers.

### Fixed
- Fixed an issue where the original Blend Tree was deleted when converting a Blend Tree embedded in an Animator Controller.
- Fixed an issue where a converted Blend Tree embedded in an Animator Controller was not saved properly afterward.

## [2.7.1] - 2025-02-26

### Changed
- Reverted the texture generation process in Unity 2019 to be the same as in versions prior to 2.6.2.

## [2.7.0] - 2025-02-25

### Added
- [NDMF] Feature to control operational area of `VQT Mesh Flipper` by mask textures.
- [NDMF] (Experimental) `VQT Material Swap` component to swap materials on Android build. (by @Amoenus)
- [NDMF] `VQT Menu Icon Resizer` component to resize menu icons for Android build.
- [NDMF] Ability to track when materials subject to Additional Material Conversion Settings have been modified by other plugins.
- Error for unsupported materials in Material Replacement settings.
- Feature to remove extra material slots in the `VQT Avatar Converter Settings` component.
- Feature to compress menu icons in the `VQT Avatar Converter Settings` component.
- Feature to convert materials which use lilToon custom shaders. (as well as regular lilToon materials)
- Support for local-only contact senders.

### Changed
- Accelerated the texture generation process.
- [NDMF] `VQT Mesh Flipper` works before `NDMF Mantis LOD Editor` in the transforming phase.

## [2.6.2] - 2025-01-21

### Fixed
- Failed to convert lilToon FakeShadow materials.

## [2.6.1] - 2025-01-19

### Added
- Additional information to logs when incorrect material property type is detected in lilToon baking.

### Fixed
- Fixed an issue where an error would occur when right-clicking on the hierarchy without selecting a GameObject.
- Fixed an issue where nested Blend Trees were not converted properly.
- Invalid localization files. (by @Amoenus)

## [2.6.0] - 2024-12-14

### Added
- Support for local-only contact receivers.
- Buttons to back to the scene in warning about prefab stage.
- [NDMF] (Experimental) `VQT Mesh Flipper` component to flip the mesh of the avatar.
- [NDMF] `[NDMF] Manual Bake with Android Settings` menu to the right-click menu of the avatar.
- [NDMF] Feature to select an avatar to upload in the `VQT Avatar Builder`.
- [NDMF] Messages and a dialog to suggest to use `MA Convert Constraints` component and non-destructive conversion.

### Changed
- [NDMF] Check texture format after TexTransTool.
- [NDMF] Change the inspector of `VQT Avatar Converter Settings` to prioritize non-destructive conversion.
- [NDMF] Convert avatars after lilycalInventory in the transforming phase.

### Fixed
- Fallback for untranslated phrases not working.
- Fixed an issue where inactive Avatar Dynamics components were not selected by default in `VQT Avatar Converter Settings`.
- [NDMF] Fixed an issue where unsupported components were removed when using Android build target even if the avatar was not converted.

## [2.5.5] - 2024-11-16

### Fixed
- [NDMF] ArgumentNullException on play mode when the avatar has a newly created Pipeline Manager.
- [NDMF] Fixed an issue where the plugin might fail to load textures which were generated by other plugins.

## [2.5.4] - 2024-10-09

### Changed
- Use same UI layout for Avatar Dynamics Selector and PhysBones Remover.

### Fixed
- Missing column for root transform in the Avatar Dynamics Selector.
- [NDMF] Error in the texture format check when the avatar has no expression menu.

## [2.5.3] - 2024-10-06

### Changed
- Rewrite the duplication process of animator controllers.
  - This makes better duplication for complicated animator controllers.

### Fixed
- Conversion error of FX layers which use GoGo Loco.

## [2.5.2] - 2024-09-25

### Fixed
- [NDMF] Stack overflow error when using recursive expressions menu.

## [2.5.1] - 2024-09-23

### Changed
- [NDMF] Speed up texture format checking.

### Fixed
- Accidentally modified original animator controllers when they have wrong object references.
- [NDMF] Failed to convert animator controllers which have sub state machines in some cases.

## [2.5.0] - 2024-09-07

### Added
- `VQT Network ID Assigner` works without NDMF.
- Add `NDMF Phase to Convert` option to `VQT Avatar Converter Settings` component.
    - Transforming
    - Optimizing
- New localization mechanism based on .po files.
- Russian (Русский) translation. (by @CoderCoV)
- [NDMF] Warning when an avatar which has `VQT Avatar Converter Settings` doesn't have `VQT Network ID Assigner`.

### Changed
- `Convert Avatar for Android` window attaches `VQT Network ID Assigner` to the avatar.
- [NDMF] Changed the default execution order of the avatar conversion process to match the behavior prior to 2.4.3 (Transforming).

### Removed
- Warning about unassigned Network IDs.

## [2.4.3] - 2024-08-25

### Changed
- Texture generation now uses Unity's imported textures when using other than PNG or JPEG.
- [NDMF] Convert avatars in the optimizing phase for TexTransTool interoperability.

### Fixed
- [NDMF] VQT Avatar Builder might put an error when launching Unity.
- [NDMF] Error when replacing multiple materials with the same one in material conversion settings.
- [NDMF] Texture generation error when a material uses other than PNG or JPEG textures.
- [NDMF] Exception occured in the preview configuration window of NDMF 1.5.0 when reloading scripts. (by @ReinaS-64892)

## [2.4.2] - 2024-08-16

### Removed
- Button to convert Unity constraints to VRChat constraints in `VQT Avatar Converter Settings`.

## [2.4.1] - 2024-08-15

### Added
- Error message that the converter can't perform in the prefab mode.

### Fixed
- [NDMF] Known texture formats were reported as unknown texture formats when using unsupported texture formats for the current platform.

## [2.4.0] - 2024-08-14

### Added
- Support for iOS platform (as well as Android).
- Add warning to suggest converting Unity constraints to VRChat constraints in `VQT Avatar Converter Settings`.
- [NDMF] Feature to set as a fallback avatar in the VQT Avatar Builder.
- [NDMF] Logo to the NDMF Console.

### Changed
- `MA Visible Head Accessory` and `MA World Fixed Object` components are no longer removed when using Modular Avatar 1.9.0 or later.
- [NDMF] Changed to display a warning instead of an error when unknown texture formats are used.
- [NDMF] Changed to not check texture formats on unsupported platforms.

### Fixed
- Compilation error when using VRChat SDK 3.6.2-constraints.3 or later.

## [2.3.5] - 2024-07-27

### Fixed
- Fix `VQT Avatar Converter Settings` not working when Final IK exists.

## [2.3.4] - 2024-07-17

### Fixed
- Fix an issue where `Audio Source` might not be removed when removing unsupported components.

## [2.3.3] - 2024-06-03

### Changed
- Improved error message when failed to convert lilToon material.

### Fixed
- Material animation might not be converted in some cases.

## [2.3.2] - 2024-05-27

### Fixed
- [NDMF] VQT Avatar Builder failed to detect active avatars when multiple scenes are loaded in the hierarchy.
- Automated avatar validation was not working for all avatars when multiple scenes are loaded in the hierarchy.

## [2.3.1] - 2024-05-09

### Fixed
- [NDMF] Fixed an issue where entry transitions for sub state machines were not duplicated correctly when duplicating animator controllers.
- Fix an issue where material animations of sub state machines were not converted.

## [2.3.0] - 2024-05-05

### Added
- [NDMF] `Show Avatar Builder for Android` menu to upload an avatar for Android build target with NDMF.
- [NDMF] Non-destructive avatar conversion with `VQT Avatar Converter Settings` component.
- [NDMF] `VQT Platform Target Settings` component to specify the target platform for `VQT Platform Component Remover` and `VQT Platform GameObject Remover` components.
- [NDMF] Warning message for using unsupported texture formats.
- [NDMF] `VQT Network ID Assigner` component to assign Network IDs to the avatar.

### Changed
- [NDMF] Duplicate meshes when removing vertex colors. Original meshes keep vertex colors.
- Invert the meaning of checkboxes for `VQT Platform Component Remover` and `VQT Platform GameObject Remover` components. Select checkboxes to keep components or objects.

### Removed
- [NDMF] `Build Target` parameter from `VQT Platform Component Remover` and `VQT Platform GameObject Remover` components.

### Fixed
- Small textures were generated as 2x2 instead of 4x4 so they were not properly compressed.

## [2.2.2] - 2024-04-15

### Fixed
- Fixed color adjust mask not applied to the converted texture when using lilToon shader.

## [2.2.1] - 2024-03-29

### Added
- Added description for `VQT Platform Component Remover`, `VQT Platform GameObject Remover` and `VQT Vertex Color Remover` components.

### Fixed
- Fixed an issue where the converter fails when the avatar object name ends with dots.

## [2.2.0] - 2024-02-09

### Added
- Add `VQT Platform GameObject Remover` component to remove game objects depending on the build platform (NDMF is required).
- Add warning when using NDMF-required components but NDMF is not installed.
- Add component icon (Unity 2022).

### Fixed
- Fixed an issue where the converter fails when the avatar object name starts or ends with whitespaces.

## [2.1.2] - 2024-01-29

### Fixed
- Fix an issue where NDMF assembly might fail to be built. (by anatawa12)
- Fix compilation error when using NDMF 1.3.0. (by anatawa12)

## [2.1.1] - 2024-01-11

### Fixed
- Fixed compile error when using NDMF below 1.3.0.

## [2.1.0] - 2024-01-11

### Added
- Add `VQT Platform Component Remover` component to remove components depending on the build platform (NDMF is required).
- Add warning when MatCap Lit conversion setting has no MatCap texture assigned.
- Add help url for each component.

## [2.0.1] - 2024-01-05

### Fixed
- Fixed an issue that could be added to projects with VRChat SDK below 3.3.0.

## [2.0.0] - 2024-01-05

### Added
- Add `VQT Avatar Converter Settings` component to save converter settings to the avatar.
- Add `VQT Converted Avatar` component to indicate that the avatar is converted with VRCQuestTools.
- Add feature to remove unsupported components generated by NDMF at build time.
- Add feature to change material conversion settings for each material.
- Add material conversion settings other than Toon Lit shader.
    - MatCap Lit
    - Material Replacement
- Add **Generate shadow from normal map** option to material conversion settings.
- Add material conversion from Poiyomi Toon shader. Supported features are:
    - Main Color
    - Shading by normal map
    - Emission [0-3]
- Add feature to show game objects in the warning panel for missing components.
- Integrate VRCQuestTools Extra features into VRCQuestTools.
    - FinalIK Support
    - VirtualLens2 Support
- Add feature to remove unsupported Modular Avatar components on avatar conversion.

### Changed
- Require VRChat SDK 3.3.0 or later.
- Change unitypackage's import path to `Packages/com.github.kurotu.vrc-quest-tools` instead of `Assets/KRT/VRCQuestTools`.
- Change UPM import URL to `https://github.com/kurotu/VRCQuestTools.git?path=Packages/com.github.kurotu.vrc-quest-tools`.
- Change output folder of converted avatars to `Assets/VRCQuestToolsOutput` instead of `Assets/KRT/QuestAvatars`.
- Change suffix of converted avatar's object name to ` (Android)` instead of ` (Quest)`.
- Change the order of removing custom components in build process to run before Anatawa12's Avatar Optimizer.
- Show update notification in inspector instead of scene view.
- Change update check interval to 1 day.
- Move **VRCQuestTools** menu into **Tools** menu.
- Rearrange menu items.
- Show a detailed list of unsupported components in **Remove Unsupported Components** menu.

### Removed
- Remove **Check for Updates** menu. Use VCC or inspector to check for updates.
- Remove automated detection for vertex colors. Use **Remove All Vertex Colors** menu instead.

### Fixed
- Fix conversion failure when GameObjects which were assigned to Network IDs are actually missing.
- Fix linear textures are loaded as sRGB when generating textures.
- Fix VRC Spatial Audio Source is not detected as an unsupported component.
- Fix an issue that could cause performance rank estimation to fail.

## [1.14.0] - 2023-12-09

### Added
- Support for Unity 2022. (Still supports 2019)
- Support for texture conversion from material variants.

## [1.13.5] - 2023-12-03

### Fixed
- Fixed the texture generation error when the lilToon main texture is not Texture2D.

## [1.13.4] - 2023-10-12

### Fixed
- Fixed the issue where there may be compile errors when switching platform to Android in VRChat SDK's control panel.

## [1.13.3] - 2023-09-17

### Changed
- Do not show warning when an avatar in the scene is not uploadable for Quest on Android build target in VRCSDK 3.3.0.

### Fixed
- Fixed false detection of vertex color.
- Fixed the issue where avatar cannot be uploaded when VertexColorRemover component exists in VRCSDK 3.3.0.
- Fixed the issue where PhysBone's collision check count does not reflect Endpoint Position and Multi Child Type.

## [1.13.2] - 2023-09-15

### Changed
- Change to use underscores when the default destination folder name contains invalid characters.

### Fixed
- Fixed the issue where conversion fails when the destination folder name contains invalid characters.
- Fixed the issue where conversion fails when the destination folder name ends with a space.

## [1.13.1] - 2023-09-12

### Fixed
- Fixed the issue where performance stats is not displayed when PhysBone's Ignore Transforms contains None.

## [1.13.0] - 2023-09-04

### Added
- Added estimated performance stats to PhysBones Remover window.
- Added update notification for pre-release version. (Only when using pre-release version)
- Added documentation site. (https://kurotu.github.io/VRCQuestTools/)

### Fixed
- Fixed invalid cast error when an original texture is an .asset file.
- Fixed issue where "Emission - Main Color Power" of lilToon is not reflected to converted textures.

## [1.12.1] - 2023-07-02

### Fixed
- Fixed import error of NewtonSoft Json.

## [1.12.0] - 2023-06-30

### Added
- Added "Remove All Vertex Colors" menu to main menu.

### Changed
- Use VPM repository to check for updates instead of GitHub API.
- Check for updates only on edit mode.
- Do not remove vertex color on play mode.
- Do not validate avatars on play mode.

### Removed
- Removed "Auto Remove Vertex Colors" menu. Use "Remove All Vertex Colors" menu to avatar instead.
- Removed redundant logs from vertex color remover.

### Fixed
- Fixed invalid cast error when an original texture is not Texture2D.
- Fixed unnecessary error log when failed to convert an avatar.

## [1.11.0] - 2023-05-22

### Added
- Add description and feature to assign Network IDs to PhysBones. (VRCSDK 3.2.0 or later)
- Remove missing components when building avatar.
- Add changelog button to update notification.
- Add stack trace to the error message when failed to convert avatar.

### Changed
- Deprecate support for VRCSDK2, Legacy VRCSDK3 and Unity 2018.
- Avatar's prefabs are no longer unpacked in conversion.
- Missing components are no longer removed in conversion.
- Changed validation message when missing components are detected.
- **Auto Remove Vertex Colors** setting is saved as `ProjectSettings/VRCQuestToolsSettings.json`.

### Fixed
- Fixed the issue where some prameters are not reflected to converted BlendTrees.

## [1.10.1] - 2023-03-28

### Fixed
- Fixed the issue where alpha parameters of lilToon emission are not reflected to converted textures.
- Fixed failed conversion when material and animation name contain "/".

## [1.10.0] - 2023-03-04

### Added
- (VRCSDK3) Add *Remove Vertex Color from Meshes* option to the converter window.
- Add VertexColorRemover component in order to control removing/restoring vertex color.

### Changed
- (VRCSDK3) Vertex colors are no longer removed automatically. Use VertexColorRemover component instead.

## [1.9.1] - 2023-02-13

### Changed
- Change not to create prefab for converted avatar.

### Fixed
- Fixed the following issues caused by unexpectedly referencing prefabs when deleting referenced objects in an avatar.
   - PhysBones Collision Check Count calculated higher than actual.
   - Increased build size when using Modular Avatar.

## [1.9.0] - 2023-01-21

### Added
- Support for VRChat Package Manager.
- [Experimental] VPM repository: https://kurotu.github.io/VRCQuestTools/index.json
- Add Animator Controller conversion for Merge Animator of Modular Avatar.
- Add emission blend mode of lilToon 1.3.7.
- Add detailed reason to the warning panel when an avatar is not uploadable for Quest on Android build target.

### Changed
- Change updater info to prevent opening Booth link when using as a VPM package.
- Improve log messages to tell VRCSDK is not properly detected.

## [1.8.1] - 2022-09-29

- Existing release.
