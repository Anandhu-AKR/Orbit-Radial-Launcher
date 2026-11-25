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
}
