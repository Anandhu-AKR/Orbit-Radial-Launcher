using System.IO;
using Microsoft.Extensions.Logging;
using Orbit.Windows.Native;

namespace Orbit.Windows.SystemActions;

public class WindowManager
{
    private readonly ILogger<WindowManager> _logger;

    public WindowManager(ILogger<WindowManager> logger) => _logger = logger;

    public bool LockWorkstation()
    {
        return NativeMethods.LockWorkStation();
    }

    public bool SleepPc()
    {
        if (NativeMethods.SetSuspendState(false, false, false))
            return true;

        try
        {
            var rundll = Path.Combine(Environment.SystemDirectory, "rundll32.exe");
            using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = rundll,
                Arguments = "powrprof.dll,SetSuspendState 0,1,0",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            return proc != null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sleep fallback failed");
            return false;
        }
    }

    public bool RunSystemShutdown(string arguments)
    {
        try
        {
            var shutdownExe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
            using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = shutdownExe,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            return proc != null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "System shutdown command failed: {Args}", arguments);
            return false;
        }
    }

    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow"
    };

    public int CloseAllWindows(IEnumerable<Orbit.Core.Models.WindowItem> windows)
    {
        int closed = 0;
        var className = new System.Text.StringBuilder(128);
        foreach (var window in windows)
        {
            if (window.Handle == IntPtr.Zero || !NativeMethods.IsWindowVisible(window.Handle))
                continue;

            className.Clear();
            if (NativeMethods.GetClassName(window.Handle, className, className.Capacity) > 0 &&
                ShellWindowClasses.Contains(className.ToString()))
                continue;

            if (NativeMethods.PostMessage(window.Handle, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero))
                closed++;
        }
        return closed;
    }

    public bool ShowDesktop()
    {
        object? shell = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return false;

            shell = Activator.CreateInstance(shellType);
            if (shell == null) return false;
            ((dynamic)shell).MinimizeAll();
            return true;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            _logger.LogWarning(ex, "Show Desktop failed");
            return false;
        }
        finally
        {
            if (shell != null && System.Runtime.InteropServices.Marshal.IsComObject(shell))
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
    }

    public static NativeMethods.POINT GetCursorPosition()
    {
        NativeMethods.GetCursorPos(out var point);
        return point;
    }

    public static (int Left, int Top, int Width, int Height) GetMonitorBounds(NativeMethods.POINT point)
    {
        var hMonitor = NativeMethods.MonitorFromPoint(point, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        NativeMethods.GetMonitorInfo(hMonitor, ref info);
        return (info.rcWork.Left, info.rcWork.Top,
                info.rcWork.Right - info.rcWork.Left,
                info.rcWork.Bottom - info.rcWork.Top);
    }

    public static double GetDpiScale(NativeMethods.POINT point)
    {
        var hMonitor = NativeMethods.MonitorFromPoint(point, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return NativeMethods.GetDpiForMonitor(hMonitor, 0, out var dpiX, out _) == 0 && dpiX > 0
            ? dpiX / 96.0 : 1.0;
    }

    public enum SnapRegion { LeftHalf, RightHalf, TopHalf, BottomHalf, Center70 }

    public bool SnapWindow(IntPtr hwnd, SnapRegion region)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hwnd)) return false;
        var hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(hMonitor, ref info)) return false;

        if (NativeMethods.IsZoomed(hwnd) || NativeMethods.IsIconic(hwnd))
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);

        var work = info.rcWork;
        int w = work.Right - work.Left;
        int h = work.Bottom - work.Top;
        var (x, y, cx, cy) = region switch
        {
            SnapRegion.LeftHalf => (work.Left, work.Top, w / 2, h),
            SnapRegion.RightHalf => (work.Left + w / 2, work.Top, w - w / 2, h),
            SnapRegion.TopHalf => (work.Left, work.Top, w, h / 2),
            SnapRegion.BottomHalf => (work.Left, work.Top + h / 2, w, h - h / 2),
            SnapRegion.Center70 => (work.Left + (int)(w * 0.15), work.Top + (int)(h * 0.12), (int)(w * 0.70), (int)(h * 0.76)),
            _ => (work.Left, work.Top, w, h)
        };
        return NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, x, y, cx, cy,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    public (bool Success, bool IsTopMost) ToggleAlwaysOnTop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hwnd)) return (false, false);
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        bool currentlyTopMost = (exStyle & NativeMethods.WS_EX_TOPMOST) != 0;
        var targetTop = currentlyTopMost ? NativeMethods.HWND_NOTOPMOST : NativeMethods.HWND_TOPMOST;
        bool ok = NativeMethods.SetWindowPos(hwnd, targetTop, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        return (ok, !currentlyTopMost);
    }

    public bool MoveToNextMonitor(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hwnd)) return false;
        var monitors = new List<IntPtr>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            monitors.Add(hMon);
            return true;
        }, IntPtr.Zero);
        if (monitors.Count < 2) return false;

        var current = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        int idx = monitors.IndexOf(current);
        var next = monitors[(idx + 1) % monitors.Count];

        var nextInfo = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(next, ref nextInfo)) return false;

        bool wasZoomed = NativeMethods.IsZoomed(hwnd);
        if (wasZoomed || NativeMethods.IsIconic(hwnd))
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);

        var work = nextInfo.rcWork;
        int w = work.Right - work.Left;
        int h = work.Bottom - work.Top;
        bool ok = NativeMethods.SetWindowPos(hwnd, IntPtr.Zero,
            work.Left + (int)(w * 0.1), work.Top + (int)(h * 0.1), (int)(w * 0.8), (int)(h * 0.8),
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        if (ok && wasZoomed) NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWMAXIMIZED);
        return ok;
    }

    public static string? SampleScreenColorHex(int x, int y)
    {
        var hdc = NativeMethods.GetDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero) return null;
        try
        {
            uint pixel = NativeMethods.GetPixel(hdc, x, y);
            if (pixel == 0xFFFFFFFF) return null;
            byte r = (byte)(pixel & 0xFF);
            byte g = (byte)((pixel >> 8) & 0xFF);
            byte b = (byte)((pixel >> 16) & 0xFF);
            return $"#{r:X2}{g:X2}{b:X2}";
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    public static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
            NativeMethods.SetProcessWorkingSetSize(
                NativeMethods.GetCurrentProcess(),
                new IntPtr(-1),
                new IntPtr(-1));
        }
        catch
        {
        }
    }
}
