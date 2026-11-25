using Orbit.Core.Interfaces;

namespace Orbit.Core.Models;

public class ContextActionDescriptor
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE7FC";
    public string Color { get; set; } = "#6366F1";
    public ContextType SupportedContext { get; set; }
    public int Order { get; set; }
    public bool IsDestructive { get; set; }
    public bool IsEnabled { get; set; } = true;
    public ActionType ActionType { get; set; }
    public string Target { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;

    public Func<ContextSnapshot, bool>? CanExecute { get; set; }
    public Func<ContextSnapshot, IServiceProvider, Task<ActionResult>>? CustomExecution { get; set; }
}
