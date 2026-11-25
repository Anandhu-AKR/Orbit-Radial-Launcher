using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;

namespace Orbit.Actions.Implementations;

public class LaunchApplicationExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.LaunchApplication;

    public LaunchApplicationExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        using var proc = _processService.LaunchApplication(action.Target, workingDir: action.WorkingDirectory);
        return Task.FromResult(proc != null
            ? ActionResult.Ok($"Launched {action.Target}")
            : ActionResult.Fail($"Failed to launch {action.Target}"));
    }
}

public class LaunchWithArgumentsExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.LaunchWithArguments;

    public LaunchWithArgumentsExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        using var proc = _processService.LaunchApplication(action.Target, action.Arguments, action.WorkingDirectory);
        return Task.FromResult(proc != null
            ? ActionResult.Ok($"Launched {action.Target} {action.Arguments}")
            : ActionResult.Fail($"Failed to launch {action.Target}"));
    }
}

public class OpenWebsiteExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.OpenWebsite;

    public OpenWebsiteExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        var ok = _processService.OpenUrl(action.Target, action.BrowserExecutable, action.Arguments);
        return Task.FromResult(ok ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the website."));
    }
}

public class OpenFileExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.OpenFile;

    public OpenFileExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        var ok = _processService.OpenFile(action.Target);
        return Task.FromResult(ok ? ActionResult.Ok($"Opened {action.Target}") : ActionResult.Fail($"Failed to open {action.Target}"));
    }
}

public class OpenFolderExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.OpenFolder;

    public OpenFolderExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        var ok = _processService.OpenFolder(action.Target);
        return Task.FromResult(ok ? ActionResult.Ok($"Opened {action.Target}") : ActionResult.Fail($"Failed to open {action.Target}"));
    }
}

public class FocusProcessExecutor : IActionExecutor
{
    private readonly ProcessService _processService;
    public ActionType SupportedType => ActionType.FocusProcess;

    public FocusProcessExecutor(ProcessService processService) => _processService = processService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        var ok = _processService.FocusProcess(action.Target);
        return Task.FromResult(ok ? ActionResult.Ok($"Focused {action.Target}") : ActionResult.Fail($"Process {action.Target} not found"));
    }
}

public class ShowNotificationExecutor : IActionExecutor
{
    private readonly INotificationService _notificationService;
    public ActionType SupportedType => ActionType.ShowNotification;

    public ShowNotificationExecutor(INotificationService notificationService) => _notificationService = notificationService;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        _notificationService.ShowInfo(action.Target, action.Name);
        return Task.FromResult(ActionResult.Ok());
    }
}

public class WaitExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.Wait;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        if (int.TryParse(action.Target, out var ms) && ms is >= 0 and <= ActionConfiguration.MaximumWaitMs)
        {
            await Task.Delay(ms, ct);
            return ActionResult.Ok($"Waited {ms}ms");
        }
        return ActionResult.Fail("Invalid wait duration");
    }
}
