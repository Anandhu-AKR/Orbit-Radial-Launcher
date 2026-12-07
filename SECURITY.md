# Security Policy

## Supported Versions

Security fixes are provided for the latest `main` branch and current release builds of Orbit.

| Version | Supported |
|---|---|
| `1.3.x` (`main`) | Yes |
| `< 1.3.0` | No |

## Security Model

- **Local-First Execution**: Orbit runs strictly under the current Windows user's privilege level without background network listeners or cloud endpoints.
- **DPAPI Encryption**: Sensitive Quick Text snippets are encrypted at rest using Windows Data Protection API (DPAPI) bound to the logged-in user account.
- **Safe Input & Power Controls**: Keyboard injection validates the foreground target window before sending shortcuts, and power/window actions use standard Win32 APIs (`LockWorkStation`, `SetSuspendState`, `WM_CLOSE`, `shutdown.exe`).

## Reporting a Vulnerability

If you discover a security vulnerability in Orbit, please **do not** open a public GitHub issue with exploit details. Instead:

1. Use **GitHub Private Vulnerability Reporting** under the **Security** tab of `Anandhu-AKR/Orbit-Radial-Launcher`, or
2. Contact the maintainer directly via GitHub (`@Anandhu-AKR`).

Please include a clear description of the issue, steps to reproduce, and potential impact. We will acknowledge reports promptly and coordinate a fix before public disclosure.
