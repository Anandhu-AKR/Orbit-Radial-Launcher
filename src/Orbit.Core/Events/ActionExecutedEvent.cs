namespace Orbit.Core.Events;

public class ActionExecutedEvent
{
    public string ActionName { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
