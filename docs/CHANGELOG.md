# Orbit changelog

## In development

- Added version-aware preset validation and transactional writes for menus, sectors and actions.
- Made SQLite schema initialization atomic and repeatable on legacy profiles.
- Added SQLite integration tests for migration, valid installation, invalid content and rollback.
- Added radial menu and preset editors, validated action editing, and workflow step editing, saved execution and cancellation.
- Added profile-safe database backups, sandbox startup, and a self-contained local preview. Completed Windows sandbox checks for dashboard, radial, preset, picker and close-to-tray.

## Phase 1 stability baseline

- Repaired radial close re-entry, overlay overlap, stale sessions, original-window capture and verified action targeting.
- Restored Quick Text picker registration and made native hotkeys independent of the dashboard.
- Added Windows STA and native regression coverage. See the [Phase 1 report](PHASE_1_STABILITY_REPORT.md).
