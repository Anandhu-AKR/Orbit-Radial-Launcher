using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Workflows.Engine;
using Xunit;

namespace Orbit.Workflows.Tests;

public sealed class WorkflowRuntimeTests
{
    [Fact]
    public async Task RunsEnabledStepsInOrderAndRedactsPersistedFailures()
    {
        var executor = new FixtureExecutor();
        var logs = new FixtureLogs();
        var workflow = new Workflow
        {
            Steps =
            [
                Step(2, "last"),
                Step(0, "fail", continueOnError: true),
                Step(1, "disabled", enabled: false)
            ]
        };
        var result = await CreateEngine(executor, logs).ExecuteAsync(workflow);
        Assert.Equal(WorkflowStatus.Completed, result.Status);
        Assert.Equal(new[] { "fail", "last" }, executor.Executions);
        Assert.Equal(new[] { false, true }, result.Steps.Select(step => step.Success));
        Assert.Equal("Action returned a failure.", logs.Items[0].ErrorMessage);
    }

    [Fact]
    public async Task CancellationDuringDelayRecordsStepOnceAndStops()
    {
        using var cancellation = new CancellationTokenSource();
        var executor = new FixtureExecutor();
        var logs = new FixtureLogs { AfterInsert = cancellation.Cancel };
        var first = Step(0, "first");
        first.DelayAfterMs = 1000;
        var workflow = new Workflow { Steps = [first, Step(1, "never run")] };

        var result = await CreateEngine(executor, logs).ExecuteAsync(workflow, cancellation.Token);
        Assert.Equal(WorkflowStatus.Cancelled, result.Status);
        Assert.True(Assert.Single(result.Steps).Success);
        Assert.Single(executor.Executions);
        Assert.Single(logs.Items);
    }

    [Fact]
    public async Task DisabledWorkflowIsRejectedBeforeExecution()
    {
        var executor = new FixtureExecutor();
        var workflow = new Workflow { IsEnabled = false, Steps = [Step(0, "never run")] };
        var result = await CreateEngine(executor, new FixtureLogs()).ExecuteAsync(workflow);
        Assert.Equal(WorkflowStatus.Failed, result.Status);
        Assert.Empty(executor.Executions);
    }

    private static WorkflowEngine CreateEngine(FixtureExecutor executor, FixtureLogs logs) =>
        new(new ActionExecutorRegistry([executor], NullLogger<ActionExecutorRegistry>.Instance),
            NullLogger<WorkflowEngine>.Instance, logs);

    private static WorkflowStep Step(int order, string name, bool enabled = true, bool continueOnError = false) =>
        new() { StepOrder = order, Name = name, ActionType = ActionType.Wait, DelayAfterMs = 0,
            IsEnabled = enabled, ContinueOnError = continueOnError };

    private sealed class FixtureExecutor : IActionExecutor
    {
        public ActionType SupportedType => ActionType.Wait;
        internal List<string> Executions { get; } = [];
        public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
        {
            Executions.Add(action.Name);
            return Task.FromResult(action.Name == "fail" ? ActionResult.Fail("synthetic private parameter") : ActionResult.Ok());
        }
    }

    private sealed class FixtureLogs : IRepository<ExecutionLog>
    {
        internal List<ExecutionLog> Items { get; } = [];
        internal Action? AfterInsert { get; init; }
        public Task<bool> InsertAsync(ExecutionLog entity)
        {
            Items.Add(entity);
            AfterInsert?.Invoke();
            return Task.FromResult(true);
        }
        public Task<ExecutionLog?> GetByIdAsync(string id) => throw new NotSupportedException();
        public Task<IReadOnlyList<ExecutionLog>> GetAllAsync() => throw new NotSupportedException();
        public Task<bool> UpdateAsync(ExecutionLog entity) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string id) => throw new NotSupportedException();
    }
}
