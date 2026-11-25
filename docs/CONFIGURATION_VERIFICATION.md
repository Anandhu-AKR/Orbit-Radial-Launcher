# Orbit configuration verification

24 November 2026. SDK 10.0.404. Test data and database profiles were isolated. Existing normal Orbit PID 11796 was identified as preview.3 and preserved.

The latest Windows x64 package is `B:\CUSTOM TOOLS\Orbit builds\Orbit-1.1.0-preview.7-win-x64-20261124-194522-925\Orbit.App.exe`. SHA-256 is `3B66C090359C9D7E52F0C39F5A17B71AA4F83E3DACF214D0AF7C9023FCA34060`.

## Reproduced and repaired

- The preview.3 radial window reported the generic unavailable-action toast for a deliberately empty sector. Increasing the menu from six sectors to eight, saving, opening it and selecting the eighth sector reproduced it. `RadialMenuWindow.xaml.cs` treated empty configuration as a failure, while `RadialMenuControl.xaml.cs` displayed a normal-looking sector. The overlay now shows the subdued unassigned state and takes no action. Missing references retain an actionable error.
- `RadialMenuViewModel.cs` previously copied IDs only from saved actions. `RadialMenuView.xaml` offered no routes to saved workflows, snippets or submenus. The editor now uses the shared catalog and can create typed actions inline. Replacement updates an automatic label and preserves a customized label.
- `RadialMenuRepository.cs` accepted saved submenu links without graph validation. Transaction-time checks reject cycles, missing references and multiple destinations. Tests confirm an invalid save leaves the previous menu intact.
- The shared action registry did not reject disabled definitions when invoked from radial or workflow. It now fails before dispatch. Saved workflow steps load reusable actions by ID at execution. Deletion checks include workflow references.
- The app previously seeded the menu and each action separately. The starter service writes menu, sectors and actions in a transaction, and uses fixed IDs on initial creation. The restore command explicitly creates a fresh default while preserving the older menu.
- The original shortcut text formatter could emit an unparseable placeholder for supported navigation keys. The editor now retains supported key names, records chords and distinguishes input from the global triggering chord.
- Website actions previously used only the Windows URL association. A saved website can now use a specific browser executable with its own launch arguments. The browser receives a validated HTTP or HTTPS URL.

## Build and automated evidence

Debug and Release solution builds had zero warnings and zero errors. Release tests increased from 79 to 83. All 83 passed, with zero failures or skips. The new tests exercise starter idempotency and preservation, invalid references and graph rollback, current saved-action resolution and disabled action gating, and the production catalog and DI. The existing STA editor test now checks the generated label, retention of a custom label and restored sector selection.

## Published Windows verification

Use the versioned executable from `scripts/Get-OrbitStatus.ps1` and the isolated `scripts/Test-OrbitPublished.ps1` harness. Tests operate actual dashboard controls through UI Automation and use native Windows hotkeys. On preview.7, `-VerifyWebsite`, `-VerifyAssignments`, `-VerifyNotepadLaunch -VerifyCustomShortcut` and the preview.3 upgrade run all exited successfully. The assignment harness reports its clipboard and existing Calculator skips separately.

| Scenario | Evidence |
|---|---|
| A · Protected Quick Text | Created synthetic multiline text, enabled DPAPI, assigned from the picker, saved and verified the assignment on restart. Exact Notepad paste skipped because the desktop clipboard contained existing data. |
| B · Calculator | The saved sector opened a Calculator window in preview.6, which the harness closed by verified HWND and PID. A visible Calculator window was already present on the final preview.7 run, so the launch case was skipped in that run. |
| C · Keyboard output | Created a Ctrl+A action inline. Native hotkey invocation from a controlled Notepad file selected the exact expected text and preserved foreground identity. |
| D · Website action | Created a website action inline, assigned it to a sector, and observed a dedicated Chrome profile request its exact synthetic loopback URL in preview.7. Standalone bookmark CRUD remains open. |
| E · Workflow | Created a one-step workflow and ran it from a saved radial sector. The packaged app reported one completed step. |
| F · Submenu | Saved submenu assignment, entered it and returned to the parent with Backspace. |
| G · Native hotkey | Saved a custom trigger and pressed it to launch a controlled Notepad window. Settings also rebound the built-in radial chord without restart. |
| H · Radial setting | Saved a sector count change and selected the new empty sector without a toast. |
| I · Restart | All six varied assignments and the expanded menu survived restart using the same synthetic profile. |
| J · Disable a referenced action | The action stayed referenced, the editor identified its disabled state, and radial selection displayed the disabled-action result without sending keys. |
| K · Fresh install | Fresh profile began with eight starter assignments. Calculator executed and the separate Quick Text and App Switcher overlay actions opened and dismissed. |
| L · Upgrade | A sandbox created and customized in published preview.3 retained its four-sector menu and first assignment when opened in preview.7. |
| M · Reassign without restart | Replaced the disabled action with Menu help, saved, and observed the new action's notification on the next radial invocation. |
| Application rule | Created a profile-specific Notepad rule through the Profiles editor. The native radial chord opened the configured menu from a controlled Notepad window. Deleting the rule restored the default on the next invocation. |

Preview.4 hit WPF `UCEERR_RENDERTHREADFAILURE` (0x88980406) once after Calculator opened. The event log identified the WPF render thread, with no underlying cause reported. The process can be started with `--software-rendering` for isolated diagnostics. [Microsoft WPF rendering guidance](https://learn.microsoft.com/en-us/troubleshoot/developer/dotnet/framework/general/wpf-render-thread-failures)

## Change and rollback locations

The source rollback is `B:\CUSTOM TOOLS\Orbit backups\Configuration-20261124-183034-876`. It contains 203 checksum-verified source, test and documentation files. It excludes the live database, personal snippets, generated builds and caches.

| Directory | Changed files |
|---|---|
| `src/Orbit.App` | `App.xaml`, `App.xaml.cs`, `GlobalUsings.cs` |
| `src/Orbit.App/ViewModels` | `ActionCatalog.cs`, `ActionsViewModel.cs`, `MainViewModel.cs`, `ProfilesViewModel.cs`, `QuickTextViewModel.cs`, `RadialMenuViewModel.cs`, `SettingsViewModel.cs`, `ShortcutsViewModel.cs`, `WorkflowsViewModel.cs` |
| `src/Orbit.App/Views` | `ActionPickerWindow.xaml`, `ActionPickerWindow.xaml.cs`, `ActionsView.xaml`, `ActionsView.xaml.cs`, `AppHotkeys.cs`, `MainWindow.xaml`, `OverlayCoordinator.cs`, `OverlayLauncher.cs`, `ProfilesView.xaml`, `QuickTextView.xaml`, `RadialMenuView.xaml`, `RadialMenuView.xaml.cs`, `RadialMenuWindow.xaml.cs`, `SettingsView.xaml`, `ShortcutRecording.cs`, `ShortcutsView.xaml`, `ShortcutsView.xaml.cs`, `WorkflowsView.xaml`, `WorkflowsView.xaml.cs` |
| `src/Orbit.Core/Models` | `ActionConfiguration.cs`, `HotkeyBinding.cs`, `OrbitAction.cs`, `RadialMenu.cs`, `ShortcutChord.cs`, `Workflow.cs` |
| `src/Orbit.Infrastructure` | `Database/DatabaseService.cs`, `Repositories/GenericRepositories.cs`, `Repositories/RadialMenuRepository.cs`, `Repositories/SnippetRepository.cs`, `Repositories/StarterMenuService.cs` |
| `src/Orbit.Actions` | `ActionRegistry/ActionExecutorRegistry.cs`, `Implementations/AdvancedActionExecutors.cs`, `Implementations/LaunchActionExecutor.cs` |
| `src/Orbit.Radial` and `src/Orbit.Workflows` | `Controls/RadialMenuControl.xaml.cs`, `Engine/WorkflowEngine.cs` |
| `src/Orbit.Windows` | `Processes/ProcessService.cs` |
| `tests/Orbit.App.Tests` | `AssignmentTests.cs`, `LibraryEditorTests.cs`, `RadialEditorTests.cs` |
| `scripts` | `Launch-Orbit.ps1`, `Test-OrbitPublished.ps1` |
| `docs` | `ACTION_ARCHITECTURE.md`, `CONFIGURATION_GUIDE.md`, `CONFIGURATION_VERIFICATION.md`, `DEVELOPMENT_PROGRESS.md`, `FEATURE_MATRIX.md`, `FUNCTIONAL_AUDIT.md`, `KNOWN_ISSUES.md`, `NEXT_TASKS.md`, `RUNTIME_TEST_MATRIX.md`, `SESSION_HANDOVER.md` |

Remaining scope includes exact external clipboard paste, title-specific and context provider coverage, tray-only and mixed-DPI checks, dedicated bookmark and file/folder management, per-menu hotkeys and the Applications dial extension.
