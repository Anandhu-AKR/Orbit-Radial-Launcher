# Orbit engineering instructions

Orbit is a local-first Windows productivity app centered on a cursor-relative radial launcher. The solution targets `net10.0-windows` and uses C#, WPF and CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting and DI, SQLite, Windows DPAPI, and Win32/UI Automation. Windows Forms is used for the tray.

## Build and verify

Run from the solution root with the verified local SDK. Restore only if the existing assets are unavailable or stale.

```powershell
& 'B:\dotnet\dotnet.exe' build Orbit.sln -c Debug
& 'B:\dotnet\dotnet.exe' build Orbit.sln -c Release
& 'B:\dotnet\dotnet.exe' test Orbit.sln -c Release
```

Check Git status if metadata is present and preserve existing edits. Run focused regressions and test the newly built executable on Windows. Record automated results and manual checks separately. Use an isolated configuration and synthetic snippets for integration tests.

## Service boundaries

- Core owns models and contracts. Infrastructure owns the existing SQLite schema, repositories, presets, templates and protection. Never reset or replace the user database to debug a problem.
- Windows owns hotkey registration, native input, clipboard, foreground identity, context providers and window activation. Keep native handles and UIA/COM calls bounded and clean up on shutdown.
- Radial owns the WPF surface geometry and hit testing. App owns WPF composition, trigger routing, overlay sessions, dashboard, and tray. Keep visual and application responsibilities in their existing layers.
- Use the existing action registry and workflow engine. Preserve action and database compatibility and keep repairs small.

## Overlay and action correctness

- Use one lifecycle per overlay. For disposable windows, make dismissal idempotent before calling Close and treat Closed as terminal. Route deactivation, Escape, selection and shutdown consistently.
- Serialize opening across async capture and menu resolution using OverlayCoordinator. Retain the session through selected action completion. Cancel or reject stale work during closing and shutdown.
- Capture foreground HWND and process identity at trigger time. Resolve selection once, complete dismissal, and verify window identity and actual foreground before injecting input. Report failed activation and respect UIPI. Actions that operate independently need no forced focus restoration.
- Use the application-owned message-only HotkeyService. Dashboard Loaded can initialize views and must stay independent of native registrations.
- Keep all input behind WindowActivationService and KeyboardInputService. Pasting retains the written text because Windows does not acknowledge consumption. Keep clipboard access on the STA dispatcher.
- Match XAML command parameter types with generated commands, including initial null selections. Use Orbit.App.Tests for STA regressions and keep probes isolated from the live database and clipboard.

## Privacy and documentation

Run unelevated, avoid password-field capture, do not log snippet or selected text, and keep clipboard history opt-in. Never execute scripts during import. Validate actions and imports before execution and avoid hardcoded machine-specific targets.

Use [feature status](docs/FEATURE_MATRIX.md), [known issues](docs/KNOWN_ISSUES.md), [technical debt](docs/TECHNICAL_DEBT.md), and [verification](docs/RUNTIME_TEST_MATRIX.md) for current evidence. Update those records when behavior changes.
