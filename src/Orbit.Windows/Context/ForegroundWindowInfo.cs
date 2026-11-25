namespace Orbit.Windows.Context;

public class ForegroundWindowInfo
{
    public IntPtr Hwnd { get; set; } = IntPtr.Zero;
    public uint ProcessId { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string WindowTitle { get; set; } = string.Empty;
    public int CursorX { get; set; }
    public int CursorY { get; set; }
    public bool IsExcluded { get; set; }
}
