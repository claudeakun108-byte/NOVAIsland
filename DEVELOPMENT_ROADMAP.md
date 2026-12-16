# Development roadmap

Stages are completed one at a time. A box is ticked only when there is evidence for it.

## Stages

| Stage | Scope | State |
|---|---|---|
| 1 | Core island and Liquid Glass foundation | Implemented; awaiting manual check |
| 1A | UI/UX redesign | Implemented; awaiting manual check |
| 1B | Music island and lyrics | Not started |
| 1C | Prayer island | Not started |
| 1D | Integration and QA | Not started |
| 2 | Music island | Now stage 1B |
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

Stage 1A draws a blurred copy of the screen under translucent glass, with a setting to turn it off. Revisit if it costs too much or looks wrong on the target device.

## Open for stage 1B and 1C

- Lyrics need a source whose terms allow this use. None is chosen yet.
- Prayer times need a documented calculation method, checked against an official Indonesian schedule before release.
