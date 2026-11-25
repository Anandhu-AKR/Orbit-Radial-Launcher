# Orbit — Application-Aware Menu Rules

## 1. Overview
Orbit features an intelligent application-aware radial switcher. When the user invokes Orbit (`Ctrl+Alt+Space`), the engine inspects the caller's foreground process before opening the overlay, mapping it against user-defined application rules.

---

## 2. Menu Selection Precedence
When the global shortcut is triggered, Orbit evaluates radial menus in the following priority order:
1. **Object-Aware Context Menu**: If the user has selected text, a URL, or files, the Context-Aware Action Engine generates a dynamic radial menu.
2. **Application-Specific Menu**: If no object selection exists, the engine queries `ApplicationRules` in SQLite:
   - Matches foreground process name (`ProcessName`, case-insensitive).
   - Matches window title pattern (`WindowTitlePattern`, contains check).
   - Sorts matching rules by `Priority` (descending).
   - Loads the configured `RadialMenuId`.
3. **Active Profile Default Menu**: The default radial menu assigned to the active Profile (Work, Development, Gaming, etc.).
4. **Global Default Radial Menu**: Orbit's baseline circular menu.

---

## 3. Example Application Profiles
- **VS Code (`code.exe`)**:
  - Format Document (`Shift+Alt+F`)
  - Toggle Terminal (`Ctrl+`` `)
  - Command Palette (`Ctrl+Shift+P`)
  - Git Push / Sync Workflow
  - Developer Snippets Submenu
- **Web Browsers (`chrome.exe`, `msedge.exe`, `firefox.exe`)**:
  - New Tab / Reopen Closed Tab
  - Bookmarks Submenu
  - Clean URL & Share
  - Save as Snippet
- **File Explorer (`explorer.exe`)**:
  - Copy Path / Copy Filename
  - Terminal Here
  - Calculate SHA-256
  - Recent Folders Submenu
