# Modular Avatar as a Dependency

Load this file when a plugin uses Modular Avatar (MA, package
`nadena.dev.modular-avatar`) as a library or as prefab material: the pass
generates MA components on the build copy, the plugin's package includes
prefabs that contain MA components, or the package declares MA as a
dependency at all.
A plugin that only orders itself relative to MA with
`.BeforePlugin`/`.AfterPlugin("nadena.dev.modular-avatar")` doesn't need it.

This file covers MA from the consumer side: which parts of MA you can build
on, and how MA treats components and prefabs that your package creates. It
deliberately says nothing about MA's own passes or their order. MA's
versioning policy calls those unstable, so plugins shouldn't depend on them.

**Last verified Modular Avatar: 1.20.2 (2026-12-29).**

The behaviors marked "checked" below were observed in builds with MA 1.19.3
and hold in 1.20.2.
The version numbers come from MA's changelog
(`Packages/nadena.dev.modular-avatar/CHANGELOG.md`). If the installed MA is
newer than the version above, skim the changelog entries in between before
relying on this file. If the installed source disagrees with this file,
trust the source.

Contents:

- **What you can depend on** -- the stable surface and what to avoid
- **Package setup** -- `vpmDependencies`, asmdef references, optional MA
- **Generating MA components in a pass** -- phase, explicit fields, gotchas
- **Prefabs that are part of the plugin** -- templates and user-facing prefabs
- **Version notes** -- when the APIs this file mentions appeared

## What you can depend on

MA's versioning policy
(`https://modular-avatar.nadena.dev/docs/distributing-prefabs/versioning-policy`)
is the only written contract:

- MA follows semantic versioning. A prefab made with a newer minor version may
  not work on an older one.
- The plugin's qualified name, `nadena.dev.modular-avatar`, is stable. Order
  your passes against it with the string overloads of
  `BeforePlugin`/`AfterPlugin`.
- `internal` types and members, MA's individual pass names, and the order of
  MA's passes are not stable and may change even in a patch release. Don't
  reference them by reflection, and don't build logic that assumes one MA
  step has run while another hasn't. If a plugin really needs that, MA asks
  for a feature request rather than a workaround.

In practice, the usable surface is the public MA component classes in
`nadena.dev.modular_avatar.core` (runtime assembly
`nadena.dev.modular-avatar.core`) and their public fields and properties.
Treat `[PublicAPI]` attributes in MA's source as hints, not as the boundary.
Only a few members carry them, and MA has removed an accidentally public
helper in a minor release (`UnityObjectIDHelper`, 1.19.0).

Don't extend MA's base classes:

- `AvatarTagComponent` (the base of every MA component) is documented in its
  source as internal, not to be inherited, and scheduled for removal in MA 2.0.
- `ReactiveComponent` is marked "not publicly extensible".
- `MenuSourceComponent` (custom menu sources) is public but inherits
  `AvatarTagComponent`, so expect it to break in 2.0. Generating ordinary
  Menu Items is the durable route.

Don't reference MA's editor assembly (`nadena.dev.modular-avatar.core.editor`).
It isn't auto-referenced and almost everything in it is `internal`.

If your work has to happen *after* MA, operate on what MA produced through
NDMF's own APIs (`AnimatorServicesContext`, parameter introspection), not by
reading MA components. MA removes its components from the build copy once it
has processed them.

## Package setup

**Hard dependency.** Declare MA in `package.json`:

```json
"vpmDependencies": {
  "nadena.dev.modular-avatar": ">=1.13.0 <2.0.0-a"
}
```

Set the lower bound to the minor version that introduced the newest API or
field you use (see "Version notes"). Keep the `<2.0.0-a` upper bound: MA 2.0
is where deprecated APIs are scheduled for removal. MA uses the same pattern
for its own NDMF dependency.

Reference `nadena.dev.modular-avatar.core` from the asmdef that touches MA
types: usually your Editor assembly, because that's where the pass creates
the components. Prefabs with MA components need no asmdef reference, but
they still need the `vpmDependencies` entry (see "Prefabs that are part of
the plugin").

**VRChat SDK gating.** Since MA 1.15.0, MA installs without the VRChat SDK.
Several types exist only when `com.vrchat.avatars` is present, including
`ModularAvatarMergeAnimator`, `ModularAvatarMenuInstaller`, the menu-source
API, and `ModularAvatarMenuItem.Control`. MA's `MA_VRCSDK3_AVATARS` define
comes from MA's own asmdef and isn't visible in yours. If your package must
also compile without the VRChat SDK, add your own `versionDefines` entry for
`com.vrchat.avatars` and guard that code with it.

**Optional dependency.** If the plugin should work without MA, put every MA
type behind a separate integration assembly that compiles only when MA is
installed:

```json
{
  "name": "com.example.myplugin.ma-integration",
  "references": ["com.example.myplugin.editor", "nadena.dev.ndmf", "nadena.dev.modular-avatar.core"],
  "includePlatforms": ["Editor"],
  "versionDefines": [
    { "name": "nadena.dev.modular-avatar", "expression": "1.13.0", "define": "MYPLUGIN_MA" }
  ],
  "defineConstraints": ["MYPLUGIN_MA"]
}
```

The main assembly must not mention MA types. Keep a non-MA code path for
users without MA. String-based `.BeforePlugin("nadena.dev.modular-avatar")`
is a soft dependency and is safe in the main assembly.

## Generating MA components in a pass

**Phase.** Generate the components in `BuildPhase.Generating` with
`.BeforePlugin("nadena.dev.modular-avatar")`. This is the pattern in MA's
own documentation (`https://modular-avatar.nadena.dev/docs/extending`). A
component added after MA has processed that kind of component is ignored.

**Not every MA component can be generated in Generating.** MA evaluates some
components before the Generating phase. A generated **MA Platform Filter**
is silently ignored: the component disappears and the object stays in every
platform's build (checked; the same filter placed on the source avatar
works). For per-platform output, check `context.PlatformProvider` in your
own pass and skip the generation instead. A plugin's passes run on platforms
other than VRChat only if the plugin declares them (`[RunsOnAllPlatforms]`;
see `api-reference.md`). For any other MA component, if the
generated component has no effect, test the same component on the source
avatar. If that one works, MA processed it before your pass ran.

**Set every field explicitly.** MA components fill in their usual defaults
only when they're added or reset from the Inspector. Added with
`AddComponent` from code, they keep the plain field initializers. The
differences (checked):

| Component | Field | Added in Inspector | Added by `AddComponent` |
|---|---|---|---|
| Merge Animator | `matchAvatarWriteDefaults` | `true` (since 1.16.1) | `false` |
| Merge Animator | `deleteAttachedAnimator` | `true` | `false` |
| Menu Item | `PortableControl.Type` | `Toggle` | `Button` |
| Menu Item | `automaticValue` | `true` | `false` |
| Menu Item | `MenuSource` | `Children` | `MenuAsset` |
| Bone Proxy | `attachmentMode` | set by the inspector from the object's position | `Unset` (built as `AsChildAtRoot`) |

The most visible symptom: a generated Menu Item that sets only a parameter
name becomes a **Button**, not a toggle (checked). Copying settings from the
Inspector UI into code therefore doesn't reproduce what the user sees there.

**Menu Items: use the portable API (MA 1.13.0+).** Configure the control
through `ModularAvatarMenuItem.PortableControl` (`Type`, `Parameter`, `Value`,
`Icon`, `Labels`, `SubParameters`, `VRChatSubMenu`), not the raw
`Control` (`VRCExpressionsMenu.Control`). MA's 1.13.0 release notes ask
plugins that generate Menu Items to switch, and the old API is scheduled for
removal in 2.0. The visible name is `label`, or the GameObject name when
`label` is empty.

```csharp
var holder = new GameObject("MyPluginMenu");
holder.transform.SetParent(avatarRoot, false);
holder.AddComponent<ModularAvatarMenuInstaller>(); // installs into the root menu
var item = holder.AddComponent<ModularAvatarMenuItem>();
item.PortableControl.Type = PortableControlType.Toggle;
item.PortableControl.Parameter = "MyPlugin/Enabled";
item.PortableControl.Value = 1;
item.label = "My Plugin";
item.isSynced = true;
item.isSaved = true;
item.isDefault = false;
item.automaticValue = false;
```

A Menu Item takes effect only when it's bound: on the same object as an MA
Menu Installer, or a child of a submenu Menu Item or of a Menu Group.
Unbound items do nothing, with no error. If the parameter isn't declared
anywhere, MA creates it from `isSynced`/`isSaved` (checked: the Expression
Parameters asset got a synced, saved Bool). With VRChat SDK 3.11.0-beta.1+,
MA 1.20.0+ gives an Int it creates this way the smallest bit width that holds
the menu values. If something other than the menu also sets that parameter to
a larger value (a parameter driver, OSC), declare it in MA Parameters with the
width you need instead of letting MA create it.

**Set the starting value where the parameter is declared.** `isDefault` picks
the starting value only for a parameter that MA creates from the Menu Item.
When MA Parameters or the user's Expression Parameters asset declares the
parameter, put the value in that declaration (`defaultValue` with
`hasExplicitDefaultValue = true`). From MA 1.19.5, a Menu Item bound to a
declared Bool ignores `isDefault`, and one with `automaticValue = false`
ignores it for a declared Int or Float too (checked). On MA 1.19.3,
`isDefault` could still override a declaration without an explicit default, so
code that relied on that starts in the other state after an update.

**Object references.** Fill `AvatarObjectReference` fields with
`new AvatarObjectReference(obj)` or `.Set(obj)`. These record both the
object and its path from the avatar root. A reference that has only
`referencePath` set also resolved in a 1.20.1 build, but it depends on the
path still matching when MA looks it up. The target must be inside the
avatar.

**`[DisallowMultipleComponent]`.** MA Parameters, Bone Proxy, and Merge
Armature allow only one instance per GameObject. The user may already have
one on the object you'd target. Put yours on a GameObject you create.

**Merge Animator paths.** With `pathMode = Relative` (the field initializer),
paths in the merged clips are relative to the Merge Animator's own object,
or to `relativePathRoot` if it's set (checked). Generate the controller with
paths relative to that object, or use `Absolute` with paths from the avatar
root. With `mergeAnimatorMode = Replace`, two Merge Animators replacing the
same layer type are an error.

**Parameters.** To have MA write your parameters into the Expression
Parameters asset, generate MA Parameters. `expression-parameters.md` covers
that route, its rename scope, and the cross-platform naming rules.

**Reactive components** (Object Toggle, Shape Changer, Material Setter, ...)
can be generated like any other component. MA documents their activation
timing as subject to change, and reworked their animator implementation in
1.19.0 and again in 1.19.2. Don't build anything that depends on the layers
they generate or on their exact timing.

## Prefabs that are part of the plugin

A plugin package may include prefabs with MA components as building blocks:
a template the pass instantiates, or a prefab users drop onto the avatar
next to the plugin's own component. MA treats these like any other MA
components, with a few points specific to shipped assets.

**Instantiating your own prefab from a pass** works in Generating, before
MA, with both `PrefabUtility.InstantiatePrefab` and `Object.Instantiate`.
Relative Merge Animator paths and internal parameters resolve per instance
(checked). `Object.Instantiate` names the copy `Name(Clone)`. That name ends
up in animation paths and in the path that internal parameter names are
derived from, so rename the instance to a deterministic name.

When authoring the prefab:

- **It needs MA installed.** Without MA, the prefab's MA components become
  missing scripts. Declare MA in `vpmDependencies` even if no code of yours
  references MA. If MA is optional for the plugin, use such prefabs only on
  the MA path (for example, instantiate them from the MA integration
  assembly). A user-facing prefab can also be split into a base prefab
  without MA components and a variant that adds them (Create Base in prefab
  mode).
- **Use internal parameters (Auto rename)** so the prefab doesn't collide
  with other gimmicks, or with a second copy of itself. Two instances of the
  same prefab got distinct names, `gimmick_param$<hash>` (checked). The hash
  comes from the object's path (since MA 1.12.0), so changing the hierarchy
  changes the name. For parameters that must match across platform builds,
  read `expression-parameters.md` first.
- **Merge Animator:** use `Relative` path mode, so the prefab can sit
  anywhere in the hierarchy. Turn on Match Avatar Write Defaults unless your
  controller depends on a specific write-defaults setting.
- **Bone Proxy:** use `AsChildAtRoot` for a prefab meant to fit any avatar.
  `AsChildKeepWorldPose` keeps a pose hand-placed on one specific avatar.

**Version tags (MA 1.18.0+).** MA records a minimum MA version in every MA
component when it's added or edited in the Editor, including by editor
scripts that call `AddComponent` (checked). The recorded value is the editing
MA's minor version, `x.y.0`. Opening the prefab in an older MA (1.18.0 or
later) shows a blocking warning that lists the prefab. Build-time copies are
discarded, so this matters only for assets you ship:

- Author the prefab on the oldest MA minor version you support, or lower the
  tag with `GameObject` / `Assets` > `Modular Avatar` > `Reset version
  information`.
- Keep the `vpmDependencies` lower bound at or above the recorded version.
- Avoid authoring shipped prefabs on an MA prerelease. MA warns about this in
  its export dialog.

## Version notes

From MA's changelog. Use these for the `vpmDependencies` lower bound.

| Version | Change relevant to plugins |
|---|---|
| 1.12.0 | Merge Animator `mergeAnimatorMode` (Replace). Auto rename and automatic Menu Item parameters derive names from the object path. |
| 1.13.0 | `ModularAvatarMenuItem.PortableControl` API; the old `Control` API is to be removed in 2.0. MA Platform Filter. |
| 1.14.0 | `ModularAvatarMergeArmature.GetBonesMapping()`. |
| 1.15.0 | MA no longer requires the VRChat SDK; VRChat-only types are compiled conditionally. |
| 1.16.1 | Match Avatar Write Defaults defaults to on, in the Inspector only. |
| 1.18.0 | Version tags and the older-version warning for assets. |
| 1.19.0 | `ParameterConfig` bit width, representation, and lerp options (see `expression-parameters.md`). `UnityObjectIDHelper` removed from the public API. Reactive components reworked. |
| 1.19.2 | Reactive components moved back to independent layers. |
| 1.19.5 | Menu Items bound to a declared Bool take the starting value from the declaration, not from `isDefault` (as in 1.18.x). |
| 1.20.0 | `ModularAvatarNativeFT` (MA Native Facial Tracking; works with VRChat SDK 3.10.6+) can be generated like other components (checked). Parameter introspection reports every Menu Item that names a parameter; before, one that controlled no reactive component was missing. Sync Parameter Sequence does nothing with VRChat SDK 3.11.0-beta.1+. |
