using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Presets;

public sealed record PresetPreview(string MenuName, IReadOnlyList<PresetPreviewItem> Items, string? Error)
{
    public bool CanInstall => Error == null;
}

public sealed record PresetPreviewItem(string Label, string Action, string Target, string Arguments, bool Available);

internal sealed record PresetDocument(RadialMenu Menu, IReadOnlyList<OrbitAction> Actions, PresetPreview Preview)
{
    private const int MaximumDocumentLength = 64 * 1024;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        MaxDepth = 8,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static PresetDocument Parse(Preset preset)
    {
        if (preset.ContentJson.Length > MaximumDocumentLength)
            throw new FormatException("The preset is too large.");

        var payload = JsonSerializer.Deserialize<MenuPayload>(preset.ContentJson, Options);
        if (payload == null || payload.SchemaVersion is not (null or 1))
            throw new FormatException("This preset format is unsupported.");

        var sectors = payload.Sectors;
        if (sectors == null || sectors.Count is not (4 or 6 or 8 or 10 or 12) ||
            (payload.SectorCount.HasValue && payload.SectorCount != sectors.Count))
            throw new FormatException("A preset must contain 4, 6, 8, 10 or 12 sectors and match its declared count.");

        var menu = new RadialMenu
        {
            Name = Label(payload.Name),
            Description = preset.Description,
            SectorCount = sectors.Count,
            IsDefault = false
        };
        var actions = new List<OrbitAction>();
        var preview = new List<PresetPreviewItem>();
        for (int index = 0; index < sectors.Count; index++)
        {
            var sector = sectors[index];
            if (sector == null || sector.Index != index)
                throw new FormatException("Preset sector indices must be consecutive and ordered from zero.");

            string label = Label(sector.Label);
            string glyph = sector.IconGlyph ?? "\uE7FC";
            string color = sector.Color ?? "#536DFE";
            if (glyph.Length > 16 || glyph.Any(char.IsControl) || color.Length is not (7 or 9) ||
                color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
                throw new FormatException("A sector icon or color is invalid.");

            if (!Enum.TryParse<ActionType>(sector.ActionType, ignoreCase: true, out var type) ||
                !string.Equals(Enum.GetName(type), sector.ActionType, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("A sector uses an unknown action type.");

            string target = Value(sector.Target, 2048);
            string arguments = Value(sector.Arguments, 4096);
            if (preset.IsBuiltIn && type == ActionType.LaunchTerminal && target == "wt.exe")
                target = ""; // Legacy built-ins wrote the executable name into the directory field.

            bool unavailable = preset.IsBuiltIn && type is ActionType.VolumeDown or ActionType.VolumeUp or ActionType.VolumeMute;
            var item = new RadialSector
            {
                MenuId = menu.Id, Index = index, Label = label, IconGlyph = glyph, Color = color, IsEnabled = !unavailable
            };
            if (!unavailable)
            {
                ValidateAction(type, target, arguments);
                var action = new OrbitAction
                {
                    Name = label, Type = type, Target = target, Arguments = arguments,
                    IconGlyph = glyph, Color = color, CategoryName = preset.Category
                };
                actions.Add(action);
                item.ActionId = action.Id;
            }
            menu.Sectors.Add(item);
            preview.Add(new PresetPreviewItem(label, type.ToString(), target, arguments, !unavailable));
        }
        return new PresetDocument(menu, actions, new PresetPreview(menu.Name, preview, null));
    }

    private static string Label(string? value)
    {
        var label = Value(value, 120);
        return string.IsNullOrWhiteSpace(label) ? throw new FormatException("Each menu and sector needs a name.") : label;
    }

    private static string Value(string? value, int maxLength)
    {
        value ??= "";
        if (value.Length > maxLength || value.Any(char.IsControl))
            throw new FormatException("A preset field exceeds its length limit or contains a control character.");
        return value;
    }

    private static void ValidateAction(ActionType type, string target, string arguments)
    {
        bool valid = type switch
        {
            ActionType.OpenWebsite => Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
                uri.Scheme is "https" or "http" && uri.Host.Length > 0 && uri.UserInfo.Length == 0 && arguments.Length == 0,
            ActionType.LaunchApplication or ActionType.LaunchWithArguments =>
                IsExecutable(target) && (type == ActionType.LaunchWithArguments || arguments.Length == 0),
            ActionType.OpenFile or ActionType.OpenFolder => IsPath(target) && arguments.Length == 0,
            ActionType.LaunchTerminal => (target.Length == 0 || IsPath(target)) && arguments.Length == 0,
            ActionType.SendKeyboardShortcut => (arguments.Length == 0 ? target : arguments) is { Length: > 0 and <= 100 },
            ActionType.ShowNotification => target.Length is > 0 and <= 240 && arguments.Length == 0,
            ActionType.MinimizeWindow or ActionType.MaximizeWindow or ActionType.RestoreWindow or
            ActionType.LockWorkstation or ActionType.ShowDesktop or ActionType.OpenSettings or
            ActionType.OpenFileExplorer or ActionType.OpenTaskManager => target.Length == 0 && arguments.Length == 0,
            _ => false
        };
        if (!valid || ActionConfiguration.Validate(type, target, arguments) != null)
            throw new FormatException("A sector uses an unsupported action or invalid parameters.");
    }

    private static bool IsPath(string target) => target.Length != 0 &&
        target.IndexOfAny(['"', '*', '?', '<', '>', '|']) < 0 && Path.IsPathFullyQualified(target);

    private static bool IsExecutable(string target) =>
        IsPath(target) && string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase) ||
        target.Length > 0 && target.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') &&
        (Path.GetExtension(target).Length == 0 ||
         string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase));

    private sealed class MenuPayload
    {
        public int? SchemaVersion { get; init; }
        public string? Name { get; init; }
        public int? SectorCount { get; init; }
        public List<SectorPayload?>? Sectors { get; init; }
    }

    private sealed class SectorPayload
    {
        public int? Index { get; init; }
        public string? Label { get; init; }
        public string? IconGlyph { get; init; }
        public string? Color { get; init; }
        public string? ActionType { get; init; }
        public string? Target { get; init; }
        public string? Arguments { get; init; }
    }
}
