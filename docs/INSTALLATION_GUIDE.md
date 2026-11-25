# Installing the Orbit local preview

This is an unsigned local Windows x64 preview. It has no installer, automatic update or code-signing support.

## Safe first run

From the published folder, launch:

```powershell
.\Orbit.App.exe --sandbox
```

The sandbox creates a synthetic, independent profile under `%TEMP%\Orbit-sandboxes` and a distinct instance identifier. Its shortcuts are Ctrl+Alt+Shift+F9 for radial, F10 for Quick Text, and F11 for the switcher. The launch script selects the latest successful package and identifies any older running build. Add `--tray` to start without opening the sandbox dashboard. Open Settings and choose **Exit Orbit** to stop it cleanly.

A normal run uses `%LOCALAPPDATA%\Orbit\orbit.db`. If testing an upgrade, back up the existing database, exit the old instance yourself, and keep its application files available for rollback. Use the sandbox for first verification to avoid changing live data.

## Reproduce the portable folder

Run from the solution root with the locally installed development SDK:

```powershell
& .\scripts\Publish-Orbit.ps1 -Version 1.3.0-air.preview.2
```

The script reuses `B:\CUSTOM TOOLS\Orbit builds\Current` for the self-contained build. Exit any instance running from that folder before publishing. Keep the files together. Older preview folders remain available.

## Troubleshooting

A second normal instance returns a single-instance message. A shortcut can fail to register if Windows or another app already owns it. If Windows will not put the verified destination in the foreground, paste and keyboard actions fail safely. Copy manually or retry in a normal-privilege destination window. See the [runtime matrix](RUNTIME_TEST_MATRIX.md) for tested scenarios.
