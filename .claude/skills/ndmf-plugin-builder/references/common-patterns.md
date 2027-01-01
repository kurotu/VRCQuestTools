# Common NDMF Plugin Patterns

## Non-destructively duplicating a shared asset (material, texture, ...)

The shape of almost every "convert X" NDMF pass is:

1. Find every distinct instance of the thing you want to convert, across
   **both** live component references (renderer materials, etc.) and animation
   curves -- build a single de-duplicating cache
   (`Dictionary<Material, Material>` or similar) keyed by the original object,
   so the same original always maps to the same converted clone. Without this
   cache, a renderer and an animation clip that both reference the same
   original material would silently diverge into two different clones after
   conversion -- easy to miss in a small test scene, and a real correctness
   bug in an avatar where many outfit toggles share one material.
2. For each original, clone it (e.g. `new Material(original)`), apply your
   changes to the *clone*, then replace every reference (renderer materials,
   animation curves -- see below) with the clone. Never mutate `original` in
   place -- part of the point of choosing NDMF over an in-place editor script
   is that the source asset stays exactly what the user sees in the Project
   window after a build.
3. Call `ObjectRegistry.RegisterReplacedObject(original, clone)` for every
   clone you create -- see `api-reference.md`. If the new material also
   carries textures you generated, register those too: the material's entry
   doesn't cover them (see "Register replaced textures, not just the
   material" below). You do *not* need
   `context.AssetSaver.SaveAsset(clone)` here: because step 2 already wired
   the clone into a live reference or animation curve, NDMF's end-of-build
   serialization finds it via that reference and persists it automatically.
   The narrow cases where `SaveAsset` *is* needed -- and why it's not a
   safety net for a clone you forgot to wire in -- are covered under
   `AssetSaver` in `api-reference.md`.

### Gotcha: a getter that "resolves" a value doesn't tell you what was explicitly set

It's tempting to read a property before changing something and write it back
afterward to "preserve" it, e.g.
`var q = original.renderQueue; clone.shader = newShader; clone.renderQueue = q;`.
Don't do this reflexively -- verify first what the getter actually returns.
`Material.renderQueue`'s getter, for example, always returns the *resolved*
integer queue; there is no way to read back "unset" even when the material has
no explicit override. Round-tripping through it like this bakes in whatever
number the *old* shader happened to resolve to, silently overriding whatever
queue the *new* shader would otherwise pick by default -- and it will look
correct in casual testing because the number is still "a valid queue", just
the wrong one. The copy constructor (`new Material(original)`) already copies
the real underlying override state (including "no override") correctly on its
own -- trust it, and don't touch a property like this unless you have a
specific, verified reason to.

This generalizes beyond render queues: before writing code that reads a Unity
property back in order to restore it later, check whether the getter can
actually represent every state the setter can produce. If it collapses several
underlying states into one resolved value, round-tripping through it is lossy,
and the bug will compile fine and often look fine in a quick check.

### Gotcha: Material Variants silently ignore changes on their clones too

If `original` is a Material Variant (`original.isVariant == true`, non-null
`original.parent`), `new Material(original)` produces *another* variant --
`clone.isVariant` stays `true` and `clone.parent` stays non-null. A subsequent
`clone.shader = newShader` (or other change the variant system locks) is then
**silently ignored**: no exception, no console warning, the clone just keeps
rendering with the parent's shader. This is easy to miss because everything
compiles and runs without complaint -- you only notice when the "converted"
material still looks like the original.

Fix: break the link right after cloning, before making the change the variant
system would otherwise reject:

```csharp
var clone = new Material(original);
if (clone.parent != null) clone.parent = null; // bakes current values, becomes standalone
clone.shader = newShader; // now actually takes effect
```

Setting `parent = null` bakes the variant's currently-resolved values
(inherited plus any overrides) into the clone as a standalone material --
nothing is lost, but the clone is no longer subject to its former parent's
restrictions. Confirm this behavior against whatever Unity version the project
actually targets by testing it in the real Editor (see `testing.md`) rather
than assuming -- it's the kind of "quiet by design" API behavior that is worth
a quick empirical check rather than trusting from memory, and could change
across Unity versions.

## Rewriting animation references to match

Any renderer or component you modify might also be the target of an
animator-driven override (a toggle, an outfit swap, a material-swap
animation). If you only update the live value and skip the animation layer,
the avatar looks correct in the Editor and in Play Mode right up until the
*first* time that animation actually plays -- then it snaps back to the
unconverted value. Always pair a "modify the live reference" step with an
`AnimationIndex.RewriteObjectCurves` pass (or the equivalent for whatever kind
of curve you're touching) using the exact same mapping you used for live
references -- see `api-reference.md`'s animation section. Reuse the same
per-original cache from the duplication pattern above so a renderer and an
animation clip that reference the same original resolve to the *same* clone.

## Generating or reading textures in a pass

Read this when a pass creates a `Texture2D` (baking a mask, packing channels,
building an atlas) or reads pixels from the avatar's textures. Everything
below was checked on Unity 2022.3.22f1 (D3D11) with NDMF 1.15.0.

### Call `Apply()` after writing pixels

`SetPixel`, `SetPixels`, `SetPixels32`, `SetPixelData` and `ReadPixels` only
write the texture's CPU-side copy. The GPU copy keeps whatever it held when
the texture was created until you call `Apply()`. If you forget it, your own
pass can look fine (`GetPixels` reads the CPU copy, which is correct), but
anything that reads through the GPU sees the old contents:

- Scene rendering.
- Other plugins later in the build. A plugin that processes textures can't
  assume Read/Write is enabled, because imported avatar textures normally
  have it off. So it typically reads by `Graphics.Blit` into a RenderTexture
  plus `ReadPixels`, which goes through the GPU copy. It then bakes your
  texture's stale contents into its own output.

The stale contents depend on how the texture was created: grey with alpha
around 0.8 for a default `RGBA32`/`RGB24` texture, transparent black for
half/float formats, and garbage with `TextureCreationFlags.DontInitializePixels`.

Don't count on NDMF to fix this. `context.AssetSaver.SaveAsset` doesn't
upload anything. The GPU copy is only refreshed as a side effect when NDMF
serializes generated assets: at the end of the build, and for a VRChat
avatar's SDK build or Play mode also between Transforming and Optimizing. So
the bug depends on the build path and on plugin order. For example, a texture
made in Transforming and read in Optimizing comes out right on upload and in
Play mode but wrong in Manual Bake.

Mipmaps make it worse. `new Texture2D(w, h)` has a mip chain by default, and
mips are only generated by `Apply(updateMipmaps: true)`, which is the
default. Without it, or with `Apply(false)`, the lower mips keep their
initial contents. End-of-build serialization repairs mip 0 but never
generates mips, so the saved asset ships with grey lower mips, and the avatar
looks wrong from a distance.

`LoadImage` and `EditorUtility.CompressTexture` upload to the GPU themselves,
but call `Apply()` anyway after writing pixels by hand.

### Making the result non-readable is fine

```csharp
var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true);
tex.SetPixels32(pixels);
tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
```

`makeNoLongerReadable: true` drops the CPU copy. NDMF still saves the
texture correctly, pixels and mips included. The readable flag is saved with
the asset, so a texture left readable keeps a CPU-side copy at runtime too.
A later plugin's `GetPixels` on it throws, but that is the same state as an
imported texture with Read/Write off, which such a plugin has to handle
anyway. `EditorUtility.CompressTexture` still works on it. Leaving the
texture readable is also fine if nothing needs the memory back.

### Reading a texture that isn't readable

Read it through the GPU rather than by changing its importer:

```csharp
// Returns a temporary readable copy; destroy it when you're done.
static Texture2D ReadableCopy(Texture src)
{
    // Match the source's color space, or the values come back gamma-shifted.
    bool linear = !UnityEngine.Experimental.Rendering.GraphicsFormatUtility
        .IsSRGBFormat(src.graphicsFormat);
    var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32,
        linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
    var prev = RenderTexture.active;
    try
    {
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, linear);
        copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0, false);
        copy.Apply();
        return copy;
    }
    finally
    {
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
    }
}
```

Don't set `TextureImporter.isReadable` and call `SaveAndReimport()` from a
pass:

- It rewrites the user's `.meta` file, which breaks the non-destructive
  promise.
- It is slow.
- It doesn't work in every build path. Manual Bake runs all passes inside
  `AssetDatabase.StartAssetEditing()`, so the reimport is deferred until
  after the build. Apply on Play and VRChat SDK builds don't do this. NDMF
  treats the mismatch as a bug but keeps it for compatibility, so don't
  depend on either behavior. The same goes for any other asset import or
  reimport during a pass.

A generated texture has no importer at all, so the GPU route is the only one
that works for both kinds of input.

### Register replaced textures, not just the material

Swapping a material can replace textures without your code ever thinking of
it as a texture swap: you convert material A to B, and B's `_MainTex` is a
baked, recolored, resized or re-encoded version of A's. `ObjectRegistry`
tracks each object separately, so registering A -> B says nothing about the
textures. Register both:

```csharp
// Bake() is your own generation step. Cache per (source, settings), so each
// output is created once and registered once, right where it's created.
Texture2D GetOrBake(Texture2D source)
{
    if (_baked.TryGetValue(source, out var baked)) return baked;
    baked = Bake(source);
    ObjectRegistry.RegisterReplacedObject(source, baked);
    return _baked[source] = baked;
}

var converted = new Material(targetShader);
ObjectRegistry.RegisterReplacedObject(original, converted);
var mainTex = original.GetTexture("_MainTex") as Texture2D;
if (mainTex != null) // the slot may be empty
    converted.SetTexture("_MainTex", GetOrBake(mainTex));
```

This changes the build output, not only error reports. Texture optimizers
use the entry to find the source asset behind a generated texture. LAC
(Avatar Compressor, `dev.limitex.avatar-compressor`, 0.8.0+) does two things
with it:

- It skips a texture that has no asset path, even through the registry,
  because a texture generated from nothing may hold data that compression
  would corrupt. Your unregistered texture ships at the size and format you
  made it, often uncompressed.
- It looks up the user's per-texture settings (excluded textures and paths,
  frozen size/format) by the source asset.

Checked with LAC's December 2026 source on NDMF 1.15.4, for a generated
512px `RGBA32` texture placed in a new material:

| Your pass runs in | Build path | Only the material registered | Texture registered too |
|---|---|---|---|
| Transforming | Manual Bake | not compressed | compressed, user's settings applied |
| Transforming | VRChat SDK build, Play mode | compressed, **user's settings ignored** | compressed, user's settings applied |
| Optimizing, before LAC | all | not compressed | compressed, user's settings applied |

The second row differs because NDMF saves generated assets between
Transforming and Optimizing there, which gives the texture a path of its own.
So a missing registration can look fine on upload while a texture the user
excluded gets compressed anyway. `AssetSaver.SaveAsset` isn't a substitute:
it also gives the texture its own path rather than a link to the source.

If your pass creates textures in Optimizing, it also has to run before LAC
for LAC to see them: `.BeforePlugin("dev.limitex.avatar-compressor.texture")`
(a soft dependency, safe without LAC installed).

Which source to register:

- **Several inputs, one output** (layers baked together, an atlas): an output
  can have only one source. Use the one it mainly stands in for, such as the
  main texture that the layers were baked onto. For an atlas with no main
  input, any color input lets optimizers process it, but that input's user
  settings then apply to the whole atlas.
- **One input, several outputs**: register each output with the same source.
- **No source, or the output holds non-color data** (positions, lookup
  tables, packed values that must stay exact): don't register it. Being
  skipped by optimizers is what you want there. A processed normal map or
  mask still counts as a version of its source, so register it.
- **The new material uses existing texture assets as they are** (the user
  supplied B with its own textures): register the material only. Those
  textures already have their own asset path and settings, and mapping them
  to A's textures would apply the wrong ones.

## Settings component design

- One `MonoBehaviour : INDMFEditorOnly` per concern, discovered via
  `avatarRoot.GetComponentsInChildren<YourSettings>(true)`. Decide up front
  what happens if more than one exists in the hierarchy (reporting a NonFatal
  `ErrorReport` and using the one closest to the root is a reasonable default)
  and what happens if none exists (usually: skip the whole pass rather than
  silently applying default behavior nobody asked for).
- Give it a `[HelpURL("...")]` pointing at user documentation, and
  `[DisallowMultipleComponent]` if only one instance per GameObject makes
  sense for the feature.
- If the component's job is purely to configure a build-time transform,
  destroy it at the end of the pass -- see "Package & component conventions"
  in `api-reference.md` for the reasoning and the exception. Destroy it on
  *every* exit path, including "feature disabled, nothing to do" early
  returns: a leftover component reaches Avatar Optimizer as an unknown
  component (see SKILL.md Step 3, item 5).
