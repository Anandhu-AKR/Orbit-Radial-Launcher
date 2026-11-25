# Orbit feature matrix

## Orbit Glass checkpoint

The Applications outer ring accepts up to eight shared pins for apps, folders and drive roots. The All Apps picker can add and remove these pins.

See [Orbit Glass preview](ORBIT_GLASS_PREVIEW.md) for current appearance, activation, controller and application library scope. Earlier rows below are historical where they describe these changes as planned.

## Configuration checkpoint

| Capability | Current implementation |
|---|---|
| Radial configuration | Searchable sector picker, inline action creation, assignment details, ordered sectors, size selection, safe testing, starter restore and subdued empty sectors. |
| Submenus | Stable menu references, transaction-time cycle and missing-reference checks, in-place navigation and back. |
| Action catalog | Saved actions, snippets, workflows, Start Menu shortcuts, saved bookmarks and saved file/folder favorites. Search, categories, enabled state, duplication and reference usage. |
| Shortcut configuration | Saved actions, snippets or workflows. Built-in and custom chord checks, trigger recording, immediate native registration and profile scope. |
| Quick Text and switcher | Built-in chords and assignable overlay actions. Direct snippet references and DPAPI remain supported. External paste remains an open interactive acceptance check. |
| Workflow editor | Inline steps and compatible saved action references. Action changes propagate on the next run. |
| Profiles and application rules | Profile-owned menus and shortcuts, process and optional window-title rules in Profiles. Packaged verification confirmed the process rule and default fallback using Notepad. Title matching and broader context coverage remain open. |
| Applications | Start Menu shortcuts and typed executable/arguments/working directory actions. Full packaged-app enumeration, recents, favorites and dynamic Applications dial remain open. |

See [configuration verification](CONFIGURATION_VERIFICATION.md) for the difference between packaged, automated and pending evidence. The following is historical.

The [recovery audit](FUNCTIONAL_AUDIT.md) tracks the actual preview.3 entry points and takes precedence where evidence differs.

Updated at the Phase 2 checkpoint on 24 November 2026. Each row rates the listed capability as a group. Test evidence applies only to the paths described. Older completion reports are historical.

| Capability | Status | Evidence and gaps |
|---|---|---|
| A · Radial menu | IMPLEMENTED BUT MANUAL TEST REQUIRED | Annular overlay, 4/6/8/10/12 sizes, hub, labels/icons and mouse selection. Native positioning passed on one monitor. Physical mixed-DPI and interactive trigger checks remain. |
| A · Sector count binding | IMPLEMENTED AND AUTOMATED TESTED | Permanent Windows STA regression loads the five Int32 parameters and checks the generated command. |
| A · Dismissal | IMPLEMENTED AND AUTOMATED TESTED | Shared idempotent disposal, repeated close and selection guards. Actual WPF close re-entry, canceled close, and 100 fresh sessions pass in STA. |
| A · Editor and styling | PARTIALLY IMPLEMENTED | Create, select, rename, duplicate and delete menus, choose profile default, edit/reorder sectors, assign actions and preview. Menu hotkeys, custom radii/size controls and drag/drop remain open. |
| A · Gestures | PLANNED | Hold/release, directional flick, mouse activation/chords, delay and gesture-only interaction. |
| B · Submenu runtime | PARTIALLY IMPLEMENTED | Same-window stack, back navigation and runtime ancestor guard. Deleting a menu clears references. Configurable hierarchy editing and import validation remain open. |
| C · Native hotkeys | IMPLEMENTED AND AUTOMATED TESTED | Real RegisterHotKey on a message-only HWND, MOD_NOREPEAT, conflict reporting, and unregister/disposal verified in a native test. |
| C · Lifecycle and kill switch | IMPLEMENTED AND AUTOMATED TESTED | Startup owns registration independent of the dashboard and applies the saved toggle. Disabling and enabling reconcile native registrations. Full tray-only startup remains an interactive check. |
| C · Custom routing and editor | PARTIALLY IMPLEMENTED | Saved global action, snippet and workflow references use the existing execution services. Full editor, app conditions, live rebinding and broader assignments remain incomplete. |
| C · Advanced triggers | PLANNED | Sequences, mouse triggers, gestures and layers. |
| D · Targeted shortcuts | IMPLEMENTED AND AUTOMATED TESTED | Original HWND/PID/thread and actual foreground verified before SendInput. Invalid, stale, held-key and partial-send cases covered with fakes. Explicit per-app shortcut configuration and interactive input remain open. |
| E · Launch actions | PARTIALLY IMPLEMENTED | Registry can shell-launch a configured executable, URI or arguments and focus a matching process. Existing actions can be assigned to sectors. App discovery/catalog, icons, drag/drop, working directory editor, favorites, recents, launch mode, packaged-app discovery and custom hotkey routing are missing. |
| F · Window switcher | PARTIALLY IMPLEMENTED | Alt+Space list enumerates windows with process exclusions, title filtering, keyboard selection and activation including minimized restore. Gesture, grouping, favorites, recency, actual icons, dedicated position/monitor controls and configured activation key are incomplete or unused. |
| F · DWM hover previews | NOT IMPLEMENTED | Interop declarations exist. The switcher does not register, display or dispose thumbnails. |
| G · Snippet dashboard | PARTIALLY IMPLEMENTED | CRUD, categories, tags, favorite/pin, search, copy/paste commands, usage and optional protection. Dedicated duplicate, recent/frequent views, previews and trigger assignment are missing. |
| G · Encryption and templates | IMPLEMENTED AND AUTOMATED TESTED | DPAPI round trip and date/unknown-variable tests pass. Template engine supports date, time, datetime, clipboard and newline. Prompted input, reusable fields, cursor placement and expansion are planned. |
| G · Floating Quick Text picker | IMPLEMENTED AND AUTOMATED TESTED | Transient DI, safe dismissal, synthetic protected snippet load/search and copy passed on WPF. Paste uses verified targeting and still needs a controlled external Windows check. |
| G · Radial/workflow snippet reuse | NOT IMPLEMENTED | No registered InsertSnippet executor. Category submenus and snippet hotkey dispatch are missing. |
| H · Clipboard utilities | PARTIALLY IMPLEMENTED | STA clipboard reads occur on Refresh. Clear requires confirmation. Clipboard paste retries contention and keeps the inserted text available. Workflow result copy remains open. |
| H · Clipboard history | NOT IMPLEMENTED | The dashboard explicitly identifies history as unavailable. Neither opening the dashboard nor changing a setting starts history capture. |
| I · Application rules | PARTIALLY IMPLEMENTED | Uses original process identity, enabled rules, priority and current profile, then profile/global menu fallback. Title matching and rule editing remain open. |
| J · Context capture and menu | PARTIALLY IMPLEMENTED | Honors the text/URL/file/clipboard settings and caps text and provider wait. Native app compatibility, simultaneous facets and browser page integration remain open. |
| J · URL/text classification and TTL model | IMPLEMENTED AND AUTOMATED TESTED | Classifier and sanitization tests pass, and STA regression verifies expired or mismatched context cannot execute. |
| J · Context actions | PARTIALLY IMPLEMENTED | Text save/copy/search/case/space/count, URL copy/open/save/cleanup, file paths/names/open/terminal/hash/details, folder terminal/path. No translation provider, notes append, context workflows, browser choice/reading list, archive/rename/open-with flow. |
| J · Browser bridge | PLANNED | Provider identifies browsers then returns Unsupported. Native UIA can still capture accessible selections. No browser host for page URL/title, selected links or image metadata. |
| K · Composition | PARTIALLY IMPLEMENTED | Context replaces the configured menu when actions exist. Otherwise process rule wins, followed by default/first menu. No composed global, application, profile and context list, manual preference precedence or overflow menu. |
| L · Bookmarks | PARTIALLY IMPLEMENTED | Models and repositories support metadata/categories and context save. Registry has an OpenBookmark action. No dedicated CRUD/search UI, browser selection, hotkey assignment or JSON/HTML import/export. |
| M · File/folder favorites | PARTIALLY IMPLEMENTED | Model/repository and open-favorite executor exist. Native context handles copy/open/terminal operations. No favorites CRUD/search/categorization UI, drag/drop, project collections or hotkey assignment. Recents and batch operations are planned. |
| N · Workflow execution | IMPLEMENTED AND AUTOMATED TESTED | Ordered enabled steps, delay cancellation, stop/continue policy, structured results and scrubbed error logging. Tests cover cancellation and actual saved workflow execution in an isolated SQLite profile. |
| N · Workflow editor/action coverage | PARTIALLY IMPLEMENTED | Create, edit, duplicate, confirmed delete, add/order/remove steps, edit parameters and delays, run saved state and cancel. Progress per active step, nested workflows and variables remain open. |
| O · Windows actions | PARTIALLY IMPLEMENTED | Minimize/maximize/restore, lock, show desktop, Settings, Task Manager, Explorer and terminal executors are registered. Close, volume/media, move/resize/snap/tile, always-on-top, screenshot and power actions are absent or only enumerated. |
| P · External automation | PARTIALLY IMPLEMENTED | PowerShell, Task Scheduler and protocol/shell launch executors are registered. No dedicated Power Automate Desktop, AutoHotkey or plugin adapters, permission metadata, or unified confirmation flow. |
| Q · Profiles | PARTIALLY IMPLEMENTED | Default profiles, create/switch/delete and persisted active setting. Runtime menu and shortcut routing are not profile-aware. No rename/duplicate/exchange, workspace orchestration, automatic switching, focus mode or gaming exclusions. |
| R · Command palette | PLANNED | No universal search interface or index for entities, fuzzy ranking, previews, recents or favorites. |
| S · Presets | PARTIALLY IMPLEMENTED | Built-in library, action preview and atomic installation. Malformed or unsupported content is rejected before writing. External import/export and editing preset definitions remain open. |
| T · Tray and background | PARTIALLY IMPLEMENTED | Single instance, tray, close-to-tray, app-owned hotkeys and explicit Settings exit. Close-to-tray verified on Windows sandbox. Autostart and full normal-profile acceptance remain open. |
| Cross-cutting · Persistence | IMPLEMENTED AND AUTOMATED TESTED | Legacy menu migration, transactional preset writes, snapshot backup and editor persistence are tested against isolated SQLite files. Normal-profile upgrade is pending. |
| Cross-cutting · Branding and polish | PARTIALLY IMPLEMENTED | Theme, icons and branded assets exist. Accessibility, packaging, code signing and performance measurements remain planned. |

See [project scope](PROJECT_CONTEXT.md), [known issues](KNOWN_ISSUES.md) and [verification](RUNTIME_TEST_MATRIX.md).
