# Development roadmap

This is a proposed order of work based on the project brief. It is not based on a code review, and nothing here is marked as done. Revise it after the Stage 1 audit. It does not redefine what Stage 1 contains.

## Before further feature work

- [ ] Push the Stage 1 implementation
- [ ] Audit the code and record findings in PROJECT_STATUS.md
- [ ] Choose the glass rendering approach with a small prototype

## Priority A: core stability

- [ ] Window management
- [ ] Always-on-top behavior
- [ ] DPI scaling
- [ ] Multi-monitor support
- [ ] Application lifecycle
- [ ] Memory management

## Priority B: visual quality

- [ ] Liquid Glass rendering
- [ ] Rounded capsule geometry
- [ ] Smooth expansion and collapse
- [ ] Subtle reflections
- [ ] Clean typography
- [ ] Consistent visual hierarchy

## Priority C: performance

- [ ] Reduce unnecessary CPU usage
- [ ] Avoid unnecessary background polling
- [ ] Optimize rendering
- [ ] Prevent memory leaks
- [ ] Dispose resources properly

## Open technical question: glass effect

A freely shaped transparent WPF window and the Windows 11 system backdrops (Mica, Acrylic) do not combine easily. The options are a translucent capsule with gradients and highlights, without true desktop blur, or a system backdrop with limits on window shape. Test both on the target device before deciding.
