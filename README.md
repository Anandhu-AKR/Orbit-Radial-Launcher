<div align="center">

  <img src="assets/branding/orbit-app-icon-128.png" width="96" height="96" alt="Orbit Logo" />

  <br />

  # Orbit

  <p><strong>A minimal, context-aware radial launcher & desktop automation engine for Windows.</strong></p>

  <p>
    <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0_LTS-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows_11_|_10_x64-0078D4?style=flat-square&logo=windows&logoColor=white" alt="Windows" />
    <img src="https://img.shields.io/badge/Architecture-WPF_|_MVVM-1B1F23?style=flat-square" alt="WPF MVVM" />
    <img src="https://img.shields.io/badge/Typography-Inter_Display-000000?style=flat-square" alt="Inter Display typography" />
    <img src="https://img.shields.io/badge/Security-Windows_DPAPI-107C41?style=flat-square" alt="Windows DPAPI" />
  </p>

  <p>
    <a href="#overview">Overview</a> •
    <a href="#key-capabilities">Capabilities</a> •
    <a href="#shortcuts">Shortcuts</a> •
    <a href="#quick-start">Quick Start</a> •
    <a href="#architecture">Architecture</a> •
    <a href="#documentation">Documentation</a>
  </p>

  <br />

  <img src="assets/branding/orbit-dial-preview.png" width="480" alt="Orbit Glass Radial Menu Preview" />

  <br />
</div>

---

## Overview

**Orbit** brings fluid, rotary interaction to Windows desktop productivity. Designed with a minimal translucent glass aesthetic and powered by native Windows APIs, Orbit summons a customizable radial action menu directly beneath your mouse cursor.

Orbit is **local-first** and runs without a cloud account. It complements your application-native hotkeys by dynamically offering context-sensitive actions based on what you currently have selected.

- **Fluid Radial Navigation**: Instant 4 to 12 sector circular menus with nested submenus, outer-ring pinned apps, and smooth vector rendering.
- **Context-Aware Engine**: Inspects active text, URLs, files, or folders via Windows UI Automation and File Explorer COM to present immediate contextual actions.
- **Quick Text Snippets**: Instant template snippets (`{{date}}`, `{{time}}`, `{{clipboard}}`) encrypted at rest via Windows DPAPI.
- **Applications picker**: Search by name, browse running or recent apps, and press Enter to open the selected result.
- **App Switcher & Hardware Controls**: Modern Alt+Space window switcher, smooth rotary audio volume, microphone, and hardware monitor brightness controls (DDC/CI).

---

## Key Capabilities

| Subsystem | Experience |
|---|---|
| **Contextual Radial Dial** | Summons around your cursor. Seamlessly toggle between contextual actions and your main menu with <kbd>Tab</kbd> or by clicking the central hub. |
| **Outer Ring & Quick Pins** | Pin frequently used applications, folders, or entire drive roots directly to the outer ring for single-flick access. |
| **Personal Quick Text** | Global snippet picker (<kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Q</kbd>). Search, copy, or paste saved snippets. Use Windows DPAPI to protect sensitive snippets at rest. |
| **Global Keyboard Shortcuts** | Rock-solid native Win32 WndProc message pump hotkeys with conflict handling and a panic kill-switch. |
| **Multi-Step Workflows** | Sequential desktop automation engine supporting terminal launches, hotkey injection, file operations, and delays. |
| **Hardware & System Dials** | Precise rotary sliders for master volume, microphone level, and hardware monitor brightness. |
| **App Switcher** | Fast window switcher with live process recognition, keyboard filtering, and instant foreground restoration. |

---

## Shortcuts

| Action | Default Shortcut | Sandbox Mode |
|---|---|---|
| **Open Radial Dial** | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| **Quick Text Picker** | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Q</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F10</kbd> |
| **Window Switcher** | <kbd>Alt</kbd> + <kbd>Space</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F11</kbd> |
| **Toggle Menu / Context** | <kbd>Tab</kbd> *(while dial is open)* | <kbd>Tab</kbd> |
| **Dismiss Dial / Overlay** | <kbd>Esc</kbd> | <kbd>Esc</kbd> |

> *All keyboard shortcuts can be customized and recorded directly inside **Settings**.*

---

## Quick Start

### Prerequisites
- Windows 11 or Windows 10 (x64)
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Run from Source
Clone the repository and run in sandbox mode (uses an isolated temporary profile):

```powershell
git clone https://github.com/Anandhu-AKR/ORBIT.git
cd ORBIT
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox
```

### Build & Test Suite

Orbit includes automated tests covering STA overlay coordination, DPAPI security, workflow execution, and typography:

```powershell
# Build solution
dotnet build .\Orbit.sln -c Release

# Run the automated tests
dotnet test .\Orbit.sln -c Release

# Publish standalone x64 release
dotnet publish .\src\Orbit.App\Orbit.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

---

## Architecture

Orbit follows clean **MVVM** and modern .NET architectural principles:

```text
Orbit/
├── src/
│   ├── Orbit.Core/           # Pure domain models, action contracts & interfaces
│   ├── Orbit.Windows/        # Win32 P/Invoke, WndProc hotkeys, UI Automation & DPAPI
│   ├── Orbit.Infrastructure/ # SQLite persistence, migrations & template engine
│   ├── Orbit.Radial/         # Vector radial geometry, hit-testing & WPF dial rendering
│   ├── Orbit.Actions/        # Action executor registry, app launcher & shortcut injector
│   ├── Orbit.Workflows/      # Sequential multi-step workflow automation engine
│   └── Orbit.App/            # WPF UI shell, ViewModels, translucent glass overlays & host
└── tests/                    # Unit, integration and STA lifecycle tests
```

- **Framework**: .NET 10 LTS (`net10.0-windows`), WPF and C#
- **State & Data**: SQLite (`Microsoft.Data.Sqlite`) with zero-config auto-migration
- **MVVM Toolkit**: `CommunityToolkit.Mvvm`
- **Typography**: Bundled Inter Display with a Segoe UI fallback
- **Security**: Windows DPAPI protection for snippets marked as protected

---

## Documentation

Comprehensive guides are available in the [`docs/`](docs/) directory:

- [User Guide](docs/USER_GUIDE.md) — Complete user manual & setup instructions
- [Configuration Guide](docs/CONFIGURATION_GUIDE.md) — Customizing menus, actions & shortcuts
- [Architecture & Action Model](docs/ARCHITECTURE.md) — Deep dive into internal systems
- [Context-Aware Action Engine](docs/CONTEXT_ENGINE.md) — Technical details on UI Automation & context extraction
- [Implementation Status](docs/IMPLEMENTATION_STATUS.md) — Feature status & verification log
- [Known Issues & Mitigations](docs/KNOWN_ISSUES.md) — Operational notes

---

## Fonts and credits

The bundled font notices cover [Inter](assets/fonts/OFL-Inter.txt), [Satoshi](assets/fonts/LICENSE-Satoshi.txt), [Manrope](assets/fonts/OFL-Manrope.txt), and [JetBrains Mono](assets/fonts/OFL-JetBrainsMono.txt).
