# Project status

Last updated: 2026-12-14

## Current state

| Item | State |
|---|---|
| Stage 1 and 1A (UI redesign) | On `feature/stage-1`, in review (PR #1) |
| Build on Windows (CI, .NET 10) | Passing |
| Unit tests | 23 of 23 passing |
| UI smoke test (CI) | Passing |
| Manual check on the target device | **Not done** |
| 1B Music, 1C Prayer, 1D Integration | Not started; only labelled previews exist |

## Roles

- **Primary developer:** all implementation, from Stage 1 onward.

If an earlier local Stage 1 exists outside this repository, compare it with this branch before pushing it. Do not add a second solution or project layout.

## Verified by CI (Windows runner, one monitor, 100% scaling)

- Always-on-top, hidden from Alt+Tab, takes no focus on mouse use
- Opening, navigating between pages, closing by button and by outside click
- Ctrl+Alt+N opens and Esc closes
- A second launch expands the running copy; quitting exits cleanly with no logged errors
- A changed setting is saved; live blur starts and can be switched off
- Idle CPU: under 1% of a core without live blur, under 5% with it

## Needs a manual check on the ASUS X409FJ

- [ ] Live blur: looks right, follows moving content, no flicker or lag
- [ ] CPU and memory with live blur, compact and open
- [ ] Morph animations, including rapid switching (CI has no hardware rendering to judge this)
- [ ] Hover, and clicks passing through the transparent area
- [ ] Tab and arrow keys inside panels
- [ ] Scaling at 125% and 150%
- [ ] Second monitor: move, unplug, different scaling
- [ ] Full-screen video or game: the island hides and returns
- [ ] Charger and network notices
- [ ] Resume from sleep
- [ ] Turning off "Transparency effects" gives the solid fallback

## Known limitations

- Music, lyrics and prayer pages are previews with sample data
- With live blur on, the island is missing from screenshots and screen sharing
- The chosen monitor is not remembered after a restart
- The island can cover title bar or tab text of a maximized window
- The faint shadow around the island also receives clicks
- No tray icon and no start with Windows

## Files being edited

| File or area | Owner | Branch |
|---|---|---|
| Stage 1 | Primary developer | `feature/stage-1` |

## Stage 1A.2 — Adaptive Liquid Glass (branch feature/stage-1)

Done and verified on CI (windows-latest): build 0 warnings/errors, 30/30 unit tests, smoke test incl. adaptive colour following a changed wallpaper (orange then green), preset/position/reduced-motion saved and kept after restart, reset, live backdrop on/off, previews render.

- Compact: thinner pill (idle shows only logo + time; Wi-Fi/battery only when relevant); music state with artwork, title and equalizer bars; prayer state (sample); hover and press scale.
- Expanded: shared header, close and 5-item navigation with sliding indicator; pages Beranda, Musik, Salat, Sistem, Setelan.
- Music: large artwork, colour taken from artwork for tint, glow, progress and play button; lyrics view with active line and click-to-seek. Content is still labelled sample data (real media: stage 1B).
- Theme engine (Core: Rgb, PaletteExtractor, ThemeBuilder; App: ThemeEngine, Wallpaper), motion profile with reduced motion.

Not verified on a real device: animation smoothness, hover feel, multi-monitor, 125/150% scaling, fullscreen hide, sleep/resume, live-backdrop appearance, Windows light theme (not supported yet; dark glass only).
