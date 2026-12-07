# Privacy Policy

Orbit is designed as a **local-first** Windows desktop utility. Your data never leaves your machine.

## Data Collection

- **Zero Telemetry & Analytics**: Orbit does not collect usage analytics, crash telemetry, hardware fingerprints, or diagnostic uploads.
- **No Network Sync or Cloud Accounts**: Orbit operates entirely offline without requiring an account or communicating with external servers.

## Local Storage & Encryption

- **Database**: Menus, shortcuts, profiles, workflows, and settings are stored locally in `%LOCALAPPDATA%\Orbit\orbit.db` (or `%TEMP%\Orbit-sandboxes\<id>\orbit.db` in `--sandbox` mode).
- **Protected Snippets**: Quick Text snippets marked as protected are encrypted at rest using **Windows DPAPI** (`ProtectedData` scoped to the current Windows user).
- **Clipboard & Context Inspection**:
  - Clipboard history is held locally in memory for the active session and is never transmitted externally.
  - Windows UI Automation and Explorer COM context detection runs in-memory only when the radial dial is invoked, and only to surface contextual actions for the active selection.

## Data Removal

You can remove all locally stored Orbit data at any time by exiting Orbit and deleting `%LOCALAPPDATA%\Orbit`.
