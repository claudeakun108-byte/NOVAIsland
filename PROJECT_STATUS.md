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

## Stage 1A.3 — Poni-style minimalist glass + background customisation

Verified on CI: build 0 errors, 32/32 unit tests, smoke test (adaptive wallpaper, preset/accent/position saved, restart persistence, reset, custom image loaded, broken image falls back, live backdrop on/off, previews render).

- Lighter glass: the background picture stays visible; an automatic scrim keeps white text readable on bright pictures (unit-tested contrast >= 4.0 on every preset and brightness).
- Compact: idle pill = logo, time, chevron; music pill = artwork, title, artist, prev/play/next, equalizer.
- Expanded: header with NOVA, navigation (Beranda, Musik, Salat, Sistem, Setelan) and close; smaller panels.
- Background sources: Windows wallpaper, own image (JPG/PNG/WEBP if the codec exists; preview before Apply; unreadable file falls back to wallpaper), solid colour, presets Dark/Light/Aurora/Sunset/Ocean/Rose (drawn scenes), live window blur. Blur, glass transparency, overlay, accent (auto or colour) and reset in "Latar & Tema".
- Images decoded once at 480 px and cached (wallpaper, chosen image, scenes), re-read only when the file changes.

Not done / unverified: dark-text mode for light backgrounds (Light preset still uses white text with a stronger scrim), WEBP depends on the Windows codec, file picker not driven by the automated test (image set through settings file instead), real-device smoothness and DPI.

## Tahap 1A.4 — Bagian A: integrasi bezel atas (posisi dinamis)

- Posisi baru: **Menyatu** (default, menempel ke tepi atas layar, sudut atas rata), Tengah, Kiri, Kanan, Kustom (geser horizontal).
- "Jarak dari atas" 0–48 px (logis, ikut DPI) dan "Geser horizontal" (khusus Kustom) disimpan di pengaturan.
- Posisi dihitung dari area kerja monitor + DPI per monitor, dibatasi agar tidak keluar layar; dihitung ulang setelah tidur/bangun, perubahan resolusi/skala, dan pindah monitor.
- Diuji: unit test Core (36), smoke test CI (posisi tepi atas, offset vertikal, offset horizontal). Belum diuji di perangkat nyata: multi-monitor, skala 125/150%, tidur/bangun.
- Bagian B (deteksi musik otomatis + lirik) belum dikerjakan.
