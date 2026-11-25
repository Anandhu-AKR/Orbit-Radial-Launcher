using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Actions.ActionRegistry;

public class ActionExecutorRegistry
{
    private readonly Dictionary<ActionType, IActionExecutor> _executors = new();
    private readonly ILogger<ActionExecutorRegistry> _logger;

    public ActionExecutorRegistry(IEnumerable<IActionExecutor> executors, ILogger<ActionExecutorRegistry> logger)
    {
        _logger = logger;
        foreach (var executor in executors)
        {
            _executors[executor.SupportedType] = executor;
            _logger.LogDebug("Registered executor for {Type}", executor.SupportedType);
        }
    }

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default) =>
        ExecuteAsync(action, default, ct);

    public bool Supports(ActionType type) => _executors.ContainsKey(type);

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!action.IsEnabled)
            return ActionResult.Fail("The assigned action is disabled.");
        if (!_executors.TryGetValue(action.Type, out var executor))
        {
            _logger.LogWarning("No executor for action type: {Type}", action.Type);
            return ActionResult.Fail($"No executor registered for action type: {action.Type}");
        }

        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = executor is ITargetedActionExecutor targeted
                ? await targeted.ExecuteAsync(action, target, ct)
                : await executor.ExecuteAsync(action, ct);
            sw.Stop();
            result.DurationMs = sw.ElapsedMilliseconds;
            return result;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Action execution failed: {ActionType}", action.Type);
            return ActionResult.Fail(ex.Message);
        }
    }
}
