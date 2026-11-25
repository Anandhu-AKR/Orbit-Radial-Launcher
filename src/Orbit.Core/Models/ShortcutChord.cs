namespace Orbit.Core.Models;

public static class ShortcutChord
{
    public static string KeyName(int key) => key switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)key).ToString(),
        >= 0x70 and <= 0x87 => $"F{key - 0x6F}",
        0x20 => "Space", 0x0D => "Enter", 0x1B => "Escape", 0x09 => "Tab", 0x08 => "Backspace",
        0x2E => "Delete", 0x2D => "Insert", 0x24 => "Home", 0x23 => "End",
        0x21 => "PageUp", 0x22 => "PageDown", 0x25 => "Left", 0x26 => "Up", 0x27 => "Right",
        0x28 => "Down", 0xC0 => "`",
        _ => $"Key{key}"
    };

    public static List<ushort> Parse(string shortcut)
    {
        var parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var keys = new List<ushort>();

        foreach (var p in parts)
        {
            ushort vk = p.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => 0x11,
                "ALT" or "MENU" => 0x12,
                "SHIFT" => 0x10,
                "WIN" or "WINDOWS" => 0x5B,
                "SPACE" => 0x20,
                "ENTER" or "RETURN" => 0x0D,
                "TAB" => 0x09,
                "ESC" or "ESCAPE" => 0x1B,
                "BACKSPACE" or "BACK" => 0x08,
                "DELETE" or "DEL" => 0x2E,
                "INSERT" or "INS" => 0x2D,
                "HOME" => 0x24,
                "END" => 0x23,
                "PAGEUP" => 0x21,
                "PAGEDOWN" => 0x22,
                "UP" => 0x26,
                "DOWN" => 0x28,
                "LEFT" => 0x25,
                "RIGHT" => 0x27,
                "F1" => 0x70,
                "F2" => 0x71,
                "F3" => 0x72,
                "F4" => 0x73,
                "F5" => 0x74,
                "F6" => 0x75,
                "F7" => 0x76,
                "F8" => 0x77,
                "F9" => 0x78,
                "F10" => 0x79,
                "F11" => 0x7A,
                "F12" => 0x7B,
                "F13" => 0x7C,
                "F14" => 0x7D,
                "F15" => 0x7E,
                "F16" => 0x7F,
                "F17" => 0x80,
                "F18" => 0x81,
                "F19" => 0x82,
                "F20" => 0x83,
                "F21" => 0x84,
                "F22" => 0x85,
                "F23" => 0x86,
                "F24" => 0x87,
                "`" => 0xC0,
                _ => p.Length == 1 && char.IsAsciiLetterOrDigit(p[0]) ? char.ToUpperInvariant(p[0]) : (ushort)0
            };

            if (vk == 0 || vk > 0xFE) return [];
            keys.Add(vk);
        }

        return keys;
    }

    public static bool IsValid(IReadOnlyCollection<ushort> keys) =>
        keys.Count(key => key is not (0x10 or 0x11 or 0x12 or 0x5B)) == 1 &&
        keys.Distinct().Count() == keys.Count;
}
