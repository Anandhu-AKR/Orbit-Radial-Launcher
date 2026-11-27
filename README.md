<div align="center">
  <img src="assets/branding/orbit-app-icon-128.png" width="88" height="88" alt="Orbit app icon">
  <h1>Orbit</h1>
  <p><strong>A contextual radial launcher for Windows</strong></p>
  <p><code>Windows x64</code> · <code>.NET 10</code> · <code>Development preview</code></p>
  <p><a href="#quick-start">Quick start</a> · <a href="#what-orbit-can-do">Features</a> · <a href="#build-and-test">Development</a></p>
  <img src="assets/branding/orbit-dial-preview.png" width="420" alt="The Orbit Glass dial with Applications, Volume, Brightness, Quick Text, Windows, Media, Tools, and Settings sectors">
</div>

## What Orbit can do

Press a shortcut to open a dial around your cursor. Use it to launch tools, switch windows or paste a saved snippet. When Orbit detects a supported selection, it can show actions for that text, link, file or folder. Click the center or press **Tab** to switch between contextual actions and your regular menu.

| Feature | What you can do |
| --- | --- |
| **Radial menus** | Assign apps, folders, drive roots, websites, shortcuts and workflows to sectors. Group actions in submenus and set defaults by profile or application. |
| **Applications** | Search installed apps, switch to running windows, and pin apps or locations to the Applications outer ring. |
| **Contextual actions** | Choose and reorder built-in actions by selection type. Record a dedicated contextual shortcut in Settings. |
| **Quick Text** | Search, copy or paste reusable snippets. Protect sensitive snippets with Windows DPAPI. |
| **Shortcuts and workflows** | Record global shortcuts, open the App Switcher, and run saved sequences of actions. |
| **System controls** | Adjust volume and microphone levels. Control hardware brightness on supported displays. |

## Quick start

On Windows with the **.NET 10 SDK**, open PowerShell in the repository and run:

```powershell
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox
```

The sandbox uses an isolated temporary profile. Try these shortcuts:

| Action | Sandbox shortcut | Default for a new regular profile |
| --- | --- | --- |
| Open the dial | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> |
| Open Quick Text | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F10</kbd> | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Q</kbd> |
| Open App Switcher | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F11</kbd> | <kbd>Alt</kbd> + <kbd>Space</kbd> |

Change shortcuts under **Settings**. Right-click a dial sector to edit it, then choose **Save Menu** in the editor. Select **Exit Orbit** from the tray or Settings when you’re done.

## Build and test

```powershell
dotnet build .\Orbit.sln -c Release
dotnet test .\Orbit.sln -c Release
dotnet publish .\src\Orbit.App\Orbit.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

Keep the published folder together and launch `.\\publish\\win-x64\\Orbit.App.exe --sandbox` for an isolated first run. This is an unsigned development preview. Windows UI smoke tests need an interactive desktop.

## Project guide

- [User guide](docs/USER_GUIDE.md) and [configuration guide](docs/CONFIGURATION_GUIDE.md)
- [Architecture](docs/ARCHITECTURE.md) and [action model](docs/ACTION_ARCHITECTURE.md)
- [Current preview changes](docs/ORBIT_GLASS_PREVIEW.md) and [runtime verification](docs/RUNTIME_TEST_MATRIX.md)
- [Known issues](docs/KNOWN_ISSUES.md) and [roadmap](docs/ROADMAP.md)

Orbit is a local-first WPF desktop application built with C#, MVVM, SQLite, and native Windows APIs. The regular profile stores its database under `%LOCALAPPDATA%\Orbit`.
