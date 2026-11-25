namespace Orbit.Core.Models;

public class ApplicationRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ApplicationName { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string? ProfileId { get; set; }
    public string? RadialMenuId { get; set; }
    public string WindowTitlePattern { get; set; } = string.Empty;
    public int Priority { get; set; } = 100;
    public string IconGlyph { get; set; } = "\uE7AC";
    public bool IsEnabled { get; set; } = true;
}
