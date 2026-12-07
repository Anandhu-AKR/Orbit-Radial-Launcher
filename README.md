<div align="center">

  <img src="assets/branding/orbit-app-icon-128.png" width="88" height="88" alt="Orbit Logo" />

  <h1>Orbit Radial Launcher</h1>

  <p><strong>A minimal, local-first radial launcher &amp; rotary control hub for Windows.</strong></p>

  <p>
    <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0_LTS-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" /></a>
    <img src="https://img.shields.io/badge/Windows-11_%7C_10_x64-0078D4?style=flat-square&logo=windows&logoColor=white" alt="Windows" />
    <img src="https://img.shields.io/badge/UI-WPF_Glass-111827?style=flat-square" alt="WPF Glass UI" />
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-10B981?style=flat-square" alt="MIT License" /></a>
  </p>

  <p>
    <a href="#features">Features</a> ·
    <a href="#shortcuts">Shortcuts</a> ·
    <a href="#installation">Installation</a> ·
    <a href="#configuration">Configuration</a> ·
    <a href="#architecture">Architecture</a>
  </p>

  <br />

  <img src="assets/branding/orbit-dial-preview.png" width="520" alt="Orbit Radial Dial Preview" />

</div>

---

## Features

- **Context-Aware Radial Dial** — Summons at your cursor with 4–12 customizable sectors, nested submenus, and <kbd>Q</kbd> / <kbd>E</kbd> or scroll-wheel rotation.
- **20-Block Rotary Hardware Dials** — Smooth circular meter for Master Volume, Microphone, and Monitor Brightness (DDC/CI) with live glass HUD feedback.
- **Center-Hub Power Menu** — Click and drag the center logo to access **Sleep**, **Restart**, **Shut Down**, **Close Tabs** (closes open user windows), **Sign Out**, and **Lock PC**.
- **Quick Text & Clipboard Ring** — Instant snippet picker (`{{date}}`, `{{time}}`, `{{clipboard}}`) with **Windows DPAPI** encryption for sensitive entries.
- **Folder Dial & App Switcher** — Live type-to-filter directory browsing, <kbd>Alt</kbd>+<kbd>Space</kbd> window switcher, and window snapping.
- **Local-First & Lightweight** — Zero cloud account required; stores state in a local SQLite database with idle working-set trimming.

---

## Shortcuts

| Action | Default | Sandbox Mode |
|---|---|---|
| **Open Radial Dial** | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| **Quick Text Picker** | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Q</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F10</kbd> |
| **App Switcher** | <kbd>Alt</kbd> + <kbd>Space</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F11</kbd> |
| **Rotate Dial** | <kbd>Q</kbd> / <kbd>E</kbd> or Scroll | <kbd>Q</kbd> / <kbd>E</kbd> or Scroll |
| **Toggle Context / Menu** | <kbd>Tab</kbd> | <kbd>Tab</kbd> |
| **Dismiss** | <kbd>Esc</kbd> | <kbd>Esc</kbd> |

---

## Installation

**Requirements:** Windows 10/11 (x64) and [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
# 1. Clone the repository
git clone https://github.com/Anandhu-AKR/Orbit-Radial-Launcher.git
cd Orbit-Radial-Launcher

# 2. Publish a standalone executable
dotnet publish .\src\Orbit.App\Orbit.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64

# 3. Launch Orbit
.\publish\win-x64\Orbit.App.exe
```

> **Tip:** Add `--tray` to start minimized in the system tray, or `--sandbox` to test safely with an isolated temporary profile.

<details>
<summary>Run or test directly from source</summary>

```powershell
# Run in sandbox mode
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox

# Build & run tests
dotnet test .\Orbit.sln -c Release
```

</details>

---

## Configuration

1. **Data & Storage** — Orbit creates `%LOCALAPPDATA%\Orbit\orbit.db` automatically on first launch. Protected Quick Text snippets are encrypted with Windows DPAPI.
2. **Customize Sectors** — Open the dashboard from the tray icon → **Radial Menu** (or right-click any sector in the live dial) to assign apps, folders, websites, snippets, or workflows.
3. **App-Specific Rules** — Under **Profiles → Application-specific radial menus**, bind custom outer rings or menus to specific apps by process name.
4. **Hotkeys & Tray Behavior** — Rebind any global shortcut or enable **Start minimized** / **Minimize to tray** inside **Settings**.

For deeper guides, see [`docs/`](docs/): [User Guide](docs/USER_GUIDE.md) · [Configuration](docs/CONFIGURATION_GUIDE.md) · [Installation](docs/INSTALLATION_GUIDE.md) · [Architecture](docs/ARCHITECTURE.md).

---

## Architecture

```text
src/
├── Orbit.Core/           # Domain models, action contracts & interfaces
├── Orbit.Windows/        # Win32 P/Invoke, hotkeys, UI Automation & DPAPI
├── Orbit.Infrastructure/ # SQLite persistence, migrations & templates
├── Orbit.Radial/         # Vector radial geometry, hit-testing & WPF controls
├── Orbit.Actions/        # Action executors & context-aware registry
├── Orbit.Workflows/      # Sequential multi-step automation engine
└── Orbit.App/            # WPF shell, ViewModels & translucent glass overlays
```

---

<div align="center">
  <img src="assets/branding/orbit-logo-horizontal.svg" width="180" alt="Orbit" />
  <br />
  <sub>Licensed under the <a href="LICENSE">MIT License</a> · Fonts: <a href="assets/fonts/OFL-Inter.txt">Inter</a>, <a href="assets/fonts/LICENSE-Satoshi.txt">Satoshi</a>, <a href="assets/fonts/OFL-Manrope.txt">Manrope</a>, <a href="assets/fonts/OFL-JetBrainsMono.txt">JetBrains Mono</a></sub>
</div>
