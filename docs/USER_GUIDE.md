# Orbit preview user guide

Orbit opens actions around the pointer. The default radial shortcut is Ctrl+Alt+Space, Quick Text is Ctrl+Alt+Q, and App Switcher is Alt+Space. Windows may reserve a shortcut or another app may hold it. Orbit reports registration conflicts. The dashboard buttons can open Radial and Quick Text without a shortcut.

## Radial menus and actions

Create a saved action in **Actions**, choose its type, fill the named fields, and save. For input-sensitive actions, open the radial menu from the destination application so Orbit can verify the original window.

In **Radial Menu**, choose a saved menu or select **New**. Select a sector from the preview or list. Edit its label, icon or color, select an action and choose **Assign**. Use **Move up** or **Move down**, then **Save Menu**. Changing the sector count edits a draft until you save. **Use as default** applies to the menu’s profile.

**Preset library** shows the actions and parameters before installation. Installation creates a separate menu and never runs the preset actions. Old built-in media sectors without executors are disabled. Pick the installed menu and set it as default if desired. External preset exchange and menu hotkey editing are still pending.

## Quick Text and clipboard

Create snippets under **Quick Text**. For an external paste, open its picker while the destination window is foreground. Press Enter for the snippet’s configured insertion mode or Ctrl+C to copy. Orbit checks the target before simulating paste. Pasted text remains on the clipboard so the destination can read it, and the Clipboard page reads only on request.

Protect personal snippets with the available DPAPI option. Clipboard history is unavailable in this preview.

## Workflows

Create a workflow, add a step, choose a step type, and edit its fields, delay and error policy. Move steps into the desired order and save. **Run saved workflow** uses saved settings, **Cancel run** cancels remaining cooperative work, and the status shows completed and unsuccessful steps. Input-dependent steps require a verified target and may fail when run directly from the dashboard.

## Tray and backups

Closing the dashboard can leave Orbit in the system tray. Use the tray menu to restore it, or choose **Exit Orbit** from Settings or the tray to stop it. **Backup Database** takes a consistent SQLite snapshot beside the active database. The backup contains the profile’s data and should be kept private.
