namespace Orbit.Core.Models;

public enum InsertionMode
{
    CopyToClipboard,
    PasteToApplication
}

public class Snippet
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE8C8";
    public string Color { get; set; } = "#6366F1";
    public string? HotkeyId { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsPinned { get; set; }
    public bool IsProtected { get; set; }
    public InsertionMode InsertionMode { get; set; } = InsertionMode.PasteToApplication;
    public int UsageCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
}

public class SnippetCategory
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE8D7";
    public string Color { get; set; } = "#6366F1";
    public int SortOrder { get; set; }
    public bool IsBuiltIn { get; set; }
}
