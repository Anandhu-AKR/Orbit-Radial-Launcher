# Orbit development progress

## 24 November 2026 · configuration and assignment

The configuration checkpoint introduces a shared action picker, inline radial action creation, transactional submenu validation, protected snippet references, workflow action references and process-targeted keyboard actions. Fresh profiles get an eight-sector starter. The restore command creates a separate starter default for the current profile. Preview.7 built cleanly in Debug and Release and passed all 83 Release tests. See [configuration verification](CONFIGURATION_VERIFICATION.md) and [the configuration guide](CONFIGURATION_GUIDE.md).

## 24 November 2026 · functional recovery

Recovery preview.3 supersedes the earlier development checkpoint below. The package passed configured native hotkey launch, radial launch, switcher foreground transfer, restart persistence and clean exit. The suite passed 79 tests. See [recovery progress](FUNCTIONAL_RECOVERY_PROGRESS.md), [functional audit](FUNCTIONAL_AUDIT.md) and [runtime evidence](END_TO_END_VERIFICATION.md).

## 24 November 2026 · earlier checkpoint

- Current phase is Phase 2. This checkpoint adds transactional SQLite migrations, consistent active-profile backup, validated atomic preset installation, saved radial menu editing, a typed action editor, and workflow editing, execution and cancellation.
- Context provider switches, text length and wait limits now govern capture. Clipboard history and other pending preferences are labeled. The sandbox uses a separate instance and synthetic SQLite data.
- Debug and Release passed with zero errors and warnings. The Release suite passed 76 tests with no failures or skips. DPAPI tests passed after removing the redundant ProtectedData package reference.
- An earlier live Windows sandbox run verified dashboard startup, creating a menu, previewing and installing a preset, radial outside-click dismissal, Quick Text opening and close-to-tray. The resumed packaged smoke test verified startup, preset preview, saving and running a one-step Wait workflow, and graceful Settings exit.
- The unsigned self-contained x64 preview is `B:\CUSTOM TOOLS\Orbit builds\Preview-win-x64-20261124-160609-385\Orbit.App.exe`. SHA-256 of the executable is `62ADC118E3A2964638814A02675923DE4237BE336F6DA1CB32B2484DE5977907`. Bundled runtime, WPF, SQLite and branding assets were verified on disk. Redirecting the publish-only NuGet cache to B resolved the C-drive space failure.
- The rollback copy contains 186 checksum-verified files at `B:\CUSTOM TOOLS\Orbit backups\Roadmap-20261124-154615-609`. No live database was opened or migrated by these tests.
- Modified areas include App composition and dashboard view models/views, Core action definitions and shortcut parser, Infrastructure repositories and SQLite services, WorkflowEngine, ContextCoordinator, radial control, tests and project documentation.
- Next exact development task is to add transactional cycle validation and a submenu assignment field to the existing radial menu editor. Keep external paste, real mixed DPI, normal-profile upgrade and performance gates open.
