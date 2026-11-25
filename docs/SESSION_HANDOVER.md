# Orbit session handover

Start with [Orbit Glass preview](ORBIT_GLASS_PREVIEW.md) for the latest version, hardware evidence and remaining acceptance work.

## Latest configuration checkpoint

Read [configuration verification](CONFIGURATION_VERIFICATION.md), [action architecture](ACTION_ARCHITECTURE.md) and [configuration guide](CONFIGURATION_GUIDE.md). Use `scripts/Get-OrbitStatus.ps1` to identify the current package and any older running instance. Use `scripts/Test-OrbitPublished.ps1 -VerifyAssignments` for the isolated configuration pass.

The source rollback is `B:\CUSTOM TOOLS\Orbit backups\Configuration-20261124-183034-876` with 203 checksum-verified files. The user's existing normal preview.3 process was left running and its profile untouched. Before shipping, finish the exact external Quick Text paste acceptance, remaining native profile/context checks and desktop coverage. Once those gates close, continue the Applications dial extension with the action catalog and overlay coordinator already in place.

Workspace is `B:\CUSTOM TOOLS\Orbit`. SDK is `B:\dotnet\dotnet.exe` version 10.0.404. There is no Git metadata. Use the [development progress](DEVELOPMENT_PROGRESS.md), [master plan](MASTER_DEVELOPMENT_PLAN.md), and [feature matrix](FEATURE_MATRIX.md) before editing. Phase 1 repaired the original P0 crash and unverified input paths, with 60 tests. Phase 2 now has 76 passing tests, Debug/Release builds without warnings and errors, and the current features in the [development report](FINAL_DEVELOPMENT_REPORT.md).

## Resume from here

1. Latest recovery package is 1.1.0-preview.3. Use scripts/Get-OrbitStatus.ps1 to identify it and see any stale process. Preview.1 sandbox PID 21236 was present and preserved. The live profile was untouched.
2. Packaged smoke tests passed for native overlays, Notepad via radial and a saved shortcut, Settings hotkey editing, actual switcher foreground transfer, workflow persistence after restart and clean exit. Read END_TO_END_VERIFICATION.md. The successful suite is now 79 tests.
3. First verify exact multiline Unicode Quick Text paste in an isolated session with an empty clipboard. Clipboard data was present on this desktop, so preserve it. Continue with submenu assignment in the radial editor. Validate direct and indirect cycles against existing persisted menus within the SQLite save transaction, preserve action/workflow assignments, and add repository and STA regressions. Then handle per-menu hotkeys and app discovery.
4. Record further feature work and final runtime status after each gate. Keep the existing [Phase 1 report](PHASE_1_STABILITY_REPORT.md) as historical evidence.

The workspace backup is `B:\CUSTOM TOOLS\Orbit backups\Roadmap-20261124-154615-609`. The system drive was low on space during self-contained publish. The retry used a process-scoped NuGet cache under `B:\CUSTOM TOOLS\Orbit builds\.nuget`. Do not delete user caches or the live database to recover space.
