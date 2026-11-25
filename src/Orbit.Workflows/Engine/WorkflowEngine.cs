using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Workflows.Engine;

public class WorkflowEngine
{
    private readonly ActionExecutorRegistry _registry;
    private readonly ILogger<WorkflowEngine> _logger;
    private readonly IRepository<ExecutionLog> _logRepo;
    private readonly IRepository<OrbitAction>? _actions;

    public WorkflowEngine(ActionExecutorRegistry registry, ILogger<WorkflowEngine> logger, IRepository<ExecutionLog> logRepo,
        IRepository<OrbitAction>? actions = null)
    {
        _registry = registry;
        _logger = logger;
        _logRepo = logRepo;
        _actions = actions;
    }

    public Task<WorkflowResult> ExecuteAsync(Workflow workflow, CancellationToken ct = default) =>
        ExecuteAsync(workflow, default, ct);

    public async Task<WorkflowResult> ExecuteAsync(Workflow workflow, WindowTarget target, CancellationToken ct = default)
    {
        var result = new WorkflowResult { WorkflowId = workflow.Id, WorkflowName = workflow.Name };
        if (!workflow.IsEnabled)
        {
            result.Status = WorkflowStatus.Failed;
            return result;
        }
        _logger.LogInformation("Starting workflow {WorkflowId}", workflow.Id);

        foreach (var step in workflow.Steps.OrderBy(s => s.StepOrder))
        {
            if (ct.IsCancellationRequested)
            {
                result.Status = WorkflowStatus.Cancelled;
                break;
            }

            if (!step.IsEnabled) continue;

            var stepResult = new StepResult { StepName = step.Name, StepOrder = step.StepOrder };

            try
            {
                var action = step.ActionId == null ? new OrbitAction
                {
                    Name = step.Name,
                    Type = step.ActionType,
                    Target = step.Target,
                    Arguments = step.Arguments
                } : _actions == null ? null : await _actions.GetByIdAsync(step.ActionId);

                var actionResult = action == null ? ActionResult.Fail("The saved action for this step no longer exists.") :
                    await _registry.ExecuteAsync(action, target, ct);
                stepResult.Success = actionResult.Success;
                stepResult.Output = actionResult.Output;
                stepResult.ErrorMessage = actionResult.ErrorMessage;
                stepResult.DurationMs = actionResult.DurationMs;

                await _logRepo.InsertAsync(new ExecutionLog
                {
                    ActionName = step.Name,
                    ActionType = (action?.Type ?? step.ActionType).ToString(),
                    Success = actionResult.Success,
                    ErrorMessage = actionResult.Success ? null : "Action returned a failure.",
                    DurationMs = actionResult.DurationMs
                });

                if (!actionResult.Success && !step.ContinueOnError)
                {
                    result.Status = WorkflowStatus.Failed;
                    result.Steps.Add(stepResult);
                    break;
                }

                if (step.DelayAfterMs > 0)
                    await Task.Delay(step.DelayAfterMs, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                result.Status = WorkflowStatus.Cancelled;
                result.Steps.Add(stepResult);
                break;
            }
            catch (Exception ex)
            {
                stepResult.Success = false;
                stepResult.ErrorMessage = ex.Message;
                if (!step.ContinueOnError)
                {
                    result.Status = WorkflowStatus.Failed;
                    result.Steps.Add(stepResult);
                    break;
                }
            }

            result.Steps.Add(stepResult);
        }

        if (result.Status == WorkflowStatus.Idle)
            result.Status = ct.IsCancellationRequested ? WorkflowStatus.Cancelled : WorkflowStatus.Completed;

        _logger.LogInformation("Workflow {WorkflowId} completed with status {Status}", workflow.Id, result.Status);
        return result;
    }
}

public class WorkflowResult
{
    public string WorkflowId { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;
    public WorkflowStatus Status { get; set; } = WorkflowStatus.Idle;
    public List<StepResult> Steps { get; set; } = new();
}

public class StepResult
{
    public string StepName { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public bool Success { get; set; }
    public string? Output { get; set; }
    public string? ErrorMessage { get; set; }
    public long DurationMs { get; set; }
}
