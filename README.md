# Orbit

Orbit is a local-first Windows radial launcher with global shortcuts, Quick Text, switcher, and sequential workflows. It uses .NET 10, WPF, MVVM, SQLite, native Windows APIs and DPAPI for protected snippets.

## Run the latest published build

From the solution directory:

```powershell
./scripts/Get-OrbitStatus.ps1
./scripts/Launch-Orbit.ps1
```

The launcher verifies the latest package hash and defaults to an isolated synthetic profile. Settings shows the running build and profile mode. Use `-Normal` only when you intend to launch against the live profile. The launcher reports an older running process without stopping it.

## Build, test and publish

```powershell
./scripts/Build-Orbit.ps1 -Configuration Release
./scripts/Test-Orbit.ps1
./scripts/Publish-Orbit.ps1 -Version 1.1.0-preview.3
powershell.exe -NoProfile -STA -File scripts/Test-OrbitPublished.ps1 -VerifyNotepadLaunch -VerifyCustomShortcut
```

The published harness opens the actual x64 package with synthetic data and uses scoped Windows input. It requires an interactive Windows desktop. The Notepad cases skip an existing Notepad process.

See the [user guide](docs/USER_GUIDE.md), [functional audit](docs/FUNCTIONAL_AUDIT.md), and [end-to-end verification](docs/END_TO_END_VERIFICATION.md) for current capabilities and verification limits.
