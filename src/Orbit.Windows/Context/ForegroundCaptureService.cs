using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Orbit.Windows.Native;

namespace Orbit.Windows.Context;

public class ForegroundCaptureService
{
    private readonly ILogger<ForegroundCaptureService> _logger;

    public ForegroundCaptureService(ILogger<ForegroundCaptureService> logger)
    {
        _logger = logger;
    }

    public ForegroundWindowInfo CaptureForegroundWindow(string excludedProcesses = "") =>
        CaptureWindow(NativeMethods.GetForegroundWindow(), excludedProcesses);

    public ForegroundWindowInfo CaptureWindow(IntPtr hwnd, string excludedProcesses = "")
    {
        var info = new ForegroundWindowInfo { Hwnd = hwnd };

        if (info.Hwnd == IntPtr.Zero)
        {
            _logger.LogDebug("No foreground window detected.");
            return info;
        }

        NativeMethods.GetWindowThreadProcessId(info.Hwnd, out uint pid);
        info.ProcessId = pid;

        try
        {
            using var proc = Process.GetProcessById((int)pid);
            info.ProcessName = proc.ProcessName;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not query process name for PID {Pid}", pid);
        }

        int titleLen = NativeMethods.GetWindowTextLength(info.Hwnd);
        if (titleLen > 0)
        {
            var sb = new StringBuilder(titleLen + 1);
            NativeMethods.GetWindowText(info.Hwnd, sb, sb.Capacity);
            info.WindowTitle = sb.ToString();
        }

        NativeMethods.GetCursorPos(out var pt);
        info.CursorX = pt.X;
        info.CursorY = pt.Y;

        if (!string.IsNullOrWhiteSpace(excludedProcesses) && !string.IsNullOrWhiteSpace(info.ProcessName))
        {
            var excludedList = excludedProcesses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            info.IsExcluded = excludedList.Any(p => p.Equals(info.ProcessName, StringComparison.OrdinalIgnoreCase));
            if (info.IsExcluded)
            {
                _logger.LogInformation("Foreground application {Proc} is in user exclusion list.", info.ProcessName);
            }
        }

        return info;
    }

    public bool RestoreFocus(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        try
        {
            if (NativeMethods.IsIconic(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }
            return NativeMethods.SetForegroundWindow(hwnd);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to restore focus to HWND {Hwnd}", hwnd);
            return false;
        }
    }
}
