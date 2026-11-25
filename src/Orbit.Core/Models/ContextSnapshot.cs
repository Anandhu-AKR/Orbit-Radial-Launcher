namespace Orbit.Core.Models;

public class ContextSnapshot
{
    public Guid SessionId { get; set; } = Guid.NewGuid();
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddSeconds(30);

    public ContextType PrimaryContextType { get; set; } = ContextType.None;
    public string ContextSource { get; set; } = string.Empty;

    public IntPtr OriginalForegroundWindowHandle { get; set; } = IntPtr.Zero;
    public uint OriginalProcessId { get; set; }
    public string OriginalProcessName { get; set; } = string.Empty;
    public string ApplicationTitle { get; set; } = string.Empty;

    public double CursorX { get; set; }
    public double CursorY { get; set; }

    public string? SelectedText { get; set; }
    public string? SelectedUrl { get; set; }
    public string? PageTitle { get; set; }

    public IReadOnlyList<string> SelectedFilePaths { get; set; } = Array.Empty<string>();
    public string? SelectedFolderPath { get; set; }

    public double ContextConfidence { get; set; } = 1.0;
    public bool SensitiveContentFlag { get; set; }
    public ContextCaptureStatus ProviderStatus { get; set; } = ContextCaptureStatus.Success;

    public bool IsExpired => DateTime.UtcNow > ExpiresAt;
}
