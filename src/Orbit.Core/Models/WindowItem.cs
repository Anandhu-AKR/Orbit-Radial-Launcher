namespace Orbit.Core.Models;

public class WindowItem
{
    public IntPtr Handle { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public uint ProcessId { get; set; }
    public uint ThreadId { get; set; }
    public bool IsMinimized { get; set; }
    public string IconGlyph { get; set; } = "\uE737";
}
