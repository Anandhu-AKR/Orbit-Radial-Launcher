# Orbit runtime and automated verification

The Glass preview and its Windows verification are recorded in [Orbit Glass preview](ORBIT_GLASS_PREVIEW.md).

Preview 4 passed 95 tests in each configuration. The published Windows sandbox verified picking and pinning a folder and drive root, resolving both on the outer ring and launching the isolated test folder in File Explorer.

Current configuration and assignment results are in [configuration verification](CONFIGURATION_VERIFICATION.md). The following Phase 1 and subsequent checkpoint results are historical.

Updated 24 November 2026 with SDK 10.0.404. The checkout has seven production and four test projects.

| Build or suite | Result |
|---|---|
| Debug solution build | Passed, zero errors, one NU1510 warning for ProtectedData. |
| Release solution build | Passed, zero errors, one NU1510 warning for ProtectedData. |
| Release solution test | 60 passed, 0 failed, 0 skipped. Core 27, Infrastructure 3, Workflows 1, App 29. |
| Onboarding comparison | 31 passed before Phase 1. The existing tests still pass. |

Final solution commands used `--no-restore -m:1 -nodeReuse:false`. The final Release test also used `--no-build`.

| Scenario | Evidence |
|---|---|
| Original crash, Escape while opening, cancel/retry close, duplicate selection, stale context, rapid competing requests and canceled opening | PASS in automated WPF STA tests. The close test injects WPF Deactivated during actual Closing. |
| 50 radial open/close cycles | PASS with 50 fresh WPF HWND sessions offscreen, one close each. |
| Typed sector-count XAML and initial null Quick Text selection | PASS in STA. Actual XAML loaded the Int32 values and generated CanExecute accepted them. |
| Quick Text transient DI, snippet load/search and protected copy | PASS in WPF STA using production registration and synthetic DPAPI data with a test repository and clipboard. |
| Native global hotkey register, conflict, kill switch, cleanup independent of dashboard | PASS through real Win32 on message-only HWNDs using an isolated hotkey. |
| Cursor/work-area placement | PASS in STA on the available monitor using the actual window rectangle. Coordinate tests cover assumed mixed pixel sizes, negative origins, edges and oversized menus. Physical mixed-DPI verification remains open. |
| Foreground drift, HWND identity, termination, reused identity, cancellation, activation failure and mismatch | PASS with deterministic native fakes. Input is never sent on rejection. Real Windows activation and UIPI still need controlled tests. |
| Balanced sends, partial sends, held modifiers, clipboard contention and newer value detection | PASS with native and clipboard fakes. No real text was typed or written to the desktop clipboard by these tests. |
| Interactive startup, dashboard loading, tray, hotkeys with hidden dashboard, close-to-tray and Exit | NOT RUN against a new full process. The previous published process held the production mutex and stayed in place. |
| Physical triggers, outside click, nested menu navigation, real app launch, URL action and workflow execution | NOT RUN end to end. |
| Live Notepad paste, real shortcut input, actual foreground denial, Notepad/browser/Explorer context and switcher selection | NOT RUN end to end. |
| Historical DB migrations, data persistence across restart, and mixed-DPI monitor hardware | NOT RUN. No live repository or user data was used in the tests. |

## Phase 2 checkpoint

- Debug and Release passed with zero warnings and errors. The Release suite passed 76 tests (Core 27, Infrastructure 11, Workflows 4, App 34).
- A live Windows sandbox ran with a separate SQLite profile. Dashboard startup, menu creation, preset preview and installation, radial open/outside-click dismissal, Quick Text opening and dashboard close-to-tray passed.
- The packaged 1.1.0-preview.1 executable opened its sandbox dashboard. The Workflows page saved and ran a 250 ms Wait step and reported one completed step with zero unsuccessful. The built-in preset preview loaded. Settings > Exit Orbit was used and the launched process was confirmed gone. Live external paste, native focus delivery, physical mixed DPI and normal-profile upgrade remain NOT RUN.

## Functional recovery checkpoint

- Debug and Release passed without warnings/errors. Release suite passed 79 tests, including a 100-session real WPF overlay regression and three new hotkey tests.
- Published preview.3 verified native overlays, radial Notepad launch, live Settings rebinding, configured Notepad shortcut launch, actual switcher foreground transfer, saved workflow execution after restart, and clean exit.
- Exact external paste was not run because the Windows clipboard already contained data. Dedicated production-mode migration, tray-only activation and native context cases remain open.

See the [end-to-end evidence](END_TO_END_VERIFICATION.md), [Phase 1 report](PHASE_1_STABILITY_REPORT.md), and [recovery progress](FUNCTIONAL_RECOVERY_PROGRESS.md).
