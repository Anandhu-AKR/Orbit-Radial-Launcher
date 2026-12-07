using System.Data;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Actions.Tools;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;

namespace Orbit.Actions.Context;

public partial class ContextActionRegistry
{
    private static readonly JsonSerializerOptions IndentedJsonOptions = new() { WriteIndented = true };
    private readonly List<ContextActionDescriptor> _descriptors = new();
    private readonly ILogger<ContextActionRegistry> _logger;
    private IReadOnlyList<ContextActionDescriptor>? _configurableCache;

    [GeneratedRegex(@"^[\d\.\+\-\*\/\(\)\s]+$")]
    private static partial Regex MathExprRegex();

    [GeneratedRegex(@"^#?([0-9a-fA-F]{6})$")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase)]
    private static partial Regex RgbColorRegex();

    [GeneratedRegex(@"^\d{10}(\d{3})?$")]
    private static partial Regex EpochRegex();

    [GeneratedRegex(@"^[A-Za-z0-9+/]+={0,2}$")]
    private static partial Regex Base64Regex();

    [GeneratedRegex(@"%[0-9A-Fa-f]{2}")]
    private static partial Regex PercentEncodedRegex();

    [GeneratedRegex(@"[\r\n\t]+")]
    private static partial Regex NewlineTabRegex();

    [GeneratedRegex(@"[ \t]+")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"\r?\n[ \t]+")]
    private static partial Regex LeadingLineSpaceRegex();

    public ContextActionRegistry(ILogger<ContextActionRegistry> logger)
    {
        _logger = logger;
        RegisterDefaultContextActions();
    }

    public void RegisterAction(ContextActionDescriptor descriptor)
    {
        _descriptors.Add(descriptor);
        _configurableCache = null;
    }

    public IReadOnlyList<ContextActionDescriptor> GetConfigurableActions() =>
        _configurableCache ??= _descriptors.Where(action => action.IsEnabled).OrderBy(action => action.Order).ToArray();

    public IReadOnlyList<ContextActionDescriptor> GetActionsForContext(
        ContextSnapshot snapshot, GlassPreferences? preferences = null)
    {
        if (snapshot == null || snapshot.PrimaryContextType == ContextType.None)
        {
            return Array.Empty<ContextActionDescriptor>();
        }

        var hidden = (preferences?.HiddenContextActions ?? []).ToHashSet(StringComparer.Ordinal);
        return OrderActions(GetCompatibleActions(snapshot).Where(action => !hidden.Contains(action.Id)),
            preferences?.ContextActionOrder ?? []);
    }

    public IReadOnlyList<ContextActionDescriptor> GetCompatibleActions(ContextSnapshot snapshot) =>
        GetConfigurableActions().Where(action => action.SupportedContext == snapshot.PrimaryContextType &&
            (action.CanExecute?.Invoke(snapshot) ?? true)).ToArray();

    public static IReadOnlyList<ContextActionDescriptor> OrderActions(
        IEnumerable<ContextActionDescriptor> actions, IReadOnlyList<string> order)
    {
        if (order.Count == 0)
        {
            return actions
                .OrderBy(action => action.SupportedContext == ContextType.TextSelection && action.CanExecute != null ? 0 : 1)
                .ThenBy(action => action.Order)
                .ToArray();
        }

        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < order.Count; i++)
            ranks.TryAdd(order[i], i);
        return actions.OrderBy(action => ranks.GetValueOrDefault(action.Id, int.MaxValue))
            .ThenBy(action => action.Order).ToArray();
    }

    private void RegisterDefaultContextActions()
    {
        // =====================================================================
        // TEXT SELECTION ACTIONS
        // =====================================================================

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.save_snippet",
            Name = "Save as Snippet",
            Description = "Save selected text into Quick Text",
            IconGlyph = "\uE8C8",
            Color = "#6366F1",
            SupportedContext = ContextType.TextSelection,
            Order = 0,
            CustomExecution = async (snap, sp) =>
            {
                var snippetRepo = sp.GetRequiredService<ISnippetRepository>();
                var notif = sp.GetRequiredService<INotificationService>();

                string text = snap.SelectedText ?? "";
                string title = text.Length > 25 ? text.Substring(0, 25).Trim() + "..." : text;
                title = NewlineTabRegex().Replace(title, " ");

                var snippet = new Snippet
                {
                    Title = string.IsNullOrWhiteSpace(title) ? "Captured Snippet" : title,
                    Content = text,
                    Tags = "captured,context",
                    CreatedAt = DateTime.UtcNow,
                    ModifiedAt = DateTime.UtcNow
                };

                if (!await snippetRepo.InsertAsync(snippet)) return ActionResult.Fail("Could not save the selection.");
                notif.ShowSuccess("Saved the selection to Quick Text.");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.copy_plain",
            Name = "Copy Plain Text",
            Description = "Copy cleaned text to clipboard",
            IconGlyph = "\uE8C8",
            Color = "#10B981",
            SupportedContext = ContextType.TextSelection,
            Order = 1,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string text = snap.SelectedText ?? "";
                await clip.SetTextAsync(text);
                notif.ShowSuccess($"Copied {text.Length} characters to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.search_online",
            Name = "Search Online",
            Description = "Search selected query on the web",
            IconGlyph = "\uE721",
            Color = "#3B82F6",
            SupportedContext = ContextType.TextSelection,
            Order = 2,
            CustomExecution = (snap, sp) =>
            {
                var proc = sp.GetRequiredService<ProcessService>();
                string text = snap.SelectedText ?? "";
                string encoded = Uri.EscapeDataString(text);
                return Task.FromResult(proc.OpenUrl($"https://www.google.com/search?q={encoded}")
                    ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the search page."));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.uppercase",
            Name = "UPPERCASE",
            Description = "Convert text to uppercase and copy",
            IconGlyph = "\uE8D2",
            Color = "#8B5CF6",
            SupportedContext = ContextType.TextSelection,
            Order = 3,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string result = (snap.SelectedText ?? "").ToUpperInvariant();
                await clip.SetTextAsync(result);
                notif.ShowSuccess("Copied uppercase text to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.lowercase",
            Name = "lowercase",
            Description = "Convert text to lowercase and copy",
            IconGlyph = "\uE8D2",
            Color = "#EC4899",
            SupportedContext = ContextType.TextSelection,
            Order = 4,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string result = (snap.SelectedText ?? "").ToLowerInvariant();
                await clip.SetTextAsync(result);
                notif.ShowSuccess("Copied lowercase text to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.titlecase",
            Name = "Title Case",
            Description = "Capitalize each word and copy",
            IconGlyph = "\uE8D2",
            Color = "#F59E0B",
            SupportedContext = ContextType.TextSelection,
            Order = 5,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string result = CultureInfo.CurrentCulture.TextInfo.ToTitleCase((snap.SelectedText ?? "").ToLower());
                await clip.SetTextAsync(result);
                notif.ShowSuccess("Copied Title Case text to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.normalize_spaces",
            Name = "Remove Extra Spaces",
            Description = "Collapse multiple spaces into single spaces",
            IconGlyph = "\uE71D",
            Color = "#64748B",
            SupportedContext = ContextType.TextSelection,
            Order = 6,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string text = snap.SelectedText ?? "";
                string cleaned = MultiSpaceRegex().Replace(text, " ");
                cleaned = LeadingLineSpaceRegex().Replace(cleaned, Environment.NewLine);
                await clip.SetTextAsync(cleaned.Trim());
                notif.ShowSuccess("Normalized whitespace and copied");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.count",
            Name = "Count Words & Chars",
            Description = "Calculate word and character count",
            IconGlyph = "\uE946",
            Color = "#14B8A6",
            SupportedContext = ContextType.TextSelection,
            Order = 7,
            CustomExecution = (snap, sp) =>
            {
                var notif = sp.GetRequiredService<INotificationService>();
                string text = snap.SelectedText ?? "";
                int chars = text.Length;
                int words = text.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
                int lines = text.Split('\n').Length;
                notif.ShowInfo($"Words: {words:N0} | Characters: {chars:N0} | Lines: {lines:N0}", "Text Statistics");
                return Task.FromResult(ActionResult.Ok());
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.paste_replace",
            Name = "Paste & Replace",
            Description = "Replace selected text with current clipboard content",
            IconGlyph = "\uE77F",
            Color = "#0EA5E9",
            SupportedContext = ContextType.TextSelection,
            Order = 8,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var current = await clip.GetTextAsync();
                if (string.IsNullOrEmpty(current))
                    return ActionResult.Fail("Clipboard has no text to paste.");
                return await clip.PasteAsync(current, new WindowTarget(snap.OriginalForegroundWindowHandle, snap.OriginalProcessId, 0));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.wrap_quotes",
            Name = "Wrap in Quotes",
            Description = "Wrap selected text in quotes and paste in-place",
            IconGlyph = "\uE8D2",
            Color = "#A855F7",
            SupportedContext = ContextType.TextSelection,
            Order = 9,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                return await clip.PasteAsync($"\"{snap.SelectedText ?? ""}\"", new WindowTarget(snap.OriginalForegroundWindowHandle, snap.OriginalProcessId, 0));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.uppercase_paste",
            Name = "UPPER (Paste)",
            Description = "Convert selected text to uppercase and paste in-place",
            IconGlyph = "\uE8E8",
            Color = "#8B5CF6",
            SupportedContext = ContextType.TextSelection,
            Order = 10,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                return await clip.PasteAsync((snap.SelectedText ?? "").ToUpperInvariant(), new WindowTarget(snap.OriginalForegroundWindowHandle, snap.OriginalProcessId, 0));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.eval_math",
            Name = "Calculate Math",
            Description = "Evaluate selected math expression and copy result",
            IconGlyph = "\uE8EF",
            Color = "#22C55E",
            SupportedContext = ContextType.TextSelection,
            Order = 11,
            CanExecute = snap => TryEvaluateMath(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryEvaluateMath(snap.SelectedText, out var result))
                    return ActionResult.Fail("Could not evaluate expression.");
                var clip = sp.GetRequiredService<IClipboardService>();
                await clip.SetTextAsync(result);
                sp.GetRequiredService<INotificationService>().ShowSuccess($"Result: {result} (copied)", "Calculator");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.jwt_decode",
            Name = "Decode JWT",
            Description = "Decode JWT header and payload JSON and copy",
            IconGlyph = "\uE72E",
            Color = "#F59E0B",
            SupportedContext = ContextType.TextSelection,
            Order = 16,
            CanExecute = snap => TryDecodeJwt(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryDecodeJwt(snap.SelectedText, out var decoded))
                    return ActionResult.Fail("Selection is not a valid JWT.");
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(decoded);
                sp.GetRequiredService<INotificationService>().ShowSuccess("Decoded JWT copied to clipboard", "JWT Inspector");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.base64",
            Name = "Base64 ↔ Text",
            Description = "Decode Base64 to text or encode plain text to Base64",
            IconGlyph = "\uE943",
            Color = "#6366F1",
            SupportedContext = ContextType.TextSelection,
            Order = 17,
            CanExecute = snap => TryTransformBase64(snap.SelectedText, out _, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryTransformBase64(snap.SelectedText, out var output, out bool decoded))
                    return ActionResult.Fail("Could not transform Base64.");
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(output);
                sp.GetRequiredService<INotificationService>().ShowSuccess(
                    decoded ? "Decoded Base64 copied" : "Encoded Base64 copied", "Base64");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.url_decode",
            Name = "URL Decode",
            Description = "Decode percent-encoded URL text and copy",
            IconGlyph = "\uE71B",
            Color = "#06B6D4",
            SupportedContext = ContextType.TextSelection,
            Order = 18,
            CanExecute = snap => !string.IsNullOrWhiteSpace(snap.SelectedText) && PercentEncodedRegex().IsMatch(snap.SelectedText),
            CustomExecution = async (snap, sp) =>
            {
                var decoded = Uri.UnescapeDataString((snap.SelectedText ?? "").Trim());
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(decoded);
                sp.GetRequiredService<INotificationService>().ShowSuccess("Decoded URL text copied", "URL Decode");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.base_convert",
            Name = "Dec / Hex / Bin",
            Description = "Convert integer or hex/binary literal across bases and copy",
            IconGlyph = "\uE8EF",
            Color = "#10B981",
            SupportedContext = ContextType.TextSelection,
            Order = 19,
            CanExecute = snap => EngineeringToolkit.TryFormatNumberBases(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!EngineeringToolkit.TryFormatNumberBases(snap.SelectedText, out var formatted))
                    return ActionResult.Fail("Selection is not a valid integer, 0x hex, or 0b binary literal.");
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(formatted);
                sp.GetRequiredService<INotificationService>().ShowSuccess(formatted, "Base Converter");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.convert_color",
            Name = "Hex ↔ RGB",
            Description = "Convert selected color between Hex and RGB",
            IconGlyph = "\uE790",
            Color = "#F43F5E",
            SupportedContext = ContextType.TextSelection,
            Order = 12,
            CanExecute = snap => TryConvertColor(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryConvertColor(snap.SelectedText, out var converted))
                    return ActionResult.Fail("Could not parse color.");
                var clip = sp.GetRequiredService<IClipboardService>();
                await clip.SetTextAsync(converted);
                sp.GetRequiredService<INotificationService>().ShowSuccess($"Converted: {converted} (copied)", "Color");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.convert_time",
            Name = "Convert Epoch",
            Description = "Convert selected Unix timestamp to local date and time",
            IconGlyph = "\uE823",
            Color = "#06B6D4",
            SupportedContext = ContextType.TextSelection,
            Order = 13,
            CanExecute = snap => TryConvertTimestamp(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryConvertTimestamp(snap.SelectedText, out var formatted))
                    return ActionResult.Fail("Could not parse timestamp.");
                var clip = sp.GetRequiredService<IClipboardService>();
                await clip.SetTextAsync(formatted);
                sp.GetRequiredService<INotificationService>().ShowSuccess($"{formatted} (copied)", "Timestamp");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.format_json",
            Name = "Prettify JSON",
            Description = "Format selected JSON with indentation and copy",
            IconGlyph = "\uE943",
            Color = "#EAB308",
            SupportedContext = ContextType.TextSelection,
            Order = 14,
            CanExecute = snap => TryFormatJson(snap.SelectedText, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryFormatJson(snap.SelectedText, out var pretty))
                    return ActionResult.Fail("Selection is not valid JSON.");
                var clip = sp.GetRequiredService<IClipboardService>();
                await clip.SetTextAsync(pretty);
                sp.GetRequiredService<INotificationService>().ShowSuccess("Formatted JSON copied to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.text.open_path",
            Name = "Open Path",
            Description = "Open selected file or folder path in Explorer",
            IconGlyph = "\uE838",
            Color = "#F97316",
            SupportedContext = ContextType.TextSelection,
            Order = 15,
            CanExecute = snap => TryResolveExistingPath(snap.SelectedText, out _, out _),
            CustomExecution = (snap, sp) =>
            {
                if (!TryResolveExistingPath(snap.SelectedText, out var path, out var isDir))
                    return Task.FromResult(ActionResult.Fail("Path does not exist."));
                var proc = sp.GetRequiredService<ProcessService>();
                var ok = isDir ? proc.OpenFolder(path) : proc.OpenFile(path);
                return Task.FromResult(ok ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the path."));
            }
        });

        // =====================================================================
        // URL ACTIONS
        // =====================================================================

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.url.copy",
            Name = "Copy URL",
            Description = "Copy web link to clipboard",
            IconGlyph = "\uE71B",
            Color = "#10B981",
            SupportedContext = ContextType.Url,
            Order = 0,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string url = snap.SelectedUrl ?? snap.SelectedText ?? "";
                await clip.SetTextAsync(url);
                notif.ShowSuccess("Copied URL to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.url.open",
            Name = "Open in Browser",
            Description = "Launch link in default web browser",
            IconGlyph = "\uE774",
            Color = "#3B82F6",
            SupportedContext = ContextType.Url,
            Order = 1,
            CustomExecution = (snap, sp) =>
            {
                var proc = sp.GetRequiredService<ProcessService>();
                string url = snap.SelectedUrl ?? snap.SelectedText ?? "";
                return Task.FromResult(proc.OpenUrl(url)
                    ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the selected URL."));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.url.save_snippet",
            Name = "Save Bookmark",
            Description = "Save the selected URL as a bookmark",
            IconGlyph = "\uE8A5",
            Color = "#6366F1",
            SupportedContext = ContextType.Url,
            Order = 2,
            CustomExecution = async (snap, sp) =>
            {
                var repository = sp.GetRequiredService<IRepository<Bookmark>>();
                var notif = sp.GetRequiredService<INotificationService>();
                string url = snap.SelectedUrl ?? snap.SelectedText ?? "";
                if (ActionConfiguration.Validate(ActionType.OpenWebsite, url, "") != null ||
                    !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                    return ActionResult.Fail("The selected URL is invalid.");

                if (!await repository.InsertAsync(new Bookmark { Title = uri.Host, Url = uri.AbsoluteUri }))
                    return ActionResult.Fail("Could not save the bookmark.");
                notif.ShowSuccess("Bookmark saved.");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.url.clean_copy",
            Name = "Copy Clean URL",
            Description = "Strip UTM and tracking parameters",
            IconGlyph = "\uE894",
            Color = "#8B5CF6",
            SupportedContext = ContextType.Url,
            Order = 3,
            CustomExecution = async (snap, sp) =>
            {
                var classifier = sp.GetRequiredService<IContextClassifier>();
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string url = snap.SelectedUrl ?? snap.SelectedText ?? "";
                string clean = classifier.SanitizeUrl(url);
                await clip.SetTextAsync(clean);
                notif.ShowSuccess("Copied clean URL (tracking parameters removed)");
                return ActionResult.Ok();
            }
        });

        // =====================================================================
        // FILE SELECTION ACTIONS
        // =====================================================================

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.copy_paths",
            Name = "Copy File Paths",
            Description = "Copy full absolute file paths to clipboard",
            IconGlyph = "\uE8C8",
            Color = "#10B981",
            SupportedContext = ContextType.FileSelection,
            Order = 0,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string paths = string.Join(Environment.NewLine, snap.SelectedFilePaths);
                await clip.SetTextAsync(paths);
                notif.ShowSuccess($"Copied {snap.SelectedFilePaths.Count} path(s) to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.copy_names",
            Name = "Copy Filenames",
            Description = "Copy file names without directory paths",
            IconGlyph = "\uE8AC",
            Color = "#3B82F6",
            SupportedContext = ContextType.FileSelection,
            Order = 1,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                var names = snap.SelectedFilePaths.Select(Path.GetFileName);
                await clip.SetTextAsync(string.Join(Environment.NewLine, names));
                notif.ShowSuccess($"Copied {snap.SelectedFilePaths.Count} filename(s) to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.open_folder",
            Name = "Open Folder",
            Description = "Open containing directory in File Explorer",
            IconGlyph = "\uE838",
            Color = "#F59E0B",
            SupportedContext = ContextType.FileSelection,
            Order = 2,
            CustomExecution = (snap, sp) =>
            {
                var proc = sp.GetRequiredService<ProcessService>();
                string first = snap.SelectedFilePaths.FirstOrDefault() ?? "";
                string? dir = Directory.Exists(first) ? first : Path.GetDirectoryName(first);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    return Task.FromResult(proc.OpenFolder(dir)
                        ? ActionResult.Ok() : ActionResult.Fail("Windows could not open the folder."));
                }
                return Task.FromResult(ActionResult.Fail("Folder not found"));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.open_terminal",
            Name = "Terminal Here",
            Description = "Open terminal prompt in selected directory",
            IconGlyph = "\uE756",
            Color = "#6366F1",
            SupportedContext = ContextType.FileSelection,
            Order = 3,
            CustomExecution = (snap, sp) =>
            {
                var proc = sp.GetRequiredService<ProcessService>();
                string first = snap.SelectedFilePaths.FirstOrDefault() ?? "";
                string? dir = Directory.Exists(first) ? first : Path.GetDirectoryName(first);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    return Task.FromResult(ActionResult.Fail("The terminal directory is unavailable."));
                using var terminal = proc.LaunchApplication("wt.exe", $"-d \"{dir}\"");
                return Task.FromResult(terminal != null ? ActionResult.Ok() : ActionResult.Fail("Windows Terminal did not start."));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.sha256",
            Name = "Calculate SHA-256",
            Description = "Compute file hash and copy to clipboard",
            IconGlyph = "\uE9D5",
            Color = "#8B5CF6",
            SupportedContext = ContextType.FileSelection,
            Order = 4,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string first = snap.SelectedFilePaths.FirstOrDefault() ?? "";

                if (string.IsNullOrEmpty(first) || !File.Exists(first))
                {
                    return ActionResult.Fail("File does not exist");
                }

                try
                {
                    using var stream = File.OpenRead(first);
                    using var sha = SHA256.Create();
                    byte[] hash = await sha.ComputeHashAsync(stream);
                    string hashStr = Convert.ToHexString(hash).ToLowerInvariant();
                    await clip.SetTextAsync(hashStr);
                    notif.ShowSuccess($"SHA-256: {hashStr.Substring(0, 16)}... (Copied to clipboard)");
                    return ActionResult.Ok();
                }
                catch (Exception ex)
                {
                    notif.ShowError($"Hash calculation error: {ex.Message}");
                    return ActionResult.Fail(ex.Message);
                }
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.details",
            Name = "Copy File Details",
            Description = "Copy size and timestamps of selected files",
            IconGlyph = "\uE946",
            Color = "#EC4899",
            SupportedContext = ContextType.FileSelection,
            Order = 5,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                var sb = new StringBuilder();

                foreach (var path in snap.SelectedFilePaths)
                {
                    if (File.Exists(path))
                    {
                        var fi = new FileInfo(path);
                        sb.AppendLine($"{fi.Name} | {fi.Length / 1024.0:N1} KB | Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
                    }
                    else if (Directory.Exists(path))
                    {
                        var di = new DirectoryInfo(path);
                        sb.AppendLine($"[Folder] {di.Name} | Modified: {di.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
                    }
                }

                await clip.SetTextAsync(sb.ToString().Trim());
                notif.ShowSuccess("Copied file details to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.total_size",
            Name = "Total Size",
            Description = "Calculate combined size of selected files and copy",
            IconGlyph = "\uE946",
            Color = "#06B6D4",
            SupportedContext = ContextType.FileSelection,
            Order = 6,
            CanExecute = snap => snap.SelectedFilePaths.Any(File.Exists),
            CustomExecution = async (snap, sp) =>
            {
                long total = snap.SelectedFilePaths.Where(File.Exists).Sum(p => new FileInfo(p).Length);
                string formatted = FormatByteSize(total);
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(formatted);
                sp.GetRequiredService<INotificationService>().ShowSuccess($"{formatted} ({snap.SelectedFilePaths.Count} item(s))", "File Size");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.zip_create",
            Name = "Create ZIP",
            Description = "Archive selected files into a new ZIP without altering originals",
            IconGlyph = "\uE8F1",
            Color = "#6366F1",
            SupportedContext = ContextType.FileSelection,
            Order = 7,
            CanExecute = snap => snap.SelectedFilePaths.Any(File.Exists),
            CustomExecution = (snap, sp) =>
            {
                try
                {
                    var files = snap.SelectedFilePaths.Where(File.Exists).ToArray();
                    if (files.Length == 0) return Task.FromResult(ActionResult.Fail("No files selected."));
                    var dir = Path.GetDirectoryName(files[0])!;
                    var baseName = files.Length == 1 ? Path.GetFileNameWithoutExtension(files[0]) : "Orbit-Archive";
                    var zipPath = Path.Combine(dir, $"{baseName}.zip");
                    int n = 2;
                    while (File.Exists(zipPath))
                        zipPath = Path.Combine(dir, $"{baseName} ({n++}).zip");

                    using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
                    foreach (var file in files)
                        archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Optimal);

                    sp.GetRequiredService<INotificationService>().ShowSuccess($"Created {Path.GetFileName(zipPath)}", "Archive");
                    return Task.FromResult(ActionResult.Ok());
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return Task.FromResult(ActionResult.Fail("Could not create ZIP archive."));
                }
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.zip_extract",
            Name = "Extract ZIP",
            Description = "Safely extract ZIP archive into a new folder",
            IconGlyph = "\uE8B7",
            Color = "#10B981",
            SupportedContext = ContextType.FileSelection,
            Order = 8,
            CanExecute = snap => snap.SelectedFilePaths.Count == 1 &&
                File.Exists(snap.SelectedFilePaths[0]) &&
                string.Equals(Path.GetExtension(snap.SelectedFilePaths[0]), ".zip", StringComparison.OrdinalIgnoreCase),
            CustomExecution = (snap, sp) =>
            {
                try
                {
                    var zipPath = snap.SelectedFilePaths[0];
                    var parent = Path.GetDirectoryName(zipPath)!;
                    var destBase = Path.Combine(parent, Path.GetFileNameWithoutExtension(zipPath));
                    var destDir = destBase;
                    int n = 2;
                    while (Directory.Exists(destDir))
                        destDir = $"{destBase} ({n++})";

                    Directory.CreateDirectory(destDir);
                    var fullDest = Path.GetFullPath(destDir) + Path.DirectorySeparatorChar;
                    long totalExtracted = 0;
                    const long MaxExtractBytes = 512L * 1024 * 1024;

                    using var archive = ZipFile.OpenRead(zipPath);
                    foreach (var entry in archive.Entries)
                    {
                        var targetPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                        if (!targetPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase))
                            return Task.FromResult(ActionResult.Fail("Blocked unsafe archive path traversal."));
                        totalExtracted += entry.Length;
                        if (totalExtracted > MaxExtractBytes)
                            return Task.FromResult(ActionResult.Fail("Archive exceeds 512 MB safety limit."));
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            Directory.CreateDirectory(targetPath);
                            continue;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                        entry.ExtractToFile(targetPath, overwrite: false);
                    }

                    sp.GetRequiredService<INotificationService>().ShowSuccess($"Extracted to {Path.GetFileName(destDir)}", "Archive");
                    return Task.FromResult(ActionResult.Ok());
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    return Task.FromResult(ActionResult.Fail("Could not extract ZIP archive."));
                }
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.file.img_dimensions",
            Name = "Image Size",
            Description = "Read image pixel dimensions and copy",
            IconGlyph = "\uEB9F",
            Color = "#EC4899",
            SupportedContext = ContextType.FileSelection,
            Order = 9,
            CanExecute = snap => snap.SelectedFilePaths.Count == 1 && TryReadImageDimensions(snap.SelectedFilePaths[0], out _, out _),
            CustomExecution = async (snap, sp) =>
            {
                if (!TryReadImageDimensions(snap.SelectedFilePaths[0], out int w, out int h))
                    return ActionResult.Fail("Could not read image dimensions.");
                var text = $"{w} × {h}";
                await sp.GetRequiredService<IClipboardService>().SetTextAsync(text);
                sp.GetRequiredService<INotificationService>().ShowSuccess(text, "Image Dimensions");
                return ActionResult.Ok();
            }
        });

        // =====================================================================
        // FOLDER ACTIONS
        // =====================================================================

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.open_terminal",
            Name = "Terminal Here",
            Description = "Open terminal in active folder",
            IconGlyph = "\uE756",
            Color = "#6366F1",
            SupportedContext = ContextType.Folder,
            Order = 0,
            CustomExecution = (snap, sp) =>
            {
                var proc = sp.GetRequiredService<ProcessService>();
                string dir = snap.SelectedFolderPath ?? "";
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    return Task.FromResult(ActionResult.Fail("The terminal directory is unavailable."));
                using var terminal = proc.LaunchApplication("wt.exe", $"-d \"{dir}\"");
                return Task.FromResult(terminal != null ? ActionResult.Ok() : ActionResult.Fail("Windows Terminal did not start."));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.copy_path",
            Name = "Copy Folder Path",
            Description = "Copy folder path to clipboard",
            IconGlyph = "\uE8C8",
            Color = "#10B981",
            SupportedContext = ContextType.Folder,
            Order = 1,
            CustomExecution = async (snap, sp) =>
            {
                var clip = sp.GetRequiredService<IClipboardService>();
                var notif = sp.GetRequiredService<INotificationService>();
                string dir = snap.SelectedFolderPath ?? "";
                await clip.SetTextAsync(dir);
                notif.ShowSuccess("Copied folder path to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.copy_name",
            Name = "Copy Folder Name",
            Description = "Copy just the name of the selected or current folder",
            IconGlyph = "\uE8AC",
            Color = "#3B82F6",
            SupportedContext = ContextType.Folder,
            Order = 2,
            CanExecute = snap => !string.IsNullOrWhiteSpace(snap.SelectedFolderPath),
            CustomExecution = async (snap, sp) =>
            {
                var path = Path.TrimEndingDirectorySeparator(snap.SelectedFolderPath!);
                var name = Path.GetFileName(path);
                var clip = sp.GetRequiredService<IClipboardService>();
                await clip.SetTextAsync(string.IsNullOrEmpty(name) ? path : name);
                sp.GetRequiredService<INotificationService>().ShowSuccess("Copied folder name to clipboard");
                return ActionResult.Ok();
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.open_explorer",
            Name = "Open Folder",
            Description = "Open this folder in File Explorer",
            IconGlyph = "\uE838",
            Color = "#F59E0B",
            SupportedContext = ContextType.Folder,
            Order = 3,
            CanExecute = snap => !string.IsNullOrWhiteSpace(snap.SelectedFolderPath) && Directory.Exists(snap.SelectedFolderPath),
            CustomExecution = (snap, sp) =>
            {
                var ok = sp.GetRequiredService<ProcessService>().OpenFolder(snap.SelectedFolderPath!);
                return Task.FromResult(ok ? ActionResult.Ok() : ActionResult.Fail("Windows could not open this folder."));
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.new_folder",
            Name = "New Folder",
            Description = "Create a new subfolder inside this directory",
            IconGlyph = "\uE8F4",
            Color = "#8B5CF6",
            SupportedContext = ContextType.Folder,
            Order = 4,
            CanExecute = snap => !string.IsNullOrWhiteSpace(snap.SelectedFolderPath) && Directory.Exists(snap.SelectedFolderPath),
            CustomExecution = (snap, sp) =>
            {
                try
                {
                    var root = snap.SelectedFolderPath!;
                    var candidate = Path.Combine(root, "New Folder");
                    int n = 2;
                    while (Directory.Exists(candidate))
                        candidate = Path.Combine(root, $"New Folder ({n++})");
                    Directory.CreateDirectory(candidate);
                    sp.GetRequiredService<INotificationService>().ShowSuccess($"Created {Path.GetFileName(candidate)}");
                    return Task.FromResult(ActionResult.Ok());
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    return Task.FromResult(ActionResult.Fail("Could not create a folder here."));
                }
            }
        });

        _descriptors.Add(new ContextActionDescriptor
        {
            Id = "ctx.folder.list_contents",
            Name = "Copy Contents",
            Description = "Copy the list of folders and files inside this directory",
            IconGlyph = "\uE8FD",
            Color = "#06B6D4",
            SupportedContext = ContextType.Folder,
            Order = 5,
            CanExecute = snap => !string.IsNullOrWhiteSpace(snap.SelectedFolderPath) && Directory.Exists(snap.SelectedFolderPath),
            CustomExecution = async (snap, sp) =>
            {
                try
                {
                    var entries = Directory.EnumerateFileSystemEntries(snap.SelectedFolderPath!)
                        .Select(Path.GetFileName)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
                    var text = string.Join(Environment.NewLine, entries);
                    await sp.GetRequiredService<IClipboardService>().SetTextAsync(text);
                    sp.GetRequiredService<INotificationService>().ShowSuccess("Copied folder contents to clipboard");
                    return ActionResult.Ok();
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    return ActionResult.Fail("Could not read folder contents.");
                }
            }
        });
    }

    private static bool TryEvaluateMath(string? raw, out string result)
    {
        result = "";
        var text = raw?.Trim().TrimEnd('=').Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 120)
            return false;
        text = text.Replace("×", "*").Replace("÷", "/").Replace(",", "");
        if (!MathExprRegex().IsMatch(text) || !text.Any(c => c is '+' or '-' or '*' or '/'))
            return false;
        try
        {
            using var dt = new DataTable();
            var value = dt.Compute(text, "");
            if (value == null || value == DBNull.Value) return false;
            if (value is double d)
                result = Math.Round(d, 8).ToString("G15", CultureInfo.InvariantCulture);
            else if (value is decimal m)
                result = m.ToString("G29", CultureInfo.InvariantCulture);
            else
                result = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return !string.IsNullOrEmpty(result);
        }
        catch { return false; }
    }

    private static bool TryConvertColor(string? raw, out string converted)
    {
        converted = "";
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text)) return false;
        var hexMatch = HexColorRegex().Match(text);
        if (hexMatch.Success && text.StartsWith('#'))
        {
            var hex = hexMatch.Groups[1].Value;
            int r = Convert.ToInt32(hex[0..2], 16);
            int g = Convert.ToInt32(hex[2..4], 16);
            int b = Convert.ToInt32(hex[4..6], 16);
            converted = $"rgb({r}, {g}, {b})";
            return true;
        }
        var rgbMatch = RgbColorRegex().Match(text);
        if (rgbMatch.Success &&
            int.TryParse(rgbMatch.Groups[1].Value, out int rr) && rr <= 255 &&
            int.TryParse(rgbMatch.Groups[2].Value, out int gg) && gg <= 255 &&
            int.TryParse(rgbMatch.Groups[3].Value, out int bb) && bb <= 255)
        {
            converted = $"#{rr:X2}{gg:X2}{bb:X2}";
            return true;
        }
        return false;
    }

    private static bool TryConvertTimestamp(string? raw, out string formatted)
    {
        formatted = "";
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text) || !EpochRegex().IsMatch(text) || !long.TryParse(text, out var num))
            return false;
        try
        {
            var dto = text.Length == 13
                ? DateTimeOffset.FromUnixTimeMilliseconds(num)
                : DateTimeOffset.FromUnixTimeSeconds(num);
            formatted = dto.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
            return true;
        }
        catch { return false; }
    }

    private static bool TryFormatJson(string? raw, out string pretty)
    {
        pretty = "";
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 20000 || (text[0] != '{' && text[0] != '['))
            return false;
        try
        {
            using var doc = JsonDocument.Parse(text);
            pretty = JsonSerializer.Serialize(doc.RootElement, IndentedJsonOptions);
            return true;
        }
        catch { return false; }
    }

    private static bool TryDecodeJwt(string? raw, out string formatted)
    {
        formatted = "";
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 8000) return false;
        var parts = text.Split('.');
        if (parts.Length != 3 || parts[0].Length < 4 || parts[1].Length < 4) return false;
        try
        {
            static string DecodeSegment(string seg)
            {
                var padded = seg.Replace('-', '+').Replace('_', '/');
                int mod = padded.Length % 4;
                if (mod > 0) padded = padded.PadRight(padded.Length + (4 - mod), '=');
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
                using var doc = JsonDocument.Parse(json);
                return JsonSerializer.Serialize(doc.RootElement, IndentedJsonOptions);
            }
            formatted = $"// Header{Environment.NewLine}{DecodeSegment(parts[0])}{Environment.NewLine}// Payload{Environment.NewLine}{DecodeSegment(parts[1])}";
            return true;
        }
        catch { return false; }
    }

    private static bool TryTransformBase64(string? raw, out string output, out bool decoded)
    {
        output = "";
        decoded = false;
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 10000) return false;
        if (text.Length >= 8 && text.Length % 4 == 0 && Base64Regex().IsMatch(text))
        {
            try
            {
                var bytes = Convert.FromBase64String(text);
                var str = Encoding.UTF8.GetString(bytes);
                if (str.Length > 0 && str.All(c => !char.IsControl(c) || c is '\r' or '\n' or '\t'))
                {
                    output = str;
                    decoded = true;
                    return true;
                }
            }
            catch { }
        }
        output = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        return true;
    }

    private static bool TryResolveExistingPath(string? raw, out string path, out bool isDirectory)
    {
        path = "";
        isDirectory = false;
        var text = raw?.Trim().Trim('"', '\'');
        if (string.IsNullOrWhiteSpace(text) || text.Length > 260) return false;
        if (Directory.Exists(text)) { path = text; isDirectory = true; return true; }
        if (File.Exists(text)) { path = text; isDirectory = false; return true; }
        return false;
    }

    private static string FormatByteSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        < 1024 * 1024 * 1024 => $"{bytes / (1024.0 * 1024.0):F2} MB",
        _ => $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB"
    };

    private static bool TryReadImageDimensions(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (!File.Exists(path)) return false;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);
            if (ext == ".png" && fs.Length >= 24)
            {
                var sig = br.ReadBytes(8);
                if (sig[0] != 0x89 || sig[1] != 0x50) return false;
                fs.Seek(16, SeekOrigin.Begin);
                width = (br.ReadByte() << 24) | (br.ReadByte() << 16) | (br.ReadByte() << 8) | br.ReadByte();
                height = (br.ReadByte() << 24) | (br.ReadByte() << 16) | (br.ReadByte() << 8) | br.ReadByte();
                return width > 0 && height > 0;
            }
            if (ext == ".bmp" && fs.Length >= 26)
            {
                if (br.ReadByte() != 'B' || br.ReadByte() != 'M') return false;
                fs.Seek(18, SeekOrigin.Begin);
                width = br.ReadInt32();
                height = Math.Abs(br.ReadInt32());
                return width > 0 && height > 0;
            }
            if (ext == ".gif" && fs.Length >= 10)
            {
                var hdr = br.ReadBytes(6);
                if (hdr[0] != 'G' || hdr[1] != 'I' || hdr[2] != 'F') return false;
                width = br.ReadUInt16();
                height = br.ReadUInt16();
                return width > 0 && height > 0;
            }
        }
        catch { }
        return false;
    }
}
