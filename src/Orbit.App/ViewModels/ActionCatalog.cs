using System.IO;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;

namespace Orbit.App.ViewModels;

public enum AssignmentKind { Action, Snippet, Workflow, Submenu, Application, Bookmark, Favorite, PackagedApplication, Folder, Website }

public sealed record ActionAssignment(string Id, string Name, AssignmentKind Kind,
    string Category, string Icon, string Description, string Arguments = "")
{
    public string DisplayName => $"{Kind} · {Name}";
}

public sealed class ActionCatalog(
    IRepository<OrbitAction> actions, ISnippetRepository snippets,
    IRepository<Workflow> workflows, IRepository<RadialMenu> menus,
    ActionExecutorRegistry registry, IRepository<Bookmark>? bookmarks = null, IRepository<FileFavorite>? favorites = null,
    ApplicationLibrary? applicationLibrary = null)
{
    public async Task<IReadOnlyList<ActionAssignment>> LoadAsync(string? submenuFor = null, bool actionsOnly = false)
    {
        var choices = (await actions.GetAllAsync())
            .Where(action => action.IsEnabled && (registry.Supports(action.Type) ||
                !actionsOnly && ActionConfiguration.OpensOverlay(action.Type)))
            .Select(action => new ActionAssignment(action.Id, action.Name, AssignmentKind.Action,
                ActionConfiguration.Category(action.Type), action.IconGlyph, action.Description)).ToList();
        if (actionsOnly) return choices;

        choices.AddRange((await snippets.GetAllAsync()).Select(snippet =>
            new ActionAssignment(snippet.Id, snippet.Title, AssignmentKind.Snippet, "Quick Text",
                snippet.IconGlyph, "Use the saved snippet and its insertion mode.")));
        choices.AddRange((await workflows.GetAllAsync()).Where(workflow => workflow.IsEnabled).Select(workflow =>
            new ActionAssignment(workflow.Id, workflow.Name, AssignmentKind.Workflow, "Workflows",
                workflow.IconGlyph, workflow.Description)));
        if (submenuFor != null)
        {
            choices.AddRange((await menus.GetAllAsync()).Where(menu => menu.Id != submenuFor).Select(menu =>
                new ActionAssignment(menu.Id, menu.Name, AssignmentKind.Submenu, "Submenus",
                    "\uE8FD", menu.Description)));
        }
        if (bookmarks != null)
            choices.AddRange((await bookmarks.GetAllAsync()).Select(bookmark =>
                new ActionAssignment(bookmark.Id, bookmark.Title, AssignmentKind.Bookmark, "Bookmarks",
                    bookmark.IconGlyph, bookmark.Description)));
        if (favorites != null)
            choices.AddRange((await favorites.GetAllAsync()).Select(favorite =>
                new ActionAssignment(favorite.Id, favorite.Name, AssignmentKind.Favorite, "Files and folders",
                    favorite.IconGlyph, "Open the saved location.")));
        return choices;
    }

    internal async Task<ActionAssignment[]> DiscoverApplicationsAsync()
    {
        if (applicationLibrary == null) return [];
        return (await applicationLibrary.GetAsync()).Select(item => new ActionAssignment(item.Target, item.Name,
            item.Packaged ? AssignmentKind.PackagedApplication : AssignmentKind.Application,
            "Applications", "\uE7AC", item.Source)).ToArray();
    }

    internal static OrbitAction CreateFolderAction(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        var isRoot = string.Equals(full, root, StringComparison.OrdinalIgnoreCase);
        var target = isRoot ? full : Path.TrimEndingDirectorySeparator(full);
        var name = isRoot
            ? $"{target[..1].ToUpperInvariant()}:"
            : target[(target.LastIndexOf(Path.DirectorySeparatorChar) + 1)..];
        return new OrbitAction
        {
            Type = ActionType.OpenFolder, Name = name[..Math.Min(name.Length, 120)], Target = target,
            CategoryName = ActionConfiguration.Category(ActionType.OpenFolder), IconGlyph = "\uE838"
        };
    }

    internal static ActionAssignment? CreateWebsiteAssignment(string address, string label, out string? error)
    {
        var target = address.Trim();
        if (target.Length == 0 || target.Any(char.IsWhiteSpace) || target.StartsWith('/') || target.Contains('\\'))
        {
            error = "Enter a website address, such as mail.google.com.";
            return null;
        }

        if (!target.Contains("://", StringComparison.Ordinal))
            target = "https://" + target;

        error = ActionConfiguration.Validate(ActionType.OpenWebsite, target, "");
        if (error != null) return null;

        var uri = new Uri(target, UriKind.Absolute);
        label = label.Trim();
        if (label.Length > 120 || label.Any(char.IsControl))
        {
            error = "Use a label of up to 120 characters.";
            return null;
        }

        if (label.Length == 0) label = uri.IdnHost[..Math.Min(120, uri.IdnHost.Length)];
        return new ActionAssignment(target, label, AssignmentKind.Website,
            ActionConfiguration.Category(ActionType.OpenWebsite), "\uE774", "Open in the default browser.");
    }

    internal async Task<OrbitAction?> MaterializeAsync(ActionAssignment choice)
    {
        var kind = choice.Kind;
        var id = choice.Id;
        var type = kind switch
        {
            AssignmentKind.Snippet => ActionType.InsertSnippet,
            AssignmentKind.Bookmark => ActionType.OpenBookmark,
            AssignmentKind.Favorite => ActionType.OpenFavoriteFile,
            AssignmentKind.Application => ActionType.LaunchApplication,
            AssignmentKind.PackagedApplication => ActionType.LaunchPackagedApplication,
            AssignmentKind.Folder => ActionType.OpenFolder,
            AssignmentKind.Website => ActionType.OpenWebsite,
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };
        if (kind == AssignmentKind.Website && ActionConfiguration.Validate(type, id, "") != null) return null;
        var existing = (await actions.GetAllAsync()).FirstOrDefault(action =>
            action.Type == type && action.IsEnabled &&
            string.Equals(action.Target, id, kind == AssignmentKind.Folder ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) &&
            (kind != AssignmentKind.Folder || string.Equals(action.Arguments, choice.Arguments, StringComparison.Ordinal)) &&
            (kind != AssignmentKind.Website || action.Name == choice.Name &&
                action.BrowserExecutable.Length == 0 && action.Arguments.Length == 0));
        if (existing != null) return existing;
        if (kind == AssignmentKind.Snippet)
        {
            var snippet = await snippets.GetByIdAsync(id);
            if (snippet == null) return null;
            choice = choice with { Name = snippet.Title, Icon = snippet.IconGlyph };
        }
        if (kind == AssignmentKind.Bookmark && (bookmarks == null || await bookmarks.GetByIdAsync(id) == null) ||
            kind == AssignmentKind.Favorite && (favorites == null || await favorites.GetByIdAsync(id) == null) ||
            kind == AssignmentKind.Application && !File.Exists(id) ||
            kind == AssignmentKind.Folder && !Directory.Exists(id) ||
            kind == AssignmentKind.PackagedApplication && !ApplicationLibrary.IsPackagedId(id)) return null;
        var action = new OrbitAction
        {
            Name = choice.Name, Type = type, Target = id, Arguments = choice.Arguments,
            CategoryName = ActionConfiguration.Category(type), IconGlyph = choice.Icon
        };
        return await actions.InsertAsync(action) ? action : null;
    }
}
