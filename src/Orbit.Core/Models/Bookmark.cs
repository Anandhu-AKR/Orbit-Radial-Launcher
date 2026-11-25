namespace Orbit.Core.Models;

public class BookmarkCategory
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE8D7";
    public string Color { get; set; } = "#536DFE";
    public int SortOrder { get; set; }
}

public class Bookmark
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE71B";
    public string Color { get; set; } = "#536DFE";
    public bool IsFavorite { get; set; }
    public int ClickCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
}
