# Orbit

**A radial launcher for Windows.**

`LOCAL-FIRST` · `WINDOWS x64` · `.NET 10` · `DEVELOPMENT PREVIEW`

Open a dial at your cursor for apps, links, files, and shortcuts. Select text or files to surface relevant actions, then press **Tab** to switch between the contextual and main menus.

### On the dial

| Feature | Use it to |
| :--- | :--- |
| **Launch** | Search apps, switch windows, or open Gmail, a folder, or a drive from a sector. |
| **Automate** | Paste Quick Text snippets, send a shortcut, or run a workflow. |
| **Adjust** | Control volume, microphone level, and brightness on supported displays. |

### Try it locally

On Windows x64 with the **.NET 10 SDK**, run from the repository root:

```powershell
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox
```

**Sandbox keys** `Ctrl+Alt+Shift+F9` dial · `Ctrl+Alt+Shift+F10` Quick Text · `Ctrl+Alt+Shift+F11` App Switcher

[Configuration](docs/CONFIGURATION_GUIDE.md) · [Preview notes](docs/ORBIT_GLASS_PREVIEW.md) · [Architecture](docs/ARCHITECTURE.md) · [Verification](docs/RUNTIME_TEST_MATRIX.md)
