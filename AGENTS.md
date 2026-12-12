# LoopbackManager.Desktop — Operating Standard

This document is the single canonical engineering standard for `LoopbackManager.Desktop`. Keep it concise, accurate, and free of historical logs or speculative rules.

> Follow `eng-core` for workflow/review/worktree gates and `rodel-ui-craft` for Sprout desktop UI craft; project-specific invariants below stay authoritative.

## Stack & Toolchain

- **Runtime & SDK**: .NET 11 (`net11.0-windows10.0.19041.0`), pinned in `global.json` with Microsoft.Testing.Platform as the test runner.
- **UI Framework**: [Sprout](https://github.com/Richasy/Sprout) rendered via Direct2D/DirectComposition (`Sprout.Backend.D2D`); **no WinUI**. Direct Sprout package versions are unified by `SproutVersion` in `Directory.Build.props` and resolved from the `sprout` Azure Artifacts feed in `nuget.config` (credentials live in user-level NuGet configuration — never commit credentials).
- **Platform Support**: `Microsoft.WindowsAppSDK.Foundation` (with explicit `InteractiveExperiences`) is used only for non-UI `ApplicationData` storage.
- **Packaging**: NativeAOT + MSIX (`Richasy.LoopbackManager`, publisher `CN=Richasy` in `src\LoopbackManager.Shell\Package.appxmanifest`).
- **Tests**: `MSTest.Sdk` + Microsoft.Testing.Platform:
  - Run tests with `dotnet test --solution LoopbackManager.sln`.
  - `tests\LoopbackManager.Shell.Tests\LoopbackManager.Shell.Tests.csproj` sets `WindowsAppSdkUndockedRegFreeWinRTInitialize=false` because the referenced `LoopbackManager.Shell` assembly already compiles and registers the UndockedRegFreeWinRT auto-initializer (exposed via `InternalsVisibleTo`).

## Architecture & Target Module Layout

Keep boundaries clear and single-purpose inside `src\LoopbackManager.Shell`:

- **`Loopback/`** — Win32 FirewallAPI (`NetworkIsolation*`) and `PackageManager` boundary (`ILoopbackService`, `LoopbackService`, and domain/enumeration snapshots). Native interop stays strictly inside this boundary and uses NativeAOT-safe `[LibraryImport]` + blittable structs.
- **`Platform/`** — Local settings persistence (`ApplicationData`), 15-language/RTL resolution (`AppLanguages`), and OS shell launch helpers (`FolderLauncher`).
- **`State/`** — Reactive stores (`AppStore`, `AppItemStore`) and load error presentation (`LoadError`).
- **`Views/`** — Composable controls and pure `[View]` leaves.

Keep **one** service interface (`ILoopbackService`). Do not introduce parallel frameworks, generic service layers, or speculative abstractions.

## Core Product Invariants

1. **Full-set loopback writes**: `NetworkIsolationSetAppContainerConfig` replaces the entire exemption set.
   - Always preserve hidden exempt SIDs (exempt SIDs without a visible editable row).
   - Never write without a trusted loaded inventory (`Apps.IsSuccess`) or while a load or save is already in flight.
   - Commit only the exact snapshot sent to Windows so edits made during an in-flight save remain pending.
2. **Real Windows enumeration resilience**:
   - On `RPC_X_NULL_REF_POINTER` (`1780`), retry `NetworkIsolationEnumAppContainers` once with `NETISO_FLAG_FORCE_COMPUTE_BINARIES`.
   - When batch FirewallAPI enumeration fails, fall back to per-package enumeration via `PackageManager` + `DeriveAppContainerSidFromAppContainerName`.
   - Skip malformed individual entries/packages and surface partial-load disclosure in the UI without hiding readable apps.
   - Pair every native allocation with cleanup on all exit paths.
3. **ScrollView mounting & conditional phase overlays**: Keep `AppList`'s `ScrollView` mounted in layout across all load phases (idle, loading, error, empty, success). Collapsing or conditionally unmounting it breaks Store cold-start wheel input until a window resize. Mount sibling phase overlays (`LoadingStateView`, `LoadErrorView`, `EmptyStateView`) via `When(...)` rather than `.Visible(false)` so inactive overlays do not leak offscreen controls into UI Automation.
4. **Runtime package identity & settings compatibility**: Detect packaging at runtime via `Sprout.PackageIdentity.IsPackaged`, preserving the `v1` container (using `Richasy`/`LoopbackManager` when unpackaged) and the `WindowPlacement` setting key.
5. **Localization, RTL & UI automation stability**: Keep all 15 RMCL-aligned `.resw` locales (`zh-CN`, `zh-Hant`, `en-US`, `ja`, `ko`, `de`, `fr`, `es`, `pt-BR`, `ru`, `it`, `pl`, `tr`, `id`, `ar`) synchronized with `Platform/AppLanguages.cs`. Arabic (`ar`) switches `Window.FlowDirection` to `RightToLeft`. Isolate mixed-script external names (`DisplayName`) with `.FlowDirection(FlowDirection.DetectFromContent).HAlign(HorizontalAlignment.Left)` and technical identifiers (`PackageFullName`, `LoadError.Details`) with `FlowDirection.LeftToRight`. Preserve existing `AutomationId` values (`AppSearchBox`, `SaveButton`, `AppListScrollView`, `SelectAllButton`, `ResetButton`, `RefreshButton`, `RetryLoadButton`, `EmptyStateMessage`, `OpenFolderButton_<ContainerName>`).
6. **Cross-RID publish hygiene**: Running `dotnet publish -r win-arm64` updates `obj/project.assets.json` for `win-arm64`; run `dotnet restore LoopbackManager.sln` before returning to host `win-x64` `--no-restore` builds or `scripts/check-style.ps1`.

## UI Composition & No Over-Defense

- Keep UI components small and composable (`<= 5` parameters per component/view unless clearly justified).
- Prefer `[View]` for pure value leaves (respecting `SPROUT074` — never perform live theme reads inside `[View]`; use `Brush.Theme(...)` tokens or control schemes) and `Control` for reactive store consumers or local widget lifetimes (`Debouncer`, `InfoBar` dismissal).
- Do not write over-defensive code:
  - No `throw` statements inside `finally` blocks.
  - No redundant catch matrices catching overlapping exceptions with identical handling.
  - No duplicate guard flags split across store and view for the same transition.
  - No redundant post-write reads that mask real operation status or invent false failures.

## Style, XML Docs & Localization

- Public methods and properties require concise, accurate XML documentation describing responsibility and side effects (use `<inheritdoc/>` where appropriate).
- Follow `.editorconfig`, including `string.Empty` (`RCS1078`) and the file header `// Copyright (c) Richasy. All rights reserved.` (`IDE0073`).
- Formatting uses standard SDK `dotnet format` + `.editorconfig` only (no external `sprout-format` or CSharpier). Preserve readable Sprout DSL tree indentation.
- Validate style and localization before finishing work:
  - `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-style.ps1` (pass `-Fix` to apply fixes).
  - `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-localization.ps1`.

## Testing & Delivery

- Follow [`tests/GUIDELINES.md`](tests/GUIDELINES.md): test real behavioral contracts and regression risks; never write mechanical getter, constant, or mapping-matrix tests.
- Never mutate host Windows loopback configuration during automated or manual tests — test write paths against `ILoopbackService` fakes.
- Run interactive UI and packaged MSIX verification inside the Hyper-V VM using `sprout-devtools`; never disturb the host desktop.
- Store and multi-RID MSIX packaging must run in Windows PowerShell (`powershell.exe`) after `vcvars64` with `Platform` and `PlatformTarget` environment variables cleared.
- Prose-only doc edits require diff review and `git diff --check` (no builds or tests).
- Develop on feature branches/worktrees (keep primary `main` clean); do not merge to `main` until user behavior review is complete.
