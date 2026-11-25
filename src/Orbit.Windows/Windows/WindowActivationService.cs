using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Native;

namespace Orbit.Windows.Windows;

public class WindowActivationService(IWindowPlatform platform, ILogger<WindowActivationService> logger)
{
    public WindowTarget CaptureForeground() => Capture(platform.ForegroundWindow);
    public WindowTarget Capture(IntPtr hwnd) => platform.GetIdentity(hwnd);

    public bool IsValid(WindowTarget target) =>
        target.IsKnown && target.ProcessId != (uint)Environment.ProcessId && Capture(target.Handle) == target;

    public bool IsForeground(WindowTarget target) =>
        IsValid(target) && platform.ForegroundWindow == target.Handle;

    public ActionResult Activate(WindowTarget target)
    {
        if (!IsValid(target))
            return ActionResult.Fail("The original application window is unavailable.");

        if (IsForeground(target))
            return ActionResult.Ok();

        if (platform.IsMinimized(target.Handle))
            platform.ShowWindow(target.Handle, NativeMethods.SW_RESTORE);

        if (IsValid(target))
            platform.SetForeground(target.Handle);

        if (IsForeground(target))
            return ActionResult.Ok();

        logger.LogWarning("Foreground verification failed for window {Handle} in process {ProcessId}",
            target.Handle, target.ProcessId);
        return ActionResult.Fail("Windows did not activate the intended application.");
    }

    public ActionResult ChangeState(WindowTarget target, int state)
    {
        if (!IsValid(target))
            return ActionResult.Fail("The original application window is unavailable.");

        platform.ShowWindow(target.Handle, state);
        return ActionResult.Ok();
    }
}
