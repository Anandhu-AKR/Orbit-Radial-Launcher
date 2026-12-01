using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;

namespace Orbit.Actions.Context;

public class ContextActionRegistry
{
    private readonly List<ContextActionDescriptor> _descriptors = new();
    private readonly ILogger<ContextActionRegistry> _logger;

    public ContextActionRegistry(ILogger<ContextActionRegistry> logger)
    {
        _logger = logger;
        RegisterDefaultContextActions();
    }

    public void RegisterAction(ContextActionDescriptor descriptor)
    {
        _descriptors.Add(descriptor);
    }

    public IReadOnlyList<ContextActionDescriptor> GetConfigurableActions() =>
        _descriptors.Where(action => action.IsEnabled).OrderBy(action => action.Order).ToArray();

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
                title = Regex.Replace(title, @"[\r\n\t]+", " ");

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
                string cleaned = Regex.Replace(text, @"[ \t]+", " ");
                cleaned = Regex.Replace(cleaned, @"\r?\n[ \t]+", Environment.NewLine);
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
    }
}
