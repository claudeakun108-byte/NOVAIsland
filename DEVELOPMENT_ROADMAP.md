# Development roadmap

Stages are completed one at a time. A box is ticked only when there is evidence for it.

## Stages

| Stage | Scope | State |
|---|---|---|
| 1 | Core island and Liquid Glass foundation | Implemented; awaiting manual check |
| 2 | Music island | Not started |
| 3 | Windows notifications | Not started |
| 4 | System monitor | Not started |
| 5 | Quick controls | Not started |
| 6 | Customization | Not started |
| 7 | Performance optimization and quality assurance | Not started |
| 8 | Installer and release | Not started |

## Stage 1 acceptance

- [x] WPF project builds without warnings or errors (CI)
- [x] MVVM structure
- [x] Island is shown, expands and collapses (smoke test)
- [x] Window does not take focus or appear in Alt+Tab (smoke test)
- [x] Documentation updated
- [ ] Glass appearance and fallback checked by eye
- [ ] Animations checked by eye
- [ ] Multi-monitor, DPI and full-screen behaviour checked on the target device
- [ ] Pull request reviewed and merged

## Ongoing quality priorities

1. **Core stability:** window management, DPI, multiple monitors, lifecycle, memory.
2. **Visual quality:** glass rendering, capsule geometry, motion, typography.
3. **Performance:** low idle CPU, no polling, proper disposal.

## Decided: glass effect

Stage 1 uses a translucent gradient surface without desktop blur. Revisit only if a prototype with real blur is stable on the target device.
