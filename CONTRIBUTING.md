# Contributing to Orbit

Thank you for considering contributing to **Orbit Radial Launcher**!

## Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Development Setup

```powershell
git clone https://github.com/Anandhu-AKR/Orbit-Radial-Launcher.git
cd Orbit-Radial-Launcher
dotnet build .\Orbit.sln -c Release
dotnet test .\Orbit.sln -c Release
```

To run Orbit safely without modifying your personal `%LOCALAPPDATA%\Orbit\orbit.db` profile:

```powershell
dotnet run --project .\src\Orbit.App\Orbit.App.csproj -- --sandbox
```

## Pull Request Guidelines

1. Keep changes focused and well-scoped to the relevant layer (`Orbit.Core`, `Orbit.Windows`, `Orbit.Infrastructure`, `Orbit.Radial`, `Orbit.Actions`, `Orbit.Workflows`, or `Orbit.App`).
2. Ensure all existing and new tests in `Orbit.sln` pass in `Release` mode before submitting.
3. Avoid adding external cloud dependencies or telemetry; Orbit is strictly local-first.
4. Follow the project's [Code of Conduct](CODE_OF_CONDUCT.md).
