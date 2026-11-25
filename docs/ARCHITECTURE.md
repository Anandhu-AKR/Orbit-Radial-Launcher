# Orbit Architecture Documentation

## Project Structure

```
Orbit/
├── assets/
│   └── branding/             # Vector SVGs, multi-resolution orbit.ico, raster PNGs, guidelines, presentation
├── src/
│   ├── Orbit.Core/           # Domain models (RadialMenu, Bookmark, FileFavorite, Preset, WindowItem), interfaces, DTOs
│   ├── Orbit.Infrastructure/ # SQLite database service, repositories, DPAPI security, preset service, template engine
│   ├── Orbit.Windows/        # Win32 P/Invoke, HotkeyService, WindowEnumerationService, WindowActivationService, ContextProviders
│   ├── Orbit.Radial/         # Vector radial geometry math, RadialMenuControl, RadialMenuService
│   ├── Orbit.Actions/        # ActionExecutorRegistry, concrete action executors, ContextClassifier, ContextActionRegistry
│   ├── Orbit.Workflows/      # Sequential workflow execution engine
│   └── Orbit.App/            # WPF application shell, WindowSwitcherWindow, RadialMenuWindow, Theme, ViewModels
├── tests/
│   ├── Orbit.App.Tests/      # Windows STA, native hotkey and deterministic targeting regressions
│   ├── Orbit.Core.Tests/
│   ├── Orbit.Infrastructure.Tests/
│   └── Orbit.Workflows.Tests/
└── docs/
```

## Runtime boundaries

App owns a single OverlayCoordinator and the native HotkeyService message HWND. Windows owns reusable HWND identity checks and focused input. The action registry passes captured identity to target-dependent executors and to the same registry within workflows. Quick Text reuses the snippet repository, protection and template services. See the [Phase 1 report](PHASE_1_STABILITY_REPORT.md) for evidence and limitations.

## Data Layer & Privacy

- SQLite database stored at `%LOCALAPPDATA%\Orbit\orbit.db`.
- Sensitive personal text snippets are optionally encrypted using Windows DPAPI (`DataProtectionScope.CurrentUser`).
- No external cloud services or telemetry are required or used.
