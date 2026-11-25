using Orbit.Core.Models;
using Xunit;

namespace Orbit.Workflows.Tests;

public class WorkflowExecutionTests
{
    [Fact]
    public void Workflow_Initialization_HasValidDefaults()
    {
        var workflow = new Workflow
        {
            Name = "Dev Workflow",
            Steps = new List<WorkflowStep>
            {
                new() { Name = "Step 1", ActionType = ActionType.Wait, Target = "100", StepOrder = 0 },
                new() { Name = "Step 2", ActionType = ActionType.ShowNotification, Target = "Done", StepOrder = 1 }
            }
        };

        Assert.Equal(2, workflow.Steps.Count);
        Assert.Equal(ActionType.Wait, workflow.Steps[0].ActionType);
        Assert.Equal(ActionType.ShowNotification, workflow.Steps[1].ActionType);
    }
}
