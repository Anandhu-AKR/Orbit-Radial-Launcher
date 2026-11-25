namespace Orbit.Core.Models;

public class ClipboardEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Content { get; set; } = string.Empty;
    public string Preview { get; set; } = string.Empty;
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
    public bool IsPinned { get; set; }
    public string SourceApplication { get; set; } = string.Empty;
}
