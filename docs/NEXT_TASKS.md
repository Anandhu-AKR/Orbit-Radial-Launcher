# Orbit next tasks

## Configuration checkpoint follow-up

1. Run the remaining [published acceptance checks](CONFIGURATION_VERIFICATION.md), beginning with exact Quick Text insertion in an isolated Windows desktop with an empty clipboard.
2. Verify title-specific rules, native context providers, tray-only use and mixed-DPI placement through their normal entry points.
3. Complete saved bookmark and file/folder editors, per-menu shortcuts and the remaining enabled settings integrations.
4. Continue the Applications dial roadmap after closing the existing-functionality acceptance gates. Reuse the catalog and overlay lifecycle for installed, favorite, recent and running applications.

The previous recovery priorities follow for historical context.

1. **P0 · Verify controlled Quick Text paste and remaining tray cases.** Packaged startup, native hotkeys, configured action launch, switcher target activation and graceful exit passed. Test exact Unicode and multiline Notepad paste in an isolated session with an empty clipboard. Verify tray-only hotkeys and restore separately. Use the [end-to-end report](END_TO_END_VERIFICATION.md).
2. **P1 · Verify native context and display configurations.** Test selected text, URL and Explorer paths with external controlled windows, exclusions, expiry, protected fields and timeouts. Check mixed DPI, negative virtual origins and cursor placement across physical monitors.
3. **P1 · Complete nested menu editing.** Add submenu assignment in the existing editor and transactional cycle validation with graph and STA tests. Then complete menu hotkey assignment.
4. **P2 · Finish existing integrations.** Connect context preferences, address switcher settings and shortcut configuration gaps, and verify workflow and radial editor behavior before adding further product scope.
5. **P3 · Measure and polish.** Collect startup/activation latency and native resource counts. Prioritize keyboard accessibility and resolve the ProtectedData package warning separately.
6. **P4 · Keep earlier roadmap items queued.** Browser native messaging, OCR fallback and MSIX packaging remain subsequent work.
