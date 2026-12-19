# NOVA Island

An original Dynamic Island-style desktop application for Windows.

> **Status:** Stage 1 (UI, Windows media session, local LRC lyrics) passes CI on Windows. It has **not** been checked on the target device yet: see [DEVICE_VALIDATION.md](DEVICE_VALIDATION.md). A runnable build is the `NovaIsland-win-x64` artifact of the CI `build` workflow. Lyrics come from local .lrc files and, optionally, LRCLIB (see [LYRICS.md](LYRICS.md)). Prayer times are not built yet. See [PROJECT_STATUS.md](PROJECT_STATUS.md).

## What works today

- Compact pill with time, date, network and battery
- Expanded panel with shortcuts, greeting, battery, network and live CPU use
- Appearance (adaptive wallpaper colour, 7 presets, manual colours), glass (backdrop, blur, transparency, reflection, border, shadow), motion (speed, bounce, reduced motion), layout (pill size, panel width, left/centre/right, monitor), hide in full screen, notifications. All saved between runs; "Kembalikan ke default" resets
- Short notices when the charger or network changes
- Minimal lyrics idle: while music plays the pill shows only the current lyric line (expanded panel keeps artwork, controls and lyric status)
- Glass profiles Subtle / Balanced / Premium with manual opacity and intensity
- Performance page (System → Performa PC): CPU, RAM, every GPU adapter, disk and network from real Windows counters; temperature shows N/A
- Ctrl+Alt+N opens the island for keyboard use; Esc or a click outside closes it
- Starting the app again opens the panel of the running copy

**Preview only:** the Music, Lyrics and Prayer pages show an empty state. A button loads clearly labelled sample data so the layout and controls can be tried. No media player is read, no lyrics are fetched and no prayer time is calculated.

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

The UI smoke test uses the mouse and keyboard, so leave the computer alone while it runs. Close any running copy first.

```powershell
powershell -ExecutionPolicy Bypass -File tests/smoke/Smoke-Test.ps1 -Exe src/NovaIsland.App/bin/Release/net10.0-windows10.0.19041.0/NovaIsland.exe
```

To draw every state into `design-sheet.png` without opening the island:

```powershell
src/NovaIsland.App/bin/Release/net10.0-windows10.0.19041.0/NovaIsland.exe --render-previews preview
```

CI saves its screenshots to the `ci/screenshots` branch, in `latest/`.

Logs: `%LOCALAPPDATA%\NovaIsland\logs\nova.log`

## Architecture

| Path | Contents |
|---|---|
| `src/NovaIsland.Core` | No UI dependency: view models, island states and geometry, lyric and prayer logic, settings, blur, logger |
| `src/NovaIsland.App/Themes`, `Controls` | Glass design system |
| `src/NovaIsland.App/Animations`, `Views/IslandView` | Shape morphing and page transitions |
| `src/NovaIsland.App/Views` | One view per island state |
| `src/NovaIsland.App/Services`, `IslandWindow` | Windows integration |
| `tests` | Console unit tests and the UI smoke test |

## Technical decisions

- **Backdrop.** By default the glass blurs a copy of your *wallpaper file* (analysed only when it changes; the screen is never captured), so the island appears in screenshots. The optional **live** mode (Pengaturan > Kaca) blurs the windows behind instead.
- **Live backdrop.** The app copies the screen behind its window, blurs a small version and draws it under the glass: about 10 times a second while open, every 2 seconds when compact. For this the window is excluded from screen capture, so **the island does not appear in screenshots, recordings or screen sharing while live mode is on**. The pixels are never saved or sent. Turn it off in Pengaturan; the glass then stays translucent without blur.
- **Fixed-size transparent window.** Only the island inside it animates. Fully transparent areas pass clicks through.
- **Focus.** A mouse click never takes focus from your app. Only Ctrl+Alt+N makes the island focusable.
- **Timers** run only while something visible changes (clock, CPU, preview), plus the live blur above. A mouse hook exists only while a panel is open.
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
