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
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-2563EB?style=flat-square" alt="MIT License" /></a>
  </p>

  <p>
    <a href="#overview">Overview</a> •
    <a href="#key-capabilities">Capabilities</a> •
    <a href="#shortcuts">Shortcuts</a> •
    <a href="#installation">Installation</a> •
    <a href="#configuration">Configuration</a> •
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

## Installation

### Prerequisites
- Windows 11 or Windows 10 (x64)
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (required when building from source)

### 1. Clone the Repository
```powershell
git clone https://github.com/Anandhu-AKR/ORBIT.git
cd ORBIT
```

### 2. Publish a Standalone Executable (Recommended)
Build a self-contained `Orbit.App.exe` that runs without requiring a separate .NET runtime install on target machines:

```powershell
dotnet publish .\src\Orbit.App\Orbit.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

Then launch the app from the published folder:
```powershell
.\publish\win-x64\Orbit.App.exe
```

*(Optional)* Add `--tray` to start minimized in the system tray, or `--sandbox` to launch with an isolated temporary profile under `%TEMP%\Orbit-sandboxes`.

### 3. Run or Test Directly from Source
```powershell
# Run in sandbox mode without touching your live profile
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox

# Build solution
dotnet build .\Orbit.sln -c Release

# Run the automated test suite
dotnet test .\Orbit.sln -c Release
```

---

## Configuration

### 1. First-Time Setup & Data Location
- On first launch, Orbit automatically creates and migrates its local SQLite database at `%LOCALAPPDATA%\Orbit\orbit.db`.
- No cloud account or manual database setup is required.
- Any **Quick Text** snippets marked as protected are encrypted at rest using **Windows DPAPI** tied to your Windows user account.

### 2. Customizing Radial Menus & Sectors
1. Open the Orbit dashboard from the system tray (or press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> and open **Settings / Dashboard**).
2. Go to **Radial Menu** and select a menu (or click **Restore Starter Menu** to reset to the default 6-sector layout).
3. Click any sector in the preview (or right-click a sector in the live radial dial) to assign:
   - **Applications & Packaged Apps** (Start Menu & installed apps)
   - **Folders & Drives** (supports live type-to-filter **Folder Dial** browsing)
   - **Websites & Links** (opens in your default or specified browser)
   - **Quick Text Snippets**, **Workflows**, **Media / Volume / Brightness** dials, or **Submenus**
4. Changes auto-save (or click **Save Menu**) and take effect on the next radial invocation.

### 3. Built-in Dials & Center-Hub Controls
- **Rotate Dial**: Use <kbd>Q</kbd> / <kbd>E</kbd> or the mouse wheel while the dial is open to rotate through sectors.
- **Volume & Brightness Rings**: Opening **Volume**, **Microphone**, or **Brightness** switches the dial into a 20-block rotary meter with live HUD capsule feedback.
- **Center-Logo Drag Power Menu**: Click and drag from the center Orbit hub to reveal **Sleep**, **Restart**, **Shut Down**, **Close Tabs** (closes open user windows cleanly), **Sign Out**, and **Lock PC**. Release over an option to execute, or release on the center to cancel.

### 4. Global Shortcuts & App-Specific Rules
- **Settings**: Rebind the global **Open Radial Dial**, **Quick Text Picker**, and **Window Switcher** shortcuts, configure tray behavior (`Minimize to tray`, `Start minimized`), and tune context-detection timeouts.
- **Shortcuts**: Create custom global hotkeys bound to any saved action, snippet, or workflow.
- **Profiles**: Define **Application-Specific Radial Menus** (by process name and optional window title) so Orbit automatically adapts the outer ring or menu to the active foreground app.

For full details, see [docs/INSTALLATION_GUIDE.md](docs/INSTALLATION_GUIDE.md) and [docs/CONFIGURATION_GUIDE.md](docs/CONFIGURATION_GUIDE.md).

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

---

## License

Orbit is open-source software licensed under the [MIT License](LICENSE).
