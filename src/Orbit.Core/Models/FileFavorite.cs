namespace Orbit.Core.Models;

public class FileFavorite
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool IsFolder { get; set; }
    public string Category { get; set; } = "General";
    public string IconGlyph { get; set; } = "\uE838";
    public string Color { get; set; } = "#536DFE";
    public bool IsFavorite { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool Exists => IsFolder ? System.IO.Directory.Exists(Path) : System.IO.File.Exists(Path);
}
