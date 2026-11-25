# Orbit development report

This report covers the latest verified development checkpoint. Orbit remains a local-first WPF productivity app with SQLite, Windows DPAPI, a native message-only hotkey host, disposable overlay sessions and one action registry shared with workflows. The complete seven-phase mission remains open.

## Delivered

- Verified the Phase 1 stability baseline and preserved its regression suite.
- Made SQLite schema initialization atomic and idempotent. Added consistent SQLite backups in the active profile and tested migration without discarding existing rows.
- Implemented validated atomic preset installation, a built-in library with parameter preview and explicit installation, and disabled legacy media sectors where no executor exists.
- Completed saved radial menu selection, creation, duplication, confirmed deletion, rename, default selection, draft sector counts, reorder, icon/color and action assignment. Menu deletion clears submenu and rule references in the same transaction.
- Added action type and parameter editing with validated URL/path/shortcut/wait inputs and reference-aware deletion.
- Added workflow name and step editing, saved execution, cancellation, duplicate/delete, step results and controls for order, timing and continuation. Execution logs omit raw action failure details.
- Connected context detection preferences and the text and timeout caps. Labeled incomplete clipboard history and settings controls. Added an isolated sandbox launcher for Windows verification.
- Retained the existing modular architecture. No data was read from or written to the live profile.

## Verification

Debug and Release passed with zero warnings and errors. Tests increased from 31 at onboarding, to 60 after Phase 1, to 76 in this checkpoint. Windows sandbox smoke tests and remaining unverified interaction cases are detailed in the [runtime matrix](RUNTIME_TEST_MATRIX.md). Cold/warm startup, idle and latency measurements remain open.

## Local delivery and rollback

The initial Phase 1 rollback copy is `B:\CUSTOM TOOLS\Orbit backups\Phase1-20261124-152026-063`. The current roadmap rollback copy is `B:\CUSTOM TOOLS\Orbit backups\Roadmap-20261124-154615-609`, containing 186 checksum-verified files. No Git metadata was available.

The local self-contained preview is `B:\CUSTOM TOOLS\Orbit builds\Preview-win-x64-20261124-160609-385`. Its bundled x64 runtime, WPF, SQLite and branding assets were verified. The resumed sandbox test verified package startup, preset preview, saved workflow execution and graceful Settings exit. Treat it as an unsigned development preview, and follow the [installation guide](INSTALLATION_GUIDE.md) to run it in isolation.

## Remaining product work

Continue with hierarchy editing and cycle validation, menu hotkeys, installed-app discovery, profiles and portable presets. Then advance native context, visual workflow extensions, workspaces, palette, accessibility, performance and signed packaging in dependency order. Keep marketplace, subscriptions, cloud sync and external publishing optional and separate. See the [handover](SESSION_HANDOVER.md) and [release readiness](RELEASE_READINESS.md).
