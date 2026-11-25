namespace Orbit.Core.Models;

public class ContextCaptureResult
{
    public ContextCaptureStatus Status { get; set; }
    public ContextSnapshot? Snapshot { get; set; }
    public string? ErrorMessage { get; set; }
    public long DurationMs { get; set; }

    public static ContextCaptureResult Success(ContextSnapshot snapshot, long durationMs = 0) =>
        new() { Status = ContextCaptureStatus.Success, Snapshot = snapshot, DurationMs = durationMs };

    public static ContextCaptureResult NoSelection(string source = "", long durationMs = 0) =>
        new() { Status = ContextCaptureStatus.NoSelection, ErrorMessage = "No selection detected", DurationMs = durationMs };

    public static ContextCaptureResult Unsupported(string reason, long durationMs = 0) =>
        new() { Status = ContextCaptureStatus.Unsupported, ErrorMessage = reason, DurationMs = durationMs };

    public static ContextCaptureResult Timeout(long durationMs = 0) =>
        new() { Status = ContextCaptureStatus.Timeout, ErrorMessage = "Context capture timed out", DurationMs = durationMs };

    public static ContextCaptureResult Failed(string error, long durationMs = 0) =>
        new() { Status = ContextCaptureStatus.Failed, ErrorMessage = error, DurationMs = durationMs };
}
