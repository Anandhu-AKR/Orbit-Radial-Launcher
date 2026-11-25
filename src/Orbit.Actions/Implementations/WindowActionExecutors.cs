using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.SystemActions;
using Orbit.Windows.Native;
using Orbit.Windows.Windows;

namespace Orbit.Actions.Implementations;

public class MinimizeWindowExecutor(WindowActivationService windows) : ITargetedActionExecutor
{
    public ActionType SupportedType => ActionType.MinimizeWindow;
    public Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(windows.ChangeState(target, NativeMethods.SW_SHOWMINIMIZED));
    }
}

public class MaximizeWindowExecutor(WindowActivationService windows) : ITargetedActionExecutor
{
    public ActionType SupportedType => ActionType.MaximizeWindow;
    public Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(windows.ChangeState(target, NativeMethods.SW_SHOWMAXIMIZED));
    }
}

public class RestoreWindowExecutor(WindowActivationService windows) : ITargetedActionExecutor
{
    public ActionType SupportedType => ActionType.RestoreWindow;
    public Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(windows.ChangeState(target, NativeMethods.SW_RESTORE));
    }
}

public class LockWorkstationExecutor : IActionExecutor
{
    private readonly WindowManager _windowManager;
    public ActionType SupportedType => ActionType.LockWorkstation;
    public LockWorkstationExecutor(WindowManager wm) => _windowManager = wm;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        return Task.FromResult(_windowManager.LockWorkstation() ? ActionResult.Ok("Workstation locked") : ActionResult.Fail("Windows did not lock the workstation."));
    }
}

public class ShowDesktopExecutor : IActionExecutor
{
    private readonly WindowManager _windowManager;
    public ActionType SupportedType => ActionType.ShowDesktop;
    public ShowDesktopExecutor(WindowManager wm) => _windowManager = wm;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        return Task.FromResult(_windowManager.ShowDesktop() ? ActionResult.Ok("Desktop shown") : ActionResult.Fail("Windows could not show the desktop."));
    }
}

public class OpenSettingsExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.OpenSettings;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:") { UseShellExecute = true });
            return Task.FromResult(ActionResult.Ok("Settings opened"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ActionResult.Fail(ex.Message));
        }
    }
}

public class OpenFileExplorerExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.OpenFileExplorer;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { UseShellExecute = true });
            return Task.FromResult(ActionResult.Ok("File Explorer opened"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ActionResult.Fail(ex.Message));
        }
    }
}

public class OpenTaskManagerExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.OpenTaskManager;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
            return Task.FromResult(ActionResult.Ok("Task Manager opened"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ActionResult.Fail(ex.Message));
        }
    }
}

public class LaunchTerminalExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.LaunchTerminal;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "wt.exe",
                Arguments = string.IsNullOrEmpty(action.Target) ? "" : $"-d \"{action.Target}\"",
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);
            return Task.FromResult(ActionResult.Ok("Terminal opened"));
        }
        catch
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute = true });
                return Task.FromResult(ActionResult.Ok("PowerShell opened"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ActionResult.Fail(ex.Message));
            }
        }
    }
}
