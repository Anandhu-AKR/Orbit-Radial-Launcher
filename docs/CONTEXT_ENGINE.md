# Orbit Context-Aware Action Engine V1

## 1. Architectural Overview

The **Context-Aware Action Engine** extends Orbit's radial launcher (`Ctrl+Alt+Space`) by dynamically transforming the radial menu based on what the user currently has selected or is interacting with across Windows.

```
[ User triggers Ctrl+Alt+Space ]
              │
              ▼
[ ForegroundCaptureService ] ───► Captures HWND, Process ID, Process Name, Window Title
              │
              ▼
[ ContextCoordinator ] ────────► Iterates prioritized IContextProvider plugins:
              │                  1. FileExplorerContextProvider (Shell COM selected items)
              │                  2. UIAutomationTextContextProvider (TextPattern & ranges)
              │                  3. BrowserContextProvider (Active page context)
              │                  4. ClipboardContextProvider (Opt-in fallback)
              │
              ▼
[ ContextClassifier ] ─────────► Evaluates text, URLs, files, folders, and schemes
              │                  Sanitizes tracking query params, detects sensitive fields
              │
              ▼
[ ContextSnapshot ] ───────────► In-memory session with bounded TTL (30s)
              │
              ▼
[ ContextActionRegistry ] ─────► Maps snapshot to contextual action descriptors:
              │                  - Text: Snippet, Plain Text, Uppercase, Lowercase, Title Case, Search Online
              │                  - URL: Copy URL, Open Browser, Clean URL, Bookmark
              │                  - Files: Copy Paths, Copy Names, Containing Folder, Terminal Here, SHA-256
              │                  - Folder: Terminal Here, Copy Folder Path
              │
              ▼
[ RadialMenuWindow ] ──────────► Generates dynamic sectors + Center Hub Badge
              │
              ▼
[ Action Execution ] ──────────► Runs action delegate + restores focus to original HWND
```

## 2. Core Subsystems

### 2.1 Foreground Window Capture (`ForegroundCaptureService`)
- Uses Win32 `GetForegroundWindow()`, `GetWindowThreadProcessId()`, and `QueryFullProcessImageName()` to capture caller application metadata before the radial overlay steals focus.
- Verifies process against configurable exclusion list (`keepass`, `1password`, `bitwarden`, etc.).
- Restores original window focus via `SetForegroundWindow()` and `AttachThreadInput()` after action execution or menu dismissal.

### 2.2 Providers (`IContextProvider`)
- **FileExplorerContextProvider** (Priority: 150): Detects `explorer.exe` (CabinetWClass), queries `IShellWindows` through COM, extracts selected file items or the current active directory.
- **UIAutomationTextContextProvider** (Priority: 100): Runs off the UI thread with bounded cancellation timeout (default 350ms). Checks `IsPassword` attribute to prevent password harvesting, retrieves `TextPattern` or parent text ranges, and validates non-degenerate selections up to configurable character limits.
- **BrowserContextProvider** (Priority: 80): Detects Chromium/Gecko browsers (`chrome`, `msedge`, `brave`, `firefox`) and provides semantic web URL bridges.
- **ClipboardContextProvider** (Priority: 10, Opt-in): Inspects active clipboard text or files as fallback when enabled in UserSettings.

### 2.3 Classification Engine (`ContextClassifier`)
- Distinguishes between URLs (`http://`, `https://`, `www.*`), plain text, single/multiple files, and directory paths.
- Automatically strips tracking parameters (`utm_*`, `fbclid`, `gclid`, `ref`, etc.) using `SanitizeUrl()`.
- Disallows unsafe pseudo-protocols (`javascript:`, `file:`, `data:`).

### 2.4 Contextual Action Registry (`ContextActionRegistry`)
Provides out-of-the-box native actions:
- **Text Selection**:
  - *Save as Snippet*: Creates a new Quick Text snippet from selected text.
  - *Copy Plain Text*: Strips rich text formatting and places sanitized UTF-8 text on clipboard.
  - *Search Online*: Launches default browser searching the selected query.
  - *UPPERCASE*: Converts selected text to uppercase and pastes it back.
  - *lowercase*: Converts selected text to lowercase and pastes it back.
  - *Title Case*: Converts selected text to title casing.
  - *Normalize Whitespace*: Strips consecutive spaces and trims line breaks.
  - *Word & Character Count*: Displays notification toast with metrics.
- **URL Link**:
  - *Open in Browser*: Launches default web browser.
  - *Copy Clean URL*: Strips telemetry/tracking parameters and copies to clipboard.
  - *Copy URL*: Copies original URL.
  - *Save Bookmark*: Saves snippet under "Bookmarks" category.
- **File Selection**:
  - *Copy Paths*: Copies newline-separated absolute paths.
  - *Copy Filenames*: Copies filenames without directory path.
  - *Open Containing Folder*: Reveals file in File Explorer.
  - *Terminal Here*: Opens Windows Terminal / PowerShell at target file directory.
  - *Calculate SHA-256*: Computes cryptographic hash and copies to clipboard with notification toast.
  - *File Metrics*: Summarizes count and total file size.
- **Folder Context**:
  - *Terminal Here*: Opens terminal session directly in the active folder.
  - *Copy Folder Path*: Copies active folder directory path.

### 2.5 Radial Hub Context Indicator
- When contextual mode activates, the center hub dynamically renders a badge (e.g., `TEXT SELECTION`, `URL LINK`, `N FILES`) and contextual icon.
- Hovering over sectors displays sector action labels and descriptions in the center hub without leaking sensitive selected text.

### 2.6 Seamless Fallback
- If no selection is detected, if capture times out, or if the active process is excluded, Orbit falls back instantaneously to the user's default configured radial menu with zero latency.
