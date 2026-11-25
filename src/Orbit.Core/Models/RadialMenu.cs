namespace Orbit.Core.Models;

public class RadialMenu
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "Main Menu";
    public int SectorCount { get; set; } = 8;
    public double InnerRadius { get; set; } = 50;
    public double OuterRadius { get; set; } = 180;
    public string ProfileId { get; set; } = string.Empty;
    public string? ParentMenuId { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDefault { get; set; } = true;
    public bool IsSubMenu => !string.IsNullOrEmpty(ParentMenuId);
    public List<RadialSector> Sectors { get; set; } = new();
}

public class RadialSector
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string MenuId { get; set; } = string.Empty;
    public int Index { get; set; }
    public string Label { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE7FC";
    public string Color { get; set; } = "#6366F1";
    public string? ActionId { get; set; }
    public string? WorkflowId { get; set; }
    public string? SubMenuId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool HasAssignment => !string.IsNullOrEmpty(ActionId) ||
        !string.IsNullOrEmpty(WorkflowId) || !string.IsNullOrEmpty(SubMenuId);
}
