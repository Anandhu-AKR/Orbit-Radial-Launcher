# Orbit master development plan

Work from the WPF solution and current feature matrix. Keep the existing registry, overlay coordinator, hotkey service, context providers and SQLite repositories. Validate each phase with builds, focused tests, data-preservation checks and Windows interaction where available. Track the next concrete task in [development progress](DEVELOPMENT_PROGRESS.md).

| Phase | Work and exit evidence |
|---|---|
| 1. Stability | Idempotent WPF dismissal, verified foreground identity, safe input, picker DI, app-owned hotkeys, clipboard handling, Windows STA and native regressions. Phase 1 automated exit evidence exists. The integrated interactive pass remains open. |
| 2. Existing functionality | Validate migrations and transactions, then complete dashboard paths, radial menu CRUD and preview, action parameters and workflow editing. Every visible command should work or clearly indicate its current scope. |
| 3. Radial feature parity | Finish nested/menu hotkeys, app discovery and launcher, shortcut editing, Quick Text reuse, switcher, bookmarks, file/folder favorites, profiles and portable presets. Preserve current geometry and shortcuts. |
| 4. Context | Complete app rule matching, provider settings, immutable capture, text and URL actions, Explorer operations, optional browser integration and composition. Verify privacy and fallbacks on real Windows targets. |
| 5. Advanced tools | Extend workflows, Windows actions, workspaces, templates, opt-in clipboard, palette, gestures, configured integrations and local recent/favorite features. Route actions through shared execution. |
| 6. Product refinement | Improve discoverability, first-run, dashboard, radial interaction, authorized branding and accessibility. Measure cold/warm startup, latency, memory, handles and idle use before claiming changes. |
| 7. Release | Add validated local import/export, scrubbed diagnostics, reproducible Windows packaging and release documentation. Track installation and upgrade tests and explicit commercial/publishing gates. |

Complete independent implementation while hardware, the running instance, credentials or publication approvals block specific checks. Preserve live data and record release blockers. See [phase status](FEATURE_MATRIX.md) and [runtime evidence](RUNTIME_TEST_MATRIX.md).
