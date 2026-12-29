---
slug: /references/components/platform-component-remover
---

# Platform Component Remover

A component which removes components on the same GameObject at build time depending on the platform.
Attach it to the GameObject with the components you want to remove.
NDMF is required to remove them at build time.
Even without NDMF, the manual conversion of [VQT Avatar Converter Settings](./avatar-converter-settings.md) applies the settings to remove on Mobile to the converted avatar.
However, on avatars which still have the Avatar Dynamics settings of version 2.x, the manual conversion uses those settings instead of the settings of this component.

Use it when there are components you want to use on PC but remove on Mobile (or the other way around).
For example, you can remove specific PhysBones only when uploading for Mobile.

![VQT Platform Component Remover Inspector](/img/platform-component-remover.png)

## Settings

"Components to Keep" lists the components on the same GameObject.

| Setting | Description |
|---|---|
| PC | Keeps the checked components in PC builds. |
| Mobile | Keeps the checked components in Mobile builds. |

Components are removed in builds for the platforms you unchecked.

## Notes

When you select the components to keep in "Avatar Dynamics Settings" of [VQT Avatar Converter Settings](./avatar-converter-settings.md), this component is automatically configured on the target GameObjects.
To configure them without adding this component, change ["Settings Storage"](./avatar-converter-settings.md#avatar-dynamics-storage) to "Avatar Converter Settings".
