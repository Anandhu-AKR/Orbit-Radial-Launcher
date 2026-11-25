using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IActionExecutor
{
    ActionType SupportedType { get; }
    Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default);
}

public interface ITargetedActionExecutor : IActionExecutor
{
    Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct);

    Task<ActionResult> IActionExecutor.ExecuteAsync(OrbitAction action, CancellationToken ct) =>
        Task.FromResult(ActionResult.Fail("This action requires an original application window."));
}

public class ActionResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Output { get; set; }
    public long DurationMs { get; set; }

    public static ActionResult Ok(string? output = null) => new() { Success = true, Output = output };
    public static ActionResult Fail(string error) => new() { Success = false, ErrorMessage = error };
}
