namespace Orbit.Core.Models;

public class ExecutionLog
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ActionName { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
    public long DurationMs { get; set; }
}
