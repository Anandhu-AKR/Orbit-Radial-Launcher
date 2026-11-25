namespace Orbit.Core.Models;

public enum WorkflowStatus
{
    Idle,
    Running,
    Completed,
    Failed,
    Cancelled
}

public class Workflow
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE9D5";
    public string Color { get; set; } = "#6366F1";
    public string ProfileId { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string? HotkeyId { get; set; }
    public List<WorkflowStep> Steps { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
}

public class WorkflowStep
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string WorkflowId { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public ActionType ActionType { get; set; }
    public string? ActionId { get; set; }
    public string Target { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public int DelayAfterMs { get; set; } = 500;
    public bool IsEnabled { get; set; } = true;
    public bool ContinueOnError { get; set; }
}
