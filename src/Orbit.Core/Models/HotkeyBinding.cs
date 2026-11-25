using System.Text;

namespace Orbit.Core.Models;

[Flags]
public enum ModifierKeys
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8
}

public class HotkeyBinding
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public ModifierKeys Modifiers { get; set; }
    public int VirtualKeyCode { get; set; }
    public string? ActionId { get; set; }
    public string? WorkflowId { get; set; }
    public string? SnippetId { get; set; }
    public string Scope { get; set; } = "Global";
    public bool IsEnabled { get; set; } = true;
    public string ProfileId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = "General";

    public string DisplayString
    {
        get
        {
            var sb = new StringBuilder();
            if (Modifiers.HasFlag(ModifierKeys.Control)) sb.Append("Ctrl + ");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) sb.Append("Alt + ");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) sb.Append("Shift + ");
            if (Modifiers.HasFlag(ModifierKeys.Win)) sb.Append("Win + ");
            sb.Append(KeyName);
            return sb.ToString();
        }
    }

    public string KeyName => ShortcutChord.KeyName(VirtualKeyCode);
}
