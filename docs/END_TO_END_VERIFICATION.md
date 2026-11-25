# End-to-end verification

Windows recovery checkpoint, 24 November 2026. Tested the actual self-contained executable selected by latest.json. All interaction was bound to newly created sandbox PIDs, apart from one new controlled Notepad instance used for launch verification.

| Scenario | Expected and observed result |
|---|---|
| Startup and DI | Published normal composition validated during sandbox startup. Dashboard and seeded data loaded. No missing picker registration was observed. |
| Open radial from dashboard and dismiss | UI Automation invoked the dashboard button. The Orbit radial window opened and Escape closed it. |
| Real native global hotkeys | Synthetic Windows key-down/up events activated F9 radial, F10 Quick Text and F11 switcher in the sandbox. Each overlay opened and dismissed. |
| Actual action execution | Home selected the first radial sector; Enter opened a new controlled Notepad window. The harness verified its own new fixture and closed it. |
| Shortcut Settings integration | Changed the radial chord through the Settings field, invoked Save Settings, and pressed Ctrl+Alt+Shift+L. The actual radial opened without restarting. |
| Custom shortcut integration | The Shortcuts UI saved Ctrl+Alt+Shift+J for the existing Notepad action. Native activation opened a new controlled Notepad window. |
| App Switcher target activation | A second switcher invocation filtered to the controlled Notepad. Enter selected it and the foreground HWND was verified before cleanup. |
| Edit, run and persist workflow | Created an enabled Wait step in the packaged dashboard, saved and ran it. Status showed one completed step and zero unsuccessful. Clean exit and a same-profile restart preserved the workflow and it ran again. |
| Graceful shutdown | Settings Exit Orbit terminated both test-owned processes with exit code zero. The user's existing preview.1 sandbox process was untouched. |
| Exact external Quick Text paste | NOT RUN. Clipboard availability check found existing data. No payload was read or overwritten. |
| Live context and tray-only activation | NOT RUN in the recovery harness. |
| Production profile upgrade, physical mixed DPI | NOT RUN. The live profile was not opened for synthetic tests. |

Run the published harness with `powershell.exe -NoProfile -STA -File scripts/Test-OrbitPublished.ps1 -VerifyNotepadLaunch -VerifyCustomShortcut`. It uses stable automation IDs, bounded waits, verifies foreground ownership before native key input, and verifies restart persistence with a synthetic profile ID. See [automated and runtime results](RUNTIME_TEST_MATRIX.md).
