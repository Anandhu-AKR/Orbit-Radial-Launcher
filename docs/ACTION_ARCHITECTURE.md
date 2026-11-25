# Orbit action architecture

Orbit stores reusable definitions in `Actions`. Radial sectors and global shortcuts store destination identifiers. Workflow steps can store an action identifier or their existing inline parameters. The workflow engine reads the current definition at execution time, so a saved edit applies to the next run without rewriting the workflow.

| Destination | Radial sector | Global shortcut | Workflow step |
|---|---|---|---|
| Saved action | Action ID | Action ID | Action ID |
| Quick Text snippet | An InsertSnippet action referring to the snippet ID | Snippet ID or saved action ID | Inline snippet ID or saved action ID |
| Saved workflow | Workflow ID | Workflow ID | Nested workflow support remains open |
| Saved submenu | Menu ID | Per-menu shortcuts remain open | Interactive navigation stays in radial |
| Quick Text picker or App Switcher | Saved overlay action ID | Saved overlay action ID or built-in settings chord | Excluded from workflow action selection |
| Start Menu shortcut, saved bookmark, saved file/folder favorite | Reusable action created from the chosen item | Assign the resulting saved action | Assign the resulting saved action |

`ActionCatalog` builds picker options from the existing repositories and filters action types against the executor registry and overlay navigation support. Saved bookmarks and favorites resolve by ID at execution. Older action definitions can still hold the URL or path directly. A snippet assignment stores its ID. DPAPI-protected content is read and decrypted by the Quick Text execution service.

For radial menus, menu and sector changes are saved in one SQLite transaction. The repository checks missing references, mutually exclusive destinations and submenu cycles in that transaction. The next overlay invocation reads the repository again. It resolves the active profile and original application rule before the default fallback. A selected action resolves its current saved definition and goes through the existing executor registry. The registry rejects disabled definitions. Missing references and unavailable target windows report errors. An intentionally empty sector remains visibly unassigned and selecting it leaves the menu open.

Radial overlay actions queue one follow-up session after the radial window is closed. A cancelled session cannot open its queued overlay. Quick Text and keyboard actions continue through verified Windows foreground targeting. A shortcut can address the original window or a named process. If several windows match a named process, Orbit uses the original target only when it belongs to that process. Otherwise the action fails without sending input.

The action library lists saved usage in menus, shortcuts and workflow steps. Deletion is blocked while an assignment exists. Clear or replace the listed assignments, then delete the action. Menu deletion clears incoming submenu links and application-rule links. Restoring the starter menu creates a new default for the active profile and retains the existing saved menus.
