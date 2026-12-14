# NOVA Island

An original Dynamic Island-style desktop application for Windows.

> **Status:** Stage 1 (core island and glass foundation) is implemented and passes CI on Windows. It still needs a manual check on the target device. See [PROJECT_STATUS.md](PROJECT_STATUS.md).

## What works today

- A floating pill at the top centre of the screen, showing the time
- Click to expand; close with **Tutup** or by clicking outside
- Expanded panel: date, time, power source and battery, network availability
- **Pindah layar** (shown with more than one monitor) and **Keluar**
- Starting the app again opens the panel of the running copy

The interface text is in Indonesian.

## Design identity

- Minimalist
- Liquid Glass
- Premium and elegant
- Dark translucent surfaces
- Smooth animations
- Lightweight desktop experience

## Technology

| Area | Choice |
|---|---|
| Language | C# |
| UI framework | WPF |
| Runtime | .NET 10 LTS |
| Architecture | MVVM |
| Platform | Windows 11 64-bit |

## Target device

Intel Core i5 (8th generation), 8 GB RAM, NVIDIA MX230, Windows 11 64-bit.

## Building

Requires Windows and the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet build NovaIsland.slnx -c Release
dotnet run --project tests/NovaIsland.Core.Tests -c Release
dotnet run --project src/NovaIsland.App -c Release
```

The UI smoke test moves the mouse and clicks, so leave the computer alone while it runs. Close any running copy first.

```powershell
powershell -ExecutionPolicy Bypass -File tests/smoke/Smoke-Test.ps1 -Exe src/NovaIsland.App/bin/Release/net10.0-windows/NovaIsland.exe
```

Logs: `%LOCALAPPDATA%\NovaIsland\logs\nova.log`

## Architecture

| Path | Contents |
|---|---|
| `src/NovaIsland.Core` | No UI dependency: view models, island geometry, spring curve, placement maths, logger |
| `src/NovaIsland.App` | WPF window, glass control and theme, Windows integration |
| `tests/NovaIsland.Core.Tests` | Console test runner with no packages |
| `tests/smoke` | Launches the real app and clicks through it |

New features plug into the panel by implementing `IIslandModule`, adding it to `IslandViewModel.Modules` and giving it a `DataTemplate`.

## Technical decisions

- **Glass without desktop blur.** The look comes from gradients, a highlight border and layered shadows. Windows system backdrops apply to a rectangular window and do not combine easily with a free-form transparent capsule.
- **Fixed-size transparent window.** Only the island inside it animates. Fully transparent areas pass clicks through.
- **No focus stealing.** The window never activates, so there is no keyboard control yet.
- **No polling.** The clock wakes once a minute; everything else reacts to Windows messages and events. A mouse hook exists only while the panel is open.
- **Fallbacks.** Solid surface when transparency effects are off or high contrast is on; no animation when Windows animations are off or there is no hardware rendering.

## Contributing

- Work on a feature branch and open a pull request. Do not commit directly to `main`.
- Keep changes focused.
- Before editing, check [PROJECT_STATUS.md](PROJECT_STATUS.md) for files someone else is working on.
- Report build and test results only for commands that were actually run.
- Add dependencies only when they are necessary.

## Documentation

- [PROJECT_STATUS.md](PROJECT_STATUS.md): current state and coordination
- [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md): priorities and proposed order of work
