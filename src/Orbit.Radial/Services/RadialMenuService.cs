using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using Orbit.Windows.Native;
using Orbit.Windows.SystemActions;

namespace Orbit.Radial.Services;

public class RadialMenuService(ILogger<RadialMenuService> logger)
{
    public void PositionAtCursor(Window window, NativeMethods.POINT cursor)
    {
        var work = WindowManager.GetMonitorBounds(cursor);
        var estimatedScale = WindowManager.GetDpiScale(cursor);
        window.WindowStartupLocation = WindowStartupLocation.Manual;

        window.SourceInitialized += MoveBeforeShow;
        window.ContentRendered += MoveAfterLayout;
        window.Closed += Detach;

        void MoveBeforeShow(object? sender, EventArgs e)
        {
            window.SourceInitialized -= MoveBeforeShow;
            Move(window.Width * estimatedScale, window.Height * estimatedScale);
        }

        void MoveAfterLayout(object? sender, EventArgs e)
        {
            window.ContentRendered -= MoveAfterLayout;
            var handle = new WindowInteropHelper(window).Handle;
            if (NativeMethods.GetWindowRect(handle, out var rect))
                Move(rect.Right - rect.Left, rect.Bottom - rect.Top);
        }

        void Detach(object? sender, EventArgs e)
        {
            window.SourceInitialized -= MoveBeforeShow;
            window.ContentRendered -= MoveAfterLayout;
            window.Closed -= Detach;
        }

        void Move(double width, double height)
        {
            if (work.Width <= 0 || work.Height <= 0)
                return;

            var point = CalculatePosition(new Point(cursor.X, cursor.Y),
                new Rect(work.Left, work.Top, work.Width, work.Height), new Size(width, height));
            var handle = new WindowInteropHelper(window).Handle;
            if (!NativeMethods.SetWindowPos(handle, IntPtr.Zero, (int)Math.Round(point.X),
                    (int)Math.Round(point.Y), 0, 0, NativeMethods.SWP_NOSIZE |
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE))
            {
                logger.LogWarning("Could not position the radial window. Error={Error}", Marshal.GetLastPInvokeError());
            }
        }
    }

    public static Point CalculatePosition(Point cursor, Rect workArea, Size windowPixels)
    {
        static double ClampAxis(double cursor, double workStart, double workLength, double windowLength)
        {
            if (windowLength >= workLength)
                return workStart;

            double margin = Math.Min(10, (workLength - windowLength) / 2);
            double min = workStart + margin;
            double max = Math.Max(min, workStart + workLength - windowLength - margin);
            return Math.Clamp(cursor - windowLength / 2, min, max);
        }

        return new Point(
            ClampAxis(cursor.X, workArea.X, workArea.Width, windowPixels.Width),
            ClampAxis(cursor.Y, workArea.Y, workArea.Height, windowPixels.Height));
    }
}
