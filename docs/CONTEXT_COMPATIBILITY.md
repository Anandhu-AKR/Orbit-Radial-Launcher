# Orbit Context-Aware Action Engine — Compatibility Matrix

## Application Support Overview

Orbit's Context-Aware Action Engine supports native Win32/UWP applications, Electron apps, web browsers, and File Explorer via standard Windows UI Automation (UIA) and Shell COM interfaces.

| Application Family | Primary Capture Mechanism | Text Selection | URL Detection | File/Folder Detection | Notes / Specifics |
|---|---|---|---|---|---|
| **Windows File Explorer** | Shell COM (`IShellWindows`) | N/A | N/A | Full Support | Extracts `SelectedItems` or active folder URL. |
| **Microsoft Edge** | UI Automation `TextPattern` | Supported | Full Support | N/A | Address bar and web page text selection. |
| **Google Chrome / Brave** | UI Automation `TextPattern` | Supported | Full Support | N/A | Requires accessibility tree enabled (standard on Windows). |
| **Mozilla Firefox** | UI Automation `TextPattern` | Supported | Full Support | N/A | IAccessible2 / UIA bridge. |
| **Visual Studio Code** | UI Automation `TextPattern` | Supported | Supported | N/A | Electron text selection in editor or terminal. |
| **Notepad (Win32 & Win11)** | UI Automation `TextPattern` | Supported | Supported | N/A | Instant extraction (< 15ms). |
| **Notepad++** | Win32 Scintilla / UIA | Supported | Supported | N/A | Standard editor controls. |
| **Microsoft Word / Office** | UI Automation `TextPattern` | Supported | Supported | N/A | Full UIA text range provider support. |
| **Windows Terminal / PowerShell** | UI Automation `TextPattern` | Supported | Supported | N/A | Modern ConPTY / Windows Terminal UIA text pattern. |
| **Password Managers** | *Explicitly Blocked* | Blocked | Blocked | Blocked | Automatic exclusion via `IsPassword` attribute & process blocklist. |

## Fallback Mechanisms

When an application does not expose UI Automation `TextPattern` (e.g., legacy custom-drawn canvas or games):
1. **No Selection Status**: Orbit detects the absence of `TextPattern` within the timeout window (max 350ms).
2. **Opt-in Clipboard Context**: If `EnableClipboardContext` is set to `true` in UserSettings, Orbit evaluates the current clipboard contents as secondary context.
3. **Default Radial Menu**: If neither selection nor clipboard context is available, Orbit renders the user's standard default radial menu seamlessly.
