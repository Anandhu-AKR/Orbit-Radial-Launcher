using System.Diagnostics;
using System.IO;
using Orbit.Core.Models;
using System.Text;
using Microsoft.Extensions.Logging;
using Orbit.Windows.Native;
using Orbit.Windows.Windows;

namespace Orbit.Windows.Processes;

public class ProcessService
{
    private readonly ILogger<ProcessService> _logger;
    private readonly WindowActivationService _windows;

    public ProcessService(ILogger<ProcessService> logger, WindowActivationService windows)
    {
        _logger = logger;
        _windows = windows;
    }

    public Process? LaunchApplication(string path, string? arguments = null, string? workingDir = null)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = path,
                Arguments = arguments ?? string.Empty,
                WorkingDirectory = workingDir ?? string.Empty,
                UseShellExecute = true
            };
            return Process.Start(psi);
        }
        catch (Exception ex)
        {
            _logger.LogError("Application launch failed. Type={Type} HResult={HResult}", ex.GetType().Name, ex.HResult);
            return null;
        }
    }

    public bool OpenUrl(string url, string browserExecutable = "", string browserArguments = "")
    {
        if (ActionConfiguration.Validate(ActionType.OpenWebsite, url, "") != null) return false;
        try
        {
            if (browserExecutable.Length == 0)
            {
                using var shell = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                return true;
            }
            if (!Path.IsPathFullyQualified(browserExecutable) || !File.Exists(browserExecutable) ||
                !string.Equals(Path.GetExtension(browserExecutable), ".exe", StringComparison.OrdinalIgnoreCase))
                return false;
            var address = new Uri(url).AbsoluteUri.Replace("\"", "%22", StringComparison.Ordinal);
            using var browser = Process.Start(new ProcessStartInfo(browserExecutable)
            {
                Arguments = $" {browserArguments} \"{address}\"".TrimStart(),
                UseShellExecute = false
            });
            return browser != null;
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to open URL. HResult={HResult}", ex.HResult);
            return false;
        }
    }

    public bool OpenFolder(string path)
    {
        if (!Directory.Exists(path)) return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError("Folder open failed. Type={Type} HResult={HResult}", ex.GetType().Name, ex.HResult);
            return false;
        }
    }

    public bool OpenFile(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError("File open failed. Type={Type} HResult={HResult}", ex.GetType().Name, ex.HResult);
            return false;
        }
    }

    public string? GetForegroundWindowTitle()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        var len = NativeMethods.GetWindowTextLength(hwnd);
        if (len <= 0) return null;
        var sb = new StringBuilder(len + 1);
        NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public string? GetForegroundProcessName()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        try { return Process.GetProcessById((int)pid).ProcessName; }
        catch { return null; }
    }

    public bool FocusProcess(string processName)
    {
        try
        {
            var candidates = Process.GetProcessesByName(processName);
            try
            {
                foreach (var candidate in candidates)
                {
                    var target = _windows.Capture(candidate.MainWindowHandle);
                    if (target.ProcessId == (uint)candidate.Id && _windows.IsValid(target))
                        return _windows.Activate(target).Success;
                }
                return false;
            }
            finally
            {
                foreach (var candidate in candidates)
                    candidate.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to focus process: {Name}", processName);
            return false;
        }
    }
}
