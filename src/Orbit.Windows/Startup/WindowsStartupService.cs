using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Orbit.Core.Interfaces;

namespace Orbit.Windows.Startup;

public sealed class WindowsStartupService : IStartupService
{
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "Orbit";
    private readonly ILogger<WindowsStartupService>? _logger;
    private readonly string? _customExecutablePath;

    public WindowsStartupService(ILogger<WindowsStartupService>? logger = null, string? customExecutablePath = null)
    {
        _logger = logger;
        _customExecutablePath = customExecutablePath;
    }

    public string GetExecutablePath()
    {
        if (!string.IsNullOrWhiteSpace(_customExecutablePath))
        {
            return Path.GetFullPath(_customExecutablePath);
        }

        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            var fileName = Path.GetFileName(processPath);
            if (fileName.Equals("Orbit.App.exe", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFullPath(processPath);
            }
        }

        var baseDirExe = Path.Combine(AppContext.BaseDirectory, "Orbit.App.exe");
        if (File.Exists(baseDirExe))
        {
            return Path.GetFullPath(baseDirExe);
        }

        return processPath ?? string.Empty;
    }

    public bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: false);
            if (key == null) return false;

            var value = key.GetValue(RunValueName) as string;
            if (string.IsNullOrWhiteSpace(value)) return false;

            var exePath = GetExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath)) return true;

            var exeName = Path.GetFileName(exePath);
            return value.Contains(exeName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to inspect Windows Run registry key.");
            return false;
        }
    }

    public void SetStartupEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
            if (key == null)
            {
                _logger?.LogWarning("Registry key {Key} could not be opened for writing.", RunRegistryKey);
                return;
            }

            if (enabled)
            {
                var exePath = GetExecutablePath();
                if (string.IsNullOrWhiteSpace(exePath) ||
                    (!File.Exists(exePath) && !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                {
                    _logger?.LogWarning("Cannot register Orbit startup: executable path '{Path}' is invalid.", exePath);
                    return;
                }

                var exeName = Path.GetFileName(exePath);
                if (exeName.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) ||
                    exeName.Contains("testhost", StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogInformation("Skipping Run registry registration for runner process: {Path}", exePath);
                    return;
                }

                var command = $"\"{exePath}\" --startup";
                key.SetValue(RunValueName, command, RegistryValueKind.String);
                _logger?.LogInformation("Orbit startup registered: {Command}", command);
            }
            else
            {
                if (key.GetValue(RunValueName) != null)
                {
                    key.DeleteValue(RunValueName, throwOnMissingValue: false);
                    _logger?.LogInformation("Orbit startup registry value removed.");
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to modify Windows Run registry key.");
        }
    }
}
