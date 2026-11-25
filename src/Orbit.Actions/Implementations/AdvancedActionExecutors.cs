using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;
using Orbit.Windows.Windows;

namespace Orbit.Actions.Implementations;

public class SendKeyboardShortcutExecutor(WindowActivationService windows, KeyboardInputService keyboard,
    WindowEnumerationService? windowList = null)
    : ITargetedActionExecutor
{
    public ActionType SupportedType => ActionType.SendKeyboardShortcut;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string shortcut = string.IsNullOrWhiteSpace(action.Arguments) ? action.Target : action.Arguments;
        var keys = ParseShortcut(shortcut);
        if (!ShortcutChord.IsValid(keys))
            return ActionResult.Fail("The shortcut key combination is invalid.");

        if (!string.IsNullOrEmpty(action.TargetProcess))
        {
            var processName = action.TargetProcess.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ?
                action.TargetProcess[..^4] : action.TargetProcess;
            var candidates = (windowList?.GetOpenWindows("") ?? []).Where(window =>
                string.Equals(window.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                .Select(window => new WindowTarget(window.Handle, window.ProcessId, window.ThreadId))
                .Where(windows.IsValid).ToArray();
            if (!candidates.Contains(target))
            {
                if (candidates.Length != 1)
                    return ActionResult.Fail(candidates.Length == 0 ? "No window matches the configured process." :
                        "Several windows match the configured process. Activate the intended one before invoking Orbit.");
                target = candidates[0];
            }
        }

        if (!windows.IsValid(target))
            return ActionResult.Fail("The intended application window is unavailable.");
        if (action.InputDelayMs is < 0 or > ActionConfiguration.MaximumInputDelayMs)
            return ActionResult.Fail("The configured shortcut delay is invalid.");
        if (action.InputDelayMs > 0)
            await Task.Delay(action.InputDelayMs, ct);

        ct.ThrowIfCancellationRequested();
        var activation = windows.Activate(target);
        return activation.Success ? keyboard.Send(target, keys, ct) : activation;
    }

    public static List<ushort> ParseShortcut(string shortcut) => ShortcutChord.Parse(shortcut);
}

public class RunPowerShellExecutor : IActionExecutor
{
    private readonly ILogger<RunPowerShellExecutor> _logger;
    public ActionType SupportedType => ActionType.RunPowerShell;

    public RunPowerShellExecutor(ILogger<RunPowerShellExecutor> logger)
    {
        _logger = logger;
    }

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        string command = action.Target;
        if (string.IsNullOrWhiteSpace(command))
        {
            return ActionResult.Fail("PowerShell command is empty");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command.Replace("\"", "\\\"")}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return ActionResult.Fail("Failed to start powershell.exe process");

            var outputTask = proc.StandardOutput.ReadToEndAsync(ct);
            var errorTask = proc.StandardError.ReadToEndAsync(ct);

            await proc.WaitForExitAsync(ct);

            string output = await outputTask;
            await errorTask;

            if (proc.ExitCode == 0)
            {
                return ActionResult.Ok(string.IsNullOrWhiteSpace(output) ? "Command completed successfully" : output.Trim());
            }

            _logger.LogWarning("PowerShell exited with code {ExitCode}", proc.ExitCode);
            return ActionResult.Fail($"PowerShell exited with code {proc.ExitCode}.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError("PowerShell execution failed. HResult={HResult}", ex.HResult);
            return ActionResult.Fail("PowerShell could not run the configured command.");
        }
    }
}

public class RunTaskSchedulerExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.RunTaskScheduler;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        string taskName = action.Target;
        if (string.IsNullOrWhiteSpace(taskName))
        {
            return ActionResult.Fail("Scheduled Task name is empty");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/run /tn \"{taskName}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return ActionResult.Fail("Failed to launch schtasks.exe");

            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0
                ? ActionResult.Ok($"Triggered scheduled task {taskName}")
                : ActionResult.Fail($"schtasks exited with code {proc.ExitCode}");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return ActionResult.Fail(ex.Message);
        }
    }
}

public class OpenBookmarkExecutor(IRepository<Bookmark> bookmarks, ProcessService processes) : IActionExecutor
{
    public ActionType SupportedType => ActionType.OpenBookmark;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        // Older definitions stored the URL directly.
        var bookmark = await bookmarks.GetByIdAsync(action.Target);
        var url = bookmark?.Url ?? action.Target;
        ct.ThrowIfCancellationRequested();
        if (ActionConfiguration.Validate(ActionType.OpenWebsite, url, "") != null)
            return ActionResult.Fail("The saved bookmark is missing or its URL is invalid.");
        return processes.OpenUrl(url) ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the bookmark.");
    }
}

public class OpenFavoriteFileExecutor(IRepository<FileFavorite> favorites, ProcessService processes) : IActionExecutor
{
    public ActionType SupportedType => ActionType.OpenFavoriteFile;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        var favorite = await favorites.GetByIdAsync(action.Target);
        var path = favorite?.Path ?? action.Target;
        ct.ThrowIfCancellationRequested();
        var opened = favorite?.IsFolder == true || Directory.Exists(path) ?
            processes.OpenFolder(path) : processes.OpenFile(path);
        return opened ? ActionResult.Ok() : ActionResult.Fail("The saved file or folder is unavailable.");
    }
}
