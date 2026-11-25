# Orbit technical debt

Updated after Phase 1. See the [stability report](PHASE_1_STABILITY_REPORT.md) for the repaired overlay and input defects.

## Remaining correctness work

- Persisted context detection flags and text-size policy now apply. UIA and Explorer are native calls with cooperative cancellation. If a provider stays blocked after its timeout, the coordinator declines fresh capture until the in-flight call returns. Verify root/element affinity, process exclusions, and real app compatibility.
- Native input is subject to Windows foreground timing and UIPI. Captured identity uses HWND, PID and thread ID. Same-thread handle reuse remains a limit, and there is no atomic Win32 operation combining foreground verification with SendInput.
- The dashboard radial preview initializes around DataContext assignment. Verify it refreshes after asynchronous menu load and edits. Expand validation for counts, radii, colors, indices and persisted submenu references. The viewer now rejects circular links on its current navigation path.
- Preset validation and atomic writes are implemented, and isolated SQLite tests cover migration and rollback. Broader production-profile upgrades and external preset portability still need validation.
- Context actions still use descriptors with their own delegates. Bring result reporting and cooperative cancellation closer to the registry where it improves consistency. A command or delegate already started can complete after a cancellation request.
- Workflow execution now handles delay cancellation and retains one step result per invocation. The advanced editor, end-to-end integration, and executable coverage for model-only action types remain incomplete.

## Verification and maintainability

- Finish the interactive matrix against the newly built executable. Add controlled clipboard/terminal test targets and physical mixed-DPI checks without using personal data.
- App switcher thumbnails, tray autostart, profile-specific routing and universal search are recorded at their current scope in the [feature matrix](FEATURE_MATRIX.md).
- Infrastructure still enables WPF and all projects inherit a Windows target. References are acyclic. Older completion reports include claims superseded by the current matrix.
- Measure startup, overlay latency, native resource counts, and repository volume before changing architecture. No timing or leak claim was made in Phase 1.
