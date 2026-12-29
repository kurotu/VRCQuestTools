---
slug: /references/components/avatar-converter-settings
---

# Avatar Converter Settings

A component to configure the conversion which makes the avatar uploadable for Mobile (Android, iOS).
Attach it to the avatar's root object (the object with VRC Avatar Descriptor).

Usually you add it from "Tools" → "VRCQuestTools" → "Setup Avatar for Mobile" in the menu bar.
See [Convert Your Avatar](../getting-started/convert-avatar.md) for the steps.

When the project has NDMF, the avatar is automatically converted in Mobile builds.
Without NDMF, press the "Convert" button in the Inspector to create a converted copy of the avatar.

![VQT Avatar Converter Settings Inspector](/img/avatar-converter-settings.png)

## Material Conversion Settings

### Default Material Conversion Settings

Selects how to convert the materials in the avatar.
The default is "Toon Standard".

| Conversion | Description |
|---|---|
| Toon Lit | Converts to the VRChat/Mobile/Toon Lit shader. The most lightweight, but the expression is simple. |
| MatCap Lit | Converts to the VRChat/Mobile/MatCap Lit shader. Adds MatCap expression on top of Toon Lit. |
| Toon Standard | Converts to the VRChat/Mobile/Toon Standard shader. Supports expressions closer to PC shaders, such as shading and rim lighting. |
| Standard Lite | Converts to the VRChat/Mobile/Standard Lite shader. Shows metallic and glossy surfaces according to the surrounding light and reflections. Toon-style shading is not available. |
| Material Replacement | Replaces the material with a specified one instead of converting. |

The settings of each conversion are as follows.

#### Toon Lit

| Setting | Description |
|---|---|
| Generate Textures for Mobile | Generates textures using the material's parameters to make the avatar closer to the PC appearance. |
| Max Size | The maximum resolution of generated textures (256 / 512 / 1024 / 2048 / No Limit). |
| Compression Format | The texture compression format for Android. Smaller ASTC block sizes give higher quality and larger texture size. |
| Brightness | Adjusts the color of the main texture. Because the Toon Lit shader is brightened by ambient light, the default is 0.83. |
| Generate shadow from normal map | Bakes the unevenness of the normal map into the texture as shading. |

#### MatCap Lit

In addition to the same settings as Toon Lit:

| Setting | Description |
|---|---|
| MatCap Texture | The MatCap texture used for the material's expression. Required. |

#### Toon Standard

| Setting | Description |
|---|---|
| Generate Textures for Mobile | Generates textures using the material's parameters to make the avatar closer to the PC appearance. |
| Main Texture Settings | Max size and compression format of the main texture. |
| Mask Texture Settings | Max size and compression format of the mask textures of each feature. |
| MatCap Settings | Max size and compression format of the MatCap texture. |
| Generate shadow ramp | Generates a shadow ramp from the shading settings of the original material. When disabled, the shadow ramp specified in "Fallback Shading" is used. |
| Feature Settings | Selects whether to include normal map, emission, occlusion, specular, MatCap, and rim lighting in the conversion. |

The option selected in "Feature Settings" decides how new features added in the future are handled.
With "Opt-In", new features stay disabled; with "Opt-Out", they are automatically enabled.
The default is "Opt-Out" with all features enabled.

#### Standard Lite

| Setting | Description |
|---|---|
| Generate Textures for Mobile | Generates textures using the material's parameters to make the avatar closer to the PC appearance. When disabled, emission, occlusion, and specular textures are not converted. |
| Main Texture Settings | Max size and compression format of the main texture. They also apply to the emission and normal map textures. |
| Mask Texture Settings | Max size and compression format of the texture which combines occlusion and specular. |
| Feature Settings | Selects whether to include normal map, emission, occlusion, and specular in the conversion. |

The features are converted from lilToon and Poiyomi materials.
For materials using other shaders, only the main texture is converted.

Conversion to Standard Lite has the following limitations:

- MatCap, rim lighting, double-sided rendering, and Poiyomi's Stylized Reflections are not reproduced.
- There is no minimum brightness, so the avatar may look darker than the PC version in dark worlds.
- All textures are displayed with the same tiling as the main texture. In materials which repeat the main texture, emission and other features may not be displayed in the correct position.

#### Material Replacement

| Setting | Description |
|---|---|
| Replacement Material | The target material is replaced with this material. It must use a shader allowed for Mobile avatars. |

### Additional Material Conversion Settings

Add these when you want specific materials to use a conversion different from the default.
Specify the original material in "Target Material" and select the conversion.
When you select "Material Replacement", you can also target a material which already uses a shader allowed for Mobile avatars.

## Avatar Dynamics Settings

| Setting | Description |
|---|---|
| Settings Storage | Where to store which components to keep. See [Settings Storage](#avatar-dynamics-storage) for details. |
| Remove Avatar Dynamics | Keeps only the selected PhysBones and Contacts, and removes the others during conversion. Shown when "Settings Storage" is "Avatar Converter Settings". |

Press the "Avatar Dynamics Settings" button to open the selection window.
Check the components you want to keep, then press "Apply".
Because Avatar Dynamics must fit within the Poor performance rank on Mobile, reduce the components while checking the estimated performance rank.

### Settings Storage {#avatar-dynamics-storage}

Your selection is stored in one of the following places.
The default is "Platform Component Remover".

| Storage | What is stored | Components you haven't selected |
|---|---|---|
| Platform Component Remover | Adds [VQT Platform Component Remover](./platform-component-remover.md) to each GameObject which has components to remove, and marks what to remove. | PhysBones and other components you add later are kept until you set them to be removed. |
| Avatar Converter Settings | Lists what to keep in this component, such as in "PhysBones to Keep". | Everything not in the lists is removed. PhysBones and other components you add later are also removed until you add them to the lists. |

For avatars with many PhysBones or Contacts, "Avatar Converter Settings" keeps the settings in one place without adding a large number of VQT Platform Component Remover components.
When you change the settings in a Prefab Variant, the Prefab overrides also stay within VQT Avatar Converter Settings.

When you change the storage, a confirmation dialog appears, and the settings are moved while preserving your current selection.
You can revert the change with Undo.
If you change the storage of a Prefab, its Prefab Variants inherit the change.
After the change, make sure that PhysBones of outfits added in the Prefab Variants are not removed unintentionally.

"Avatar Converter Settings" works as follows:

- Contacts which work only for yourself (Local Only) are kept even if they are not in the lists.
- In builds with NDMF, components not in the lists are removed at the beginning of the build. PhysBones and other components which other tools generate during the build are not removed, and they are not included in the estimated performance rank.
- The settings of VQT Platform Component Remover are also applied. Even a listed component is removed if VQT Platform Component Remover is set to remove it on Mobile.

Avatars which still have the settings of version 2.x show "Avatar Converter Settings", but until you press "Apply" in the selection window, components not in the lists are removed at the time of conversion in the same way as version 2.x.

## Advanced Converter Settings

| Setting | Description |
|---|---|
| Remove Vertex Color from Meshes | Removes vertex colors to display texture colors correctly. Usually keep this enabled. |
| Remove Extra Material Slots | Removes material slots which exceed the number of submeshes. |
| Resize Menu Icons | Resizes expressions menu icons in Mobile builds. |
| Compress Uncompressed Textures | Compresses expressions menu icons if they are uncompressed. |
| Assign Network IDs | Assigns network IDs to PhysBones at build time. Used to synchronize PhysBones between PC and Mobile. |
| NDMF Phase to Convert | Specifies in which NDMF phase the avatar is converted. Usually keep it Auto. |
| Enable Material Preview | Previews converted materials in the Scene view. |

## Notes

- Components which can't be used on Mobile (such as Audio Source) are removed during conversion. The components to be removed are shown as warnings in the Inspector.
- Dynamic Bone is not converted to PhysBone. Migrate to PhysBones beforehand.
- Materials and textures generated by manual conversion are saved in the folder shown as "Save Folder".
