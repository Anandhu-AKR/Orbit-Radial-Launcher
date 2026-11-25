# Orbit project context

Orbit is a native Windows 11 productivity application with Windows 10 compatibility where practical. The first target is x64. The product goal is to bring applications, shortcuts, reusable text, and workflows to the user's cursor. The design is local-first and commercially oriented, with Windows-native integration and an original visual identity.

## Intended experience

| Area | Product scope |
|---|---|
| Radial menus and navigation (A–B) | Cursor-relative annular sectors, 4/6/8/10/12 layouts, central hub, icons, keyboard and mouse selection, predictable dismissal, DPI and monitor support, size and theme settings, preview, ordering and assignment, multiple saved menus, duplicates and sharing. Same-session submenus with parent navigation, configurable depth, cycle prevention and overflow. Later hold/release, flick, mouse chords, activation delay and optional gesture mode. |
| Global and application shortcuts (C–D) | Conflict-aware configurable hotkeys for reusable actions, menus, snippets, apps, bookmarks and workflows, scoped to profiles and applications, with a kill switch. Later sequences, layers and mouse triggers. Configurable shortcuts targeting an application's own bindings, including optional delay, confirmation and documented imports. |
| App launcher and switcher (E–F) | Application discovery, search, icons, manual paths and drag/drop, arguments, working directory, favorites, recents, categories, packaged apps and focus-or-launch behavior. Dedicated switcher with grouping, keyboard search, previews with fallback, minimized-window restore, sorting, pinning, exclusions and multiple monitor support. |
| Quick Text and clipboard (G–H) | Categorized, searchable, tagged, favored and recent snippets with optional preview and DPAPI. Copy, target-aware paste, reuse through menus, shortcuts and workflows, category submenus, and template variables. Later prompts, reusable fields, formatted dates, cursor placement and text expansion. Clipboard transformations and file paths, explicit clipboard context, optional opt-in history with search, pinning, deduplication, expiry and exclusions. |
| Application and object context (I–K) | Resolve rules by app identity, process/title and priority, with exclusions and manual overrides. Capture foreground identity and ephemeral selected text, URLs, files, folders, browser page or opt-in clipboard context. Providers include UIA, Explorer COM and an optional browser bridge. Context operations include copy, save, search, conversion, URL cleanup, file metadata and paths, terminal, hash, archive and rename. Combine global, profile, application and selected-object actions with clear precedence and fallback. |
| Bookmarks and filesystem shortcuts (L–M) | Searchable, categorized, named web links and file/folder favorites, selectable browsers, project paths and path actions. Reuse through radial, shortcuts and workflows. JSON and optional HTML bookmark exchange. Later recent paths, collections, workspace launching and batch operations. |
| Workflows and Windows actions (N–O) | Visual workflow editor, configured action blocks, per-step testing, ordering, delays, cancellation, progress, failure policies and audit log. Reuse launches, files, bookmarks, snippets, shortcuts, windows, external tools and nested workflows with recursion prevention. Later variables, branching, bounded loops and event/schedule triggers. Windows actions include window state and arrangement, system tools, volume/media, screenshot and confirmed power controls. |
| External automation and profiles (P–Q) | Explicitly configured PowerShell, Task Scheduler, URI and local-tool adapters, with Power Automate Desktop, AutoHotkey and later plugins. Profiles own relevant menus, shortcuts, snippets, workflows, bookmarks and rules. Later automatic switching, workspace collections, temporary profiles, focus mode and exchange. |
| Palette, presets and tray (R–T) | Future fuzzy keyboard search across all entity types, previews and context ranking. Local declarative presets for menus, actions, profiles and workflows with validation and permission metadata. Later signed sharing and marketplace. Single instance, tray dashboard, startup setting, pause, profile/settings access and clean exit. |

Triggers should capture context, resolve a menu or action, then use the existing registry and workflow engine. Input actions require validated foreground identity after dismissal. Copying and launches have independent execution semantics. Sensitive content stays local unless explicitly sent by a user action.

## Implementation map

| Project | Responsibility and direct project references |
|---|---|
| Orbit.Core | Domain models, repository and service interfaces. No project references. |
| Orbit.Infrastructure | SQLite schema, repositories, DPAPI, template engine and presets. References Core. |
| Orbit.Windows | Win32 hotkeys, clipboard, context, window activation and system actions. References Core. |
| Orbit.Radial | Annular geometry, radial control and positioning. References Core and Windows. |
| Orbit.Actions | Action registry, executors, context classifier and context action descriptors. References Core and Windows. |
| Orbit.Workflows | Sequential step orchestration and execution logs. References Core and Actions. |
| Orbit.App | WPF and MVVM, composition, shell, overlays, notification/tray integration. References the six production libraries. |
| Orbit.Core.Tests | Models, context classifier and shortcut parsing. References Core, Infrastructure and Actions. |
| Orbit.Infrastructure.Tests | DPAPI and templates. References Infrastructure. |
| Orbit.Workflows.Tests | Workflow model defaults. References Workflows and Actions. |
| Orbit.App.Tests | WPF STA lifecycle, host composition, native hotkey and placement probes, and deterministic context/input regressions. References App. |

`App.xaml.cs` builds the host, configures DI, initializes `%LOCALAPPDATA%\Orbit\orbit.db`, seeds sample data and built-in presets, and creates the tray. The WPF dashboard hosts Overview, Radial Menu, Shortcuts, Quick Text, Clipboard, Actions, Workflows, Profiles and Settings. Key entry points for onboarding are `MainWindow.xaml.cs`, `HotkeyService.cs`, `ContextCoordinator.cs`, `RadialMenuWindow.xaml.cs`, `RadialMenuControl.xaml.cs`, `ActionExecutorRegistry.cs`, `WorkflowEngine.cs`, and `DatabaseService.cs`.

The SQLite schema covers profiles, actions, menus/sectors, hotkeys, snippets/categories, clipboard entries, workflows/steps, context rules, bookmarks/categories, favorites, presets, logs and settings. Repositories share the same database service. Snippet encryption uses DPAPI CurrentUser. Build results and source-backed feature status live in [verification](RUNTIME_TEST_MATRIX.md) and [feature matrix](FEATURE_MATRIX.md). Older implementation reports reflect historical claims.

## Current execution flow

1. App acquires the single-instance mutex, starts the DI host, initializes SQLite and shows the tray. AppHotkeys initializes the native message-only HWND and settings. Dashboard creation is optional.
2. WM_HOTKEY reaches the app dispatcher, then the overlay launcher or configured action route. The dashboard also exposes radial and picker entry points.
3. OverlayCoordinator reserves the session. The launcher captures HWND, process and thread identity before starting asynchronous work. Radial resolution tries valid contextual actions, then the original process rule, then default or first menu.
4. RadialMenuService positions the disposable surface near the captured cursor using monitor work area and actual HWND size. The renderer keeps the existing wedge geometry and hit testing.
5. Submenus navigate within the same window. A leaf claims selection, completes dismissal and then dispatches a contextual delegate, saved registry action or workflow. The coordinator holds the session through completion.
6. Input-dependent actions verify the original target and actual foreground before sending. Clipboard Paste uses the same input service. Independent actions do not restore focus.

## Development sequence

Stabilize startup, overlays, targeting, hotkeys and shutdown. Complete existing integrations once the baseline is repeatable. Follow with radial parity, advanced Windows actions, context and gesture improvements, accessibility and packaging. Possible commercial phases include Free/Pro, curated packs, marketplace and optional sync or team services. Licensing, payments and cloud work are outside stabilization. Competitor references in the handover define usability research; keep implementation original and honor third-party licenses.

