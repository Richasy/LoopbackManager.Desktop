# LoopbackManager.Shell

Native Windows loopback exemption manager built with [Sprout](https://github.com/Richasy/Sprout) (`0.1.0-rodel.140.1.gb6d163eb88fc` in `Directory.Build.props`) on Direct2D/DirectComposition, with no WinUI dependency. `Microsoft.WindowsAppSDK.Foundation` is included only for non-UI `Microsoft.Windows.Storage.ApplicationData` settings storage.

## Development

Install the .NET 11 SDK (pinned in `global.json`) and configure user-level NuGet read credentials for the `sprout` Azure Artifacts feed defined in `nuget.config` — never store credentials in the repository.

```powershell
dotnet run --project src\LoopbackManager.Shell -p:SproutRunPackaged=false
dotnet test --solution LoopbackManager.sln
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-style.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-localization.ps1
```

Package identity is detected at runtime via `Sprout.PackageIdentity.IsPackaged`, preserving the `v1` settings container (`Richasy`/`LoopbackManager` when unpackaged) and the `WindowPlacement` key. The window follows the system theme, remembers its placement, and adapts live to the 15 supported UI languages (`zh-CN`, `zh-Hant`, `en-US`, `ja`, `ko`, `de`, `fr`, `es`, `pt-BR`, `ru`, `it`, `pl`, `tr`, `id`, `ar`, including right-to-left layout for Arabic). Pass `--language <code>` (for example `--language=ar`) to override the startup language.

## Publishing

```powershell
dotnet publish src\LoopbackManager.Shell -c Release -r win-x64
```

Publishing requires the Windows NativeAOT C++ toolchain (`vcvars64`) and Windows SDK. Keep the identity in `Package.appxmanifest` (`Richasy.LoopbackManager` / `CN=Richasy`); signing credentials are provided by the local environment. Store and multi-RID MSIX packaging runs in Windows PowerShell (`powershell.exe`) with `Platform` and `PlatformTarget` cleared.

## Entry Points

- `Program.cs` — Direct2D backend, single-instance host, and shared `AppStore` registration.
- `App.cs` — Window creation, system theme synchronization, placement persistence, and startup load.
- `AppRoot.cs` / `Views/` — Declarative Sprout UI, always-mounted virtualized app list, composable list state views, and status banners.
- `State/` — Reactive stores (`AppStore`, `AppItemStore`) and load error presentation (`LoadError`) for inventory loading, filtering, concurrency guards, and snapshot commits.
- `Loopback/` — NativeAOT-safe FirewallAPI / `PackageManager` boundary and hidden SID preservation.
- `Platform/` — Runtime-aware `ApplicationData` `v1` container access and shell folder launch helpers.

## Standards

See [AGENTS.md](../../AGENTS.md) for engineering invariants and [tests/GUIDELINES.md](../../tests/GUIDELINES.md) for test design guidelines.
