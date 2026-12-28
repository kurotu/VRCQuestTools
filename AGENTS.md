# VRCQuestTools

Unity editor extension for converting VRChat PC avatars to Android (Quest/PICO) platform.

## Commands

### Unity Editor Operations (via uloop skills)

Compile and test through the [unity-cli-loop](https://github.com/hatayama/unity-cli-loop)-based `uloop-*` skills. Run `uloop-launch` first to start Unity, then the other `uloop-*` skills (`uloop-compile`, `uloop-run-tests`, `uloop-get-logs`, ...) once the editor is ready.

In a freshly created worktree or clone, run the `worktree-setup` skill (VPM package resolution + astcenc download) **before** launching Unity. Launching Unity first can fail or generate broken package state.

Note: When you need to execute `npm` and `npx`, use `pnpm` and `pnpm dlx` instead.

### Cloud / headless Linux (no local Unity Editor)

The `uloop-*` skills need a running editor. In Claude Code cloud environments, use the Docker-based script instead. It installs what is missing (Unity image, Android/iOS Build Support, vrc-get, VPM packages, astcenc) by itself.

| Command | Description |
|---------|-------------|
| `scripts/unity-docker.sh test` | Run all EditMode tests with the Windows build target |
| `scripts/unity-docker.sh test --target android` | Same with the Android build target (`ios` for iOS) |
| `scripts/unity-docker.sh test -testFilter <regex>` | Run matching tests only |
| `scripts/unity-docker.sh run [--target <target>] -executeMethod <method> -quit` | Run any batch mode command |

- `UNITY_EMAIL` and `UNITY_PASSWORD` must be set in the environment.
- The first run takes about 4 minutes, so run it with a timeout of 10 minutes. Results are in `Artifacts/editmode-results.xml`, the Editor log in `Logs/unity-docker.log`.
- Tests for NDMF, lilToon, etc. are skipped unless the packages are installed. To run them, add the VPM repositories and packages in the same way as the `test` job of `.github/workflows/build.yml` (`vrc-get repo add`, `scripts/vrc-get-install.sh`), preferably in a copy of the project. Do not commit the resulting `Packages/*.json` changes.

### Lint

| Command | Description |
|---------|-------------|
| `pwsh scripts/lint.ps1` | Lint on Windows (builds .sln then checks VRCQuestTools*.csproj) |
| `bash scripts/lint.sh` | Lint on Linux CI |

### Fallback (no Unity Editor and no Docker)

> `dotnet build VRCQuestTools.sln` — build only; requires Unity-generated .sln/.csproj files (Unity 2022.3.22f1). Tests are not runnable without Unity; CI uses `game-ci/unity-test-runner`.

## Architecture

```
Packages/com.github.kurotu.vrc-quest-tools/   # Main VPM package
  Editor/            # Editor-only code (bulk of the project): Models/, NDMF/, Services/, Utils/, Views/, ViewModels/, Inspector/, I18n/, Automators/
  Runtime/           # Runtime components on avatars (AvatarConverterSettings, etc.) and their data models
  Shader/            # Custom shaders for material baking
  ComputeShader/     # Compute shaders (normal map downsampling)

Assets/VRCQuestTools-Tests/        # NUnit EditMode tests (Editor/) and test data (Fixtures/)
Assets/VRCQuestTools-DebugUtil/    # Debug utilities (editor menu)
Website/                           # Docusaurus documentation site (see the docs-website skill)
scripts/                           # CI/automation scripts (bump, lint, release)
```

## Code Style

- **Access modifiers:** All types are `internal` unless they must be public.
- **File headers:** C# source files in the main packages should include a copyright header (`// <copyright file="..." company="kurotu">`); new or modified files must follow this pattern, though some older files may not yet be updated.
- **Line endings:** Preserve each existing file's current line endings when editing. Only newly added files should use LF (`\n`). Do not bulk-convert existing CRLF files to LF because this repository still contains many CRLF files and mass normalization creates large, noisy diffs.
- **Conditional compilation:** `#if VQT_HAS_NDMF` guards for optional NDMF features.
- Everything else (naming, XML docs, spacing) is enforced by StyleCop analyzers with project-specific suppressions in `Assets/Default.ruleset`; match the surrounding code and run lint to verify.

## Testing

- Always run relevant tests after implementing code changes (`uloop-run-tests`).
- Tests live in `Assets/VRCQuestTools-Tests/Editor/` (NUnit EditMode); test data in `Assets/VRCQuestTools-Tests/Fixtures/` (materials, prefabs, textures, scenes, JSON).
- CI runs the tests against multiple VRChat SDK versions and optional dependency combinations (NDMF, Modular Avatar, lilToon, AAO).

## Documentation Website

The end-user manual lives in `Website/` (Docusaurus, bilingual en/ja). Use the `docs-website` skill whenever you create or edit anything under `Website/`, and the `docs-screenshots` skill to capture or update screenshots.

## Dependencies (Optional/Conditional)

The tool supports several optional VRChat community packages via conditional compilation:

| Package | Compile Symbol | Purpose |
|---------|---------------|---------|
| [NDMF](https://github.com/bdunderscore/ndmf) | `VQT_HAS_NDMF` | Non-destructive avatar processing |
| [Modular Avatar](https://modular-avatar.nadena.dev/) | — | Avatar component system |
| [lilToon](https://lilxyzw.github.io/lilToon/) | — | Toon shader conversion |
| [Avatar Optimizer (AAO)](https://vpm.anatawa12.com/) | — | Avatar optimization (MergePhysBone via reflection) |

## Gotchas

- **Leave `Packages/*.json` and `ProjectSettings/*` alone:** Unity/VPM rewrites these as a side effect of normal operations (opening the project, compiling, resolving packages). Do not stage/commit them unless a PR explicitly intends to update Unity/VPM project configuration, and do not `git checkout`/revert them either — they are legitimate local state, not stray edits to clean up. Simply don't touch them.
- **Cannot build/test without Unity:** The .sln and .csproj files are generated by Unity. Lint (`scripts/lint.ps1`) requires them to exist first.
- **AAO reflection:** AAO MergePhysBone is detected via reflection (`AAOMergePhysBoneReflectionInfo.Default`). When AAO is not installed, `Default` is null — always null-check.
- **CI GPU limitations:** Linux CI has limited GPU support: `SystemInfo.supportsAsyncGPUReadback` returns true but `AsyncGPUReadback` fails for RenderTexture assets. Tests need `LogAssert.ignoreFailingMessages` and platform-specific expected values.
- **Version in two places:** Version is in both `package.json` and `VRCQuestTools.cs` (`Version` constant). Use `scripts/bump.sh` to keep them in sync.
- **Localization:** i18n uses `.po` files in `Editor/I18n/`. Crowdin manages translations (`crowdin.yml`). English is the fallback.
