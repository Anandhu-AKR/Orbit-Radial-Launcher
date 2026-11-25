# Functional recovery progress

Current checkpoint is recovery preview.3. The product-wide acceptance gate remains open.

- Source rollback is `B:\CUSTOM TOOLS\Orbit backups\Recovery-20261124-172732-896` with 202 verified files. The previous local binaries were preserved.
- The user's two inspected executable paths were the existing running 1.1.0-preview.1 sandbox and the 1.0.0 archive. The active launch pointer now selects `B:\CUSTOM TOOLS\Orbit builds\Orbit-1.1.0-preview.3-win-x64-20261124-173947-807\Orbit.App.exe`.
- Fixed reserved sandbox hotkeys in this environment, settings-only hotkey writes, stale target replacement, inactive profile registrations, missing shortcut creation/editing, empty starter sectors, absent InsertSnippet registration, context actions falsely reporting success and URL context writing bookmarks to the wrong repository.
- Shared infrastructure now validates production DI at startup, reports build identity and safe diagnostics, saves reusable isolated sandbox IDs, publishes to new directories and updates a hash-verified launch pointer. Scripts detect older running instances without terminating them.
- Debug and Release passed with zero errors and warnings. Regression suite is 79 passing, zero failures or skips, including 100 WPF overlay sessions and three new shortcut regressions.
- Published UI Automation/native pass verified startup, radial/Escape, native hotkeys, radial Notepad launch, Settings rebinding, custom Notepad hotkey, switcher foreground transfer, workflow persistence and clean exit. See [evidence](END_TO_END_VERIFICATION.md).
- Existing clipboard data blocks the controlled paste check in this session. Minimized-window switching, real contextual capture, production-mode upgrade, physical mixed DPI and feature gaps listed in the audit remain open.
- Next checkpoint is exact multiline Unicode paste in an empty-clipboard test session, alongside source work on submenu-cycle validation and references.
