# Orbit Phase 1 stability report

Completed 24 November 2026 on Windows with .NET SDK 10.0.404. The source checkout has no Git metadata. The checksum-verified rollback copy contains 170 files at `B:\CUSTOM TOOLS\Orbit backups\Phase1-20261124-152026-063`. Generated output, caches and databases were excluded. The running Orbit instance in `publish` and its live SQLite database were left in place.

## Confirmed defects repaired

| Defect and original cause | Repair and source |
|---|---|
| Radial close re-entry at the old RadialMenuWindow constructor line 28. Deactivated called Close while WPF was already closing. Quick Text had the same callback. | Disposable windows share a dispatcher-owned close guard. The guard is set before Close and during framework Closing, is restored on canceled Closing, and is terminal after Closed. Escape, hub, deactivation, selection and shutdown use this path. [OverlayWindow](../src/Orbit.App/Views/OverlayWindow.cs#L19) |
| Repeated triggers could overlap asynchronous lookup and create duplicate windows. Unfinished selection or submenu callbacks could outlive their view. | One session is reserved before capture. The first trigger owns the session through opening, window dismissal and action completion. Competing activations are ignored during that time. Escape cancels an opening overlay, shutdown cancels and awaits bounded cleanup, and selections are serialized. Submenu navigation rejects links to itself or an ancestor. [OverlayCoordinator](../src/Orbit.App/Views/OverlayCoordinator.cs#L32) [RadialMenuWindow](../src/Orbit.App/Views/RadialMenuWindow.xaml.cs#L139) |
| ContextCoordinator ignored the supplied HWND, re-read foreground after settings, and could act on expired or mismatched context. UIA could continue after a failed password-property check. | Capture HWND, PID and thread ID at invocation. Context providers use that identity, context carries the session ID and timestamps, and foreground drift drops context to normal menu resolution. The coordinator bounds waits and keeps at most one provider in flight. Password-property failure denies context. Context action execution checks session, age, sensitivity and target validity. [ContextCoordinator](../src/Orbit.Windows/Context/ContextCoordinator.cs#L49) [UIA provider](../src/Orbit.Windows/Context/UIAutomationTextContextProvider.cs#L62) |
| Keyboard shortcuts and paste sent to whichever app was foreground. Partial SendInput was treated as success. Window-state actions re-read current foreground. Explicit focus actions could report success on denied activation. | Targeted executors receive the original identity through the existing registry and workflow engine. Explicit targets use captured identity. Input requires target activation and an immediate foreground recheck. Held modifiers and Orbit hotkey collisions block input. Partial sends return failure and release accepted synthetic key-downs where possible. [ActionExecutorRegistry](../src/Orbit.Actions/ActionRegistry/ActionExecutorRegistry.cs#L25) [WindowActivationService](../src/Orbit.Windows/Windows/WindowActivationService.cs#L16) [KeyboardInputService](../src/Orbit.Windows/Windows/KeyboardInputService.cs#L15) |
| The Quick Text picker was missing from DI. Duplicate snippet execution paths used unverified paste and unconditional delayed clipboard restoration. | Register picker as transient. Dashboard and picker share protected snippet decoding, template resolution and insertion. Paste revalidates the destination, retries transient clipboard contention before sending, and checks the sequence/value for a newer write. Successful paste leaves the prepared text available. Dashboards have no external target, so the dashboard Paste command directs users to the picker in the destination app or to Copy. [App composition](../src/Orbit.App/App.xaml.cs#L89) [SnippetInsertionService](../src/Orbit.App/ViewModels/SnippetInsertionService.cs#L13) [ClipboardService](../src/Orbit.Windows/Clipboard/ClipboardService.cs#L50) |
| Native hotkeys belonged to dashboard Loaded. Tray-only startup missed them and the kill switch discarded bindings. Dashboard Closing canceled through an async settings callback. | The existing service owns one message-only HWND. Startup applies persisted state and settings, registers configured bindings, reports conflicts with native errors and reconciles registrations after disable/re-enable. Dashboard close-to-tray is synchronous. Exit cancels overlays, unregisters hotkeys and disposes tray/native resources. [AppHotkeys](../src/Orbit.App/Views/AppHotkeys.cs#L13) [HotkeyService](../src/Orbit.Windows/Hotkeys/HotkeyService.cs#L27) [MainWindow](../src/Orbit.App/Views/MainWindow.xaml.cs#L39) |
| Radial placement divided global virtual-screen coordinates by the selected monitor scale and could invert clamping bounds for an oversized menu. | Placement uses native screen coordinates and monitor work area throughout. Post-layout placement uses the actual HWND dimensions. Oversized axes anchor to the work-area origin. [RadialMenuService](../src/Orbit.Radial/Services/RadialMenuService.cs#L60) |
| Workflow cancellation during delay could become a failure and duplicate a continued step result. | Handle token cancellation before general errors and append each result once. [WorkflowEngine](../src/Orbit.Workflows/Engine/WorkflowEngine.cs#L76) |

The typed sector-count XAML from onboarding was preserved and is covered by a permanent regression. Quick Text’s initial null selection is covered, and the action dashboard command now tolerates an initial null item. The previous global dispatcher handler that marked unexpected exceptions handled was removed.

## Verification

The baseline was 31 tests across three projects. The current Release suite passed **60 tests**, with no failures or skips, including 29 cases in Orbit.App.Tests. The new cases cover actual WPF close re-entry, canceled close, duplicate selection, opening conflicts, Escape cancellation, stale context, 50 fresh window cycles, typed XAML, actual picker composition and search, DPAPI-backed synthetic copy, native message-only hotkey registration and conflicts, physical placement, and mocked target and clipboard failures. See the [runtime test matrix](RUNTIME_TEST_MATRIX.md) for evidence types.

Debug and Release solution builds both succeeded with zero errors and one pre-existing NU1510 warning for ProtectedData. The final commands used `-m:1 -nodeReuse:false` after a parallel MSBuild worker process exited with MSB4166. The SDK and package configuration were kept in place.

## Limits and deferred work

- Full interactive startup, tray use, real default hotkey presses, target activation, Notepad paste and end-to-end workflow use on the new executable remain unverified. Windows reported the production single-instance mutex held by the existing published Orbit process. Tests used an STA dispatcher, offscreen windows, fakes for input and clipboard, and no live SQLite access.
- One monitor was available. Native placement passed on that monitor. Mixed DPI and negative layouts were tested through coordinate cases and still need physical multi-monitor verification.
- SendInput cannot make foreground verification and input injection atomic. Orbit verifies immediately before sending and reports failure if the observed identity or foreground changes. Same-thread, same-PID HWND reuse cannot be distinguished by the captured tuple. An external command already started before cancellation may continue under Windows.
- Clipboard paste keeps the prepared text available because the target does not acknowledge consumption. There is no automatic clipboard restore. Copy or Paste remains selectable by insertion mode on each snippet.
- Preset install still lacks whole-payload validation and atomicity. Native UIA and Explorer compatibility, several context settings, DWM previews, and unimplemented editor and action types remain in the feature matrix. Application shortcut configuration still lacks a separate explicit app field for SendKeyboardShortcut. It uses the original target.
- The next phase should first run the controlled interactive acceptance pass after the running instance can be restarted, then finish the existing preset and context integrations.

## File inventory

| Path | Change |
|---|---|
| `AGENTS.md` | Updated |
| `docs/ARCHITECTURE.md` | Updated |
| `docs/FEATURE_MATRIX.md` | Updated |
| `docs/IMPLEMENTATION_STATUS.md` | Updated |
| `docs/KNOWN_ISSUES.md` | Updated |
| `docs/NEXT_TASKS.md` | Updated |
| `docs/PHASE_1_STABILITY_REPORT.md` | Added |
| `docs/PROJECT_CONTEXT.md` | Updated |
| `docs/RUNTIME_TEST_MATRIX.md` | Updated |
| `docs/TECHNICAL_DEBT.md` | Updated |
| `Orbit.sln` | Updated |
| `src/Orbit.Actions/ActionRegistry/ActionExecutorRegistry.cs` | Updated |
| `src/Orbit.Actions/Implementations/AdvancedActionExecutors.cs` | Updated |
| `src/Orbit.Actions/Implementations/WindowActionExecutors.cs` | Updated |
| `src/Orbit.App/App.xaml.cs` | Updated |
| `src/Orbit.App/AssemblyInfo.cs` | Added |
| `src/Orbit.App/ViewModels/ActionsViewModel.cs` | Updated |
| `src/Orbit.App/ViewModels/MainViewModel.cs` | Updated |
| `src/Orbit.App/ViewModels/NotificationService.cs` | Updated |
| `src/Orbit.App/ViewModels/QuickTextViewModel.cs` | Updated |
| `src/Orbit.App/ViewModels/SettingsViewModel.cs` | Updated |
| `src/Orbit.App/ViewModels/SnippetInsertionService.cs` | Added |
| `src/Orbit.App/Views/AppHotkeys.cs` | Added |
| `src/Orbit.App/Views/MainWindow.xaml.cs` | Updated |
| `src/Orbit.App/Views/OverlayCoordinator.cs` | Added |
| `src/Orbit.App/Views/OverlayLauncher.cs` | Added |
| `src/Orbit.App/Views/OverlayWindow.cs` | Added |
| `src/Orbit.App/Views/QuickTextPickerWindow.xaml` | Updated |
| `src/Orbit.App/Views/QuickTextPickerWindow.xaml.cs` | Updated |
| `src/Orbit.App/Views/RadialMenuWindow.xaml` | Updated |
| `src/Orbit.App/Views/RadialMenuWindow.xaml.cs` | Updated |
| `src/Orbit.App/Views/WindowSwitcherWindow.xaml` | Updated |
| `src/Orbit.App/Views/WindowSwitcherWindow.xaml.cs` | Updated |
| `src/Orbit.Core/Interfaces/IActionExecutor.cs` | Updated |
| `src/Orbit.Core/Interfaces/IClipboardService.cs` | Updated |
| `src/Orbit.Core/Interfaces/IContextCoordinator.cs` | Updated |
| `src/Orbit.Core/Interfaces/ITemplateEngine.cs` | Updated |
| `src/Orbit.Core/Models/ContextSnapshot.cs` | Updated |
| `src/Orbit.Core/Models/WindowItem.cs` | Updated |
| `src/Orbit.Core/Models/WindowTarget.cs` | Added |
| `src/Orbit.Infrastructure/Serialization/TemplateEngine.cs` | Updated |
| `src/Orbit.Radial/Services/RadialMenuService.cs` | Updated |
| `src/Orbit.Windows/Clipboard/ClipboardService.cs` | Updated |
| `src/Orbit.Windows/Context/ContextCoordinator.cs` | Updated |
| `src/Orbit.Windows/Context/ForegroundCaptureService.cs` | Updated |
| `src/Orbit.Windows/Context/UIAutomationTextContextProvider.cs` | Updated |
| `src/Orbit.Windows/Hotkeys/HotkeyService.cs` | Updated |
| `src/Orbit.Windows/Native/NativeMethods.cs` | Updated |
| `src/Orbit.Windows/Processes/ProcessService.cs` | Updated |
| `src/Orbit.Windows/SystemActions/WindowManager.cs` | Updated |
| `src/Orbit.Windows/Windows/KeyboardInputService.cs` | Added |
| `src/Orbit.Windows/Windows/WindowActivationService.cs` | Updated |
| `src/Orbit.Windows/Windows/WindowEnumerationService.cs` | Updated |
| `src/Orbit.Windows/Windows/WindowPlatform.cs` | Added |
| `src/Orbit.Workflows/Engine/WorkflowEngine.cs` | Updated |
| `tests/Orbit.App.Tests/AssemblyInfo.cs` | Added |
| `tests/Orbit.App.Tests/Orbit.App.Tests.csproj` | Added |
| `tests/Orbit.App.Tests/OverlaySessionTests.cs` | Added |
| `tests/Orbit.App.Tests/RadialLifecycleTests.cs` | Added |
| `tests/Orbit.App.Tests/TargetingTests.cs` | Added |
| `tests/Orbit.App.Tests/WindowsIntegrationTests.cs` | Added |
