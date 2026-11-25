namespace Orbit.Core.Models;

public class Preset
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Author { get; set; } = "Orbit";
    public string Version { get; set; } = "1.0.0";
    public string Category { get; set; } = "General";
    public string IconGlyph { get; set; } = "\uE71D";
    public string Color { get; set; } = "#536DFE";
    public string ContentJson { get; set; } = "{}";
    public bool IsBuiltIn { get; set; }
    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
}
