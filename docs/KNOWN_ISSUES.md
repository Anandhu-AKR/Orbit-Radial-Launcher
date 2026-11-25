# Orbit known issues

## Current configuration limits

- Exact multiline Notepad paste still needs a controlled Windows run with an empty clipboard. The packaged run created and assigned a synthetic DPAPI-protected snippet and preserved the populated desktop clipboard.
- The packaged process rule and default fallback passed with controlled Notepad. Title-specific rule coverage, the full native context matrix and mixed-DPI hardware remain open.
- Application discovery, recents and the eight-slot Applications pin ring are available in Orbit Glass. Per-menu shortcuts and workspace editing remain open. A folder or drive pin is unavailable while its location is disconnected or moved. Saved bookmark and file/folder references can be assigned. The website action supports a configured browser. Standalone bookmark and favorite management remains incomplete.
- The preview.4 sandbox hit a WPF render-thread failure once during the Calculator run. Orbit accepts `--software-rendering` as a process-only diagnostic option. The stack identifies a WPF render failure and does not identify an underlying system cause. The acceptance report distinguishes observed runs. [Microsoft rendering guidance](https://learn.microsoft.com/en-us/troubleshoot/developer/dotnet/framework/general/wpf-render-thread-failures)

The historical issue list follows.

Updated after Phase 1 on 24 November 2026. Repaired crash, target drift, picker registration, and hotkey lifetime findings are recorded in the [stability report](PHASE_1_STABILITY_REPORT.md).

| Priority | Issue and evidence | Next step |
|---|---|---|
| P2 | **External preset exchange is incomplete.** Local installed presets are validated and written atomically. Import/export and compatibility beyond supported stored formats remain open. [PresetService](../src/Orbit.Infrastructure/Presets/PresetService.cs) | Add versioned external exchange with explicit permissions disclosure. |
| P1 | **Context settings and native compatibility.** Providers still have varying UIA and Explorer coverage. Detection flags and text limits now apply, while native provider compatibility remains unverified. The wait is bounded, while a blocked native call can temporarily prevent another capture. [ContextCoordinator](../src/Orbit.Windows/Context/ContextCoordinator.cs#L49) | Wire existing settings, verify accessibility and Explorer cases on controlled targets, and measure native stalls. |
| P1 | **Target and delivery limits.** Windows foreground activation and UIPI can block input. A partial send can already have delivered a key-down. HWND reuse within the same PID/thread and changes between the final check and SendInput are inherent to the current API boundary. [KeyboardInputService](../src/Orbit.Windows/Windows/KeyboardInputService.cs#L15) | Verify controlled Windows activation failures and release behavior. Preserve fail-closed checks. |
| P1 | **Clipboard restoration absent.** Orbit leaves the written snippet on the clipboard after paste to avoid racing target consumption or overwriting newer text. [ClipboardService](../src/Orbit.Windows/Clipboard/ClipboardService.cs#L50) | Keep the existing picker Copy mode and safe manual fallback. |
| P2 | **Switcher previews absent.** DWM declarations exist. The switcher renders titles and process glyphs and validates the selected target on activation. [WindowSwitcherWindow](../src/Orbit.App/Views/WindowSwitcherWindow.xaml.cs) | Verify the existing switcher interactively before adding previews. |
| P2 | **Shortcut configuration has remaining gaps.** Saved global action, workflow, and snippet references route through the shared launcher. Runtime rebinding and a saved Notepad hotkey passed the packaged smoke test. App-aware conditions, per-menu shortcuts and a separate SendKeyboardShortcut target-app field remain incomplete. [AppHotkeys](../src/Orbit.App/Views/AppHotkeys.cs) | Complete only after interactive baseline verification. |
| P2 | **External input and upgrade acceptance pending.** The packaged sandbox passed startup, native configured hotkeys, real switcher activation, workflow persistence and exit. Exact Notepad paste was not run because the clipboard held existing data. | Test controlled Notepad paste, tray-only hotkeys and normal-profile upgrade on a dedicated Windows test profile. |

The historical sector-count parameter mismatch remains repaired. Phase 1 tests load the five Int32 values from the real XAML. Full interactive acceptance and mixed-DPI hardware verification remain open. See the [runtime matrix](RUNTIME_TEST_MATRIX.md).
