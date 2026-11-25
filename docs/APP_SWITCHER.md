# Orbit — App Switcher & Window Preview Engine

## 1. Overview
Orbit includes a dedicated, lightweight, keyboard-friendly **App Switcher** (`Alt+Space`) designed as a non-destructive alternative to Windows `Alt+Tab`.

---

## 2. Window Enumeration Subsystem
- **Class**: `Orbit.Windows.Windows.WindowEnumerationService`
- **Native Implementation**: Uses Win32 `EnumWindows`, `IsWindowVisible`, `GetWindowTextLength`, and `GetWindowText`.
- **Filtering Rules**:
  - Invisible or 0×0 dimension windows are ignored.
  - Tool windows (`WS_EX_TOOLWINDOW`) are filtered out.
  - Orbit's own floating overlays and taskbar utility windows are excluded.
  - Configurable process blocklist (`ExcludedSwitcherProcesses`, default: `orbit;taskmgr;shellexperiencehost`).

---

## 3. Window Grouping & Activation
- **Class**: `Orbit.Windows.Windows.WindowActivationService`
- **Activation Flow**:
  1. Closes the App Switcher overlay.
  2. Verifies that the target `HWND` is still valid and alive.
  3. Checks `IsIconic(hWnd)` — if minimized, invokes `ShowWindow(hWnd, SW_RESTORE)`.
  4. Brings the window to the top via `BringWindowToTop(hWnd)` and `SetForegroundWindow(hWnd)`.
  5. Attaches thread input where needed to bypass Windows foreground lock restrictions.

---

## 4. Keyboard Navigation
- **Filter**: Type anywhere to filter open windows by window title or process name in real-time.
- **Arrows**: Press `Down`/`Up` to move through the active window list.
- **Enter**: Switch directly to the selected window.
- **Escape**: Cancel and close overlay.
