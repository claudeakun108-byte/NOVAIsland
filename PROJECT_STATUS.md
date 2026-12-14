# Project status

Last updated: 2026-12-14

## Current state

| Item | State |
|---|---|
| Stage 1 implementation | On `feature/stage-1`, in review |
| Build on Windows (CI, .NET 10) | Passing |
| Unit tests | 14 of 14 passing |
| UI smoke test (CI) | Passing |
| Manual check on the target device | **Not done** |
| Stage 2 and later | Not started |

## Roles

- **Primary developer:** all implementation, from Stage 1 onward.

If an earlier local Stage 1 exists outside this repository, compare it with this branch before pushing it. Do not add a second solution or project layout.

## Verified by CI (Windows runner, one monitor, 100% scaling)

- The app starts and stays running, centred at the top of the work area
- Always-on-top, hidden from Alt+Tab, does not activate
- Click expands; clicks inside keep it open; outside click and **Tutup** collapse it
- A second launch exits and expands the first copy
- **Keluar** exits cleanly, with no errors in the log
- Idle CPU stayed below 1% of one core over 20 seconds

## Needs a manual check on the ASUS X409FJ

- [ ] Glass appearance: highlights, border, shadow, text clarity
- [ ] Expand and collapse feel smooth, including rapid open and close
- [ ] Hover feedback
- [ ] Clicks pass through the transparent area around the island
- [ ] Scaling at 125% and 150%
- [ ] Second monitor: move, unplug, different scaling
- [ ] Full-screen video or game: the island hides and returns
- [ ] Battery percentage, charger plug and unplug, network off and on
- [ ] Resume from sleep
- [ ] Turning off "Transparency effects" gives the solid fallback
- [ ] CPU and memory in Task Manager

## Known limitations

- No real desktop blur behind the glass
- No keyboard control
- The chosen monitor is not remembered after a restart
- The island can cover title bar or tab text of a maximized window
- The faint shadow around the island also receives clicks
- No tray icon and no start with Windows

## Files being edited

| File or area | Owner | Branch |
|---|---|---|
| Stage 1 | Primary developer | `feature/stage-1` |
