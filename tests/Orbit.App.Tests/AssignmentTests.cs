using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Database;
using Orbit.Infrastructure.Repositories;
using Orbit.Workflows.Engine;
using Xunit;

namespace Orbit.App.Tests;

public sealed class AssignmentTests
{
    [Fact]
    public Task GlassStarterLinksRealActionsAndKeepsTheExistingDefaultOnUpgrade() => InDatabase(async database =>
    {
        var starter = new StarterMenuService(database);
        var menus = new RadialMenuRepository(database);
        var actions = new ActionRepository(database);
        var id = await starter.CreateAsync("glass-profile", initial: true, glass: true);
        var saved = (await menus.GetByIdAsync(id))!;
        Assert.Equal(new[] { "Applications", "Volume", "Brightness", "Quick Text", "Windows", "Media", "Tools", "Settings" },
            saved.Sectors.Select(sector => sector.Label));
        foreach (var sector in saved.Sectors)
        {
            Assert.True(sector.HasAssignment);
            if (sector.SubMenuId != null)
                Assert.All((await menus.GetByIdAsync(sector.SubMenuId))!.Sectors, child => Assert.NotNull(child.ActionId));
            else
                Assert.NotNull(await actions.GetByIdAsync(sector.ActionId!));
        }
        saved.Name = "Personal dial";
        await menus.UpdateAsync(saved);
        Assert.Equal(id, await starter.CreateAsync("glass-profile", initial: true, glass: true));
        Assert.Equal("Personal dial", (await menus.GetByIdAsync(id))!.Name);
    });

    [Fact]
    public Task GlassPreferencesAndApplicationHistoryPersistIndependently() => InDatabase(async database =>
    {
        var settings = new SettingsRepository(database);
        var history = new ApplicationHistory(database);
        var current = await settings.GetAsync();
        current.Glass = new GlassPreferences
        {
            Appearance = "Light Glass", Opacity = 97, VolumeKey = "Alt+V",
            MouseActivation = "Middle button hold", ReleaseToExecute = true
        };
        await settings.SaveAsync(current);
        var action = new OrbitAction { Target = "notepad.exe", Name = "Notepad" };
        await history.RecordLaunchAsync(action);
        await history.ToggleFavouriteAsync(action);
        var entry = Assert.Single(await history.ReadAsync());
        Assert.True(entry.Favourite);
        Assert.NotEmpty(entry.LastLaunch);
        await history.ToggleFavouriteAsync(action);
        Assert.False(Assert.Single(await history.ReadAsync()).Favourite);
        var saved = (await settings.GetAsync()).Glass;
        Assert.Equal("Light Glass", saved.Appearance);
        Assert.Equal(97, saved.Opacity);
        Assert.Equal("Alt+V", saved.VolumeKey);
        Assert.True(saved.ReleaseToExecute);
    });

    [Fact]
    public Task ContextMenuPreferencesPersistFilterAndReorderWithoutBypassingAvailability() => InDatabase(async database =>
    {
        var repository = new SettingsRepository(database);
        var settings = await repository.GetAsync();
        Assert.Empty(settings.Glass.ContextRadialKey);
        settings.Glass.ContextRadialKey = "Ctrl+Alt+F8";
        settings.Glass.HiddenContextActions = ["ctx.file.copy_paths"];
        settings.Glass.ContextActionOrder = ["ctx.file.details", "ctx.file.copy_names", "ctx.file.open_folder"];
        await repository.SaveAsync(settings);

        var restored = await repository.GetAsync();
        Assert.Equal("Ctrl+Alt+F8", restored.Glass.ContextRadialKey);
        Assert.Null(Orbit.App.Views.AppHotkeys.Validate(restored));
        restored.Glass.ContextRadialKey = restored.RadialActivationKey;
        Assert.Contains("different", Orbit.App.Views.AppHotkeys.Validate(restored));
        var registry = new Orbit.Actions.Context.ContextActionRegistry(
            NullLogger<Orbit.Actions.Context.ContextActionRegistry>.Instance);
        registry.RegisterAction(new ContextActionDescriptor
        {
            Id = "fixture.not_available", SupportedContext = ContextType.FileSelection,
            Order = -1, CanExecute = _ => false
        });

        var snapshot = new ContextSnapshot { PrimaryContextType = ContextType.FileSelection, SelectedFilePaths = [@"B:\fixture.txt"] };
        var actions = registry.GetActionsForContext(snapshot, restored.Glass);
        Assert.Equal(new[] { "ctx.file.details", "ctx.file.copy_names" }, actions.Take(2).Select(action => action.Id));
        Assert.DoesNotContain(actions, action => action.Id is "ctx.file.copy_paths" or "fixture.not_available");
    });

    [Fact]
    public Task FolderDialSavesSpecificSlotsAndRejectsActionsFromAnotherContext() => InDatabase(async database =>
    {
        var repository = new SettingsRepository(database);
        var registry = new Orbit.Actions.Context.ContextActionRegistry(
            NullLogger<Orbit.Actions.Context.ContextActionRegistry>.Instance);
        var snapshot = new ContextSnapshot { PrimaryContextType = ContextType.Folder, SelectedFolderPath = @"B:\fixture" };
        var settings = await repository.GetAsync();
        settings.Glass.HiddenContextActions = ["ctx.file.copy_paths"];
        var initial = Assert.IsType<Orbit.App.Views.ContextDialLayout>(
            Orbit.App.Views.ContextDialLayout.Create(snapshot, registry, settings.Glass));
        Assert.Equal(new string?[] { "ctx.folder.open_terminal", "ctx.folder.copy_path", "ctx.folder.copy_name", null },
            initial.Actions.Select(action => action?.Id));
        Assert.False(Orbit.App.Views.ContextDialLayout.Assign(snapshot, registry, settings.Glass,
            initial.Actions, 3, "ctx.file.copy_names"));
        Assert.True(Orbit.App.Views.ContextDialLayout.Assign(snapshot, registry, settings.Glass,
            initial.Actions, 3, "ctx.folder.copy_path"));

        await repository.SaveAsync(settings);
        var reloaded = (await repository.GetAsync()).Glass;
        Assert.Contains("ctx.file.copy_paths", reloaded.HiddenContextActions);
        var edited = Assert.IsType<Orbit.App.Views.ContextDialLayout>(
            Orbit.App.Views.ContextDialLayout.Create(snapshot, registry, reloaded));
        Assert.Null(edited.Actions[1]);
        Assert.Equal("ctx.folder.copy_path", edited.Actions[3]?.Id);
        Assert.True(Orbit.App.Views.ContextDialLayout.Assign(snapshot, registry, reloaded,
            edited.Actions, 0, null));
        Assert.Contains("ctx.folder.open_terminal", reloaded.HiddenContextActions);
        var removed = Assert.IsType<Orbit.App.Views.ContextDialLayout>(
            Orbit.App.Views.ContextDialLayout.Create(snapshot, registry, reloaded));
        Assert.Null(removed.Actions[0]);
        Assert.True(Orbit.App.Views.ContextDialLayout.Assign(snapshot, registry, reloaded,
            removed.Actions, 1, "ctx.folder.open_terminal"));
        Assert.DoesNotContain("ctx.folder.open_terminal", reloaded.HiddenContextActions);
    });

    [Theory]
    [InlineData("NOTEPAD", "Windows app", "notepad", 0)]
    [InlineData("Notepad++", "Start Menu", "notepad", 1)]
    [InlineData("Windows Notepad", "Windows app", "notepad", 2)]
    [InlineData("Windows Notepad", "Windows app", "notepad windows", 3)]
    [InlineData("Notepad", "Windows app", "notepad windows", 4)]
    [InlineData("Calculator", "Windows app", "notepad", -1)]
    public void ApplicationSearchRanksNamesAheadOfSourceMatches(string name, string source, string query, int rank)
    {
        Assert.Equal(rank, Orbit.App.Views.ApplicationsWindow.SearchRank(name, source, query, query.Split(' ')));
    }

    [Fact]
    public Task DialPinsPersistInOrderAndRespectTheOuterRingCapacity() => InDatabase(async database =>
    {
        var history = new ApplicationHistory(database);
        var apps = Enumerable.Range(0, ApplicationHistory.MaximumDialPins + 1)
            .Select(i => new OrbitAction { Name = $"Fixture {i}", Target = $"fixture-{i}.exe" }).ToArray();
        foreach (var app in apps.Take(ApplicationHistory.MaximumDialPins))
            Assert.True(await history.ToggleFavouriteAsync(app));
        Assert.False(await history.ToggleFavouriteAsync(apps[^1]));
        await history.RecordLaunchAsync(apps[4]);

        var reopened = new ApplicationHistory(database);
        Assert.Equal(apps.Take(ApplicationHistory.MaximumDialPins).Select(app => app.Target),
            (await reopened.ReadDialPinsAsync()).Select(pin => pin.Target));
        Assert.True(await reopened.ToggleFavouriteAsync(apps[0]));
        Assert.True(await reopened.ToggleFavouriteAsync(apps[^1]));
        Assert.Equal(apps.Skip(1).Select(app => app.Target), (await history.ReadDialPinsAsync()).Select(pin => pin.Target));
    });

    [Fact]
    public Task FolderAndDrivePinsPersistAndRepeatedPinningDoesNotUnpin() => InDatabase(async database =>
    {
        var history = new ApplicationHistory(database);
        var folder = ActionCatalog.CreateFolderAction(@"C:\Orbit fixture\Projects\");
        var drive = ActionCatalog.CreateFolderAction(@"C:\");
        Assert.Equal("Projects", folder.Name);
        Assert.Equal(@"C:\Orbit fixture\Projects", folder.Target);
        Assert.Equal("C:", drive.Name);
        Assert.Equal(@"C:\", drive.Target);
        Assert.True(await history.PinAsync(folder));
        Assert.True(await history.PinAsync(drive));
        await history.RecordLaunchAsync(folder);
        Assert.True(await history.PinAsync(folder));

        var reopened = new ApplicationHistory(database);
        var pins = await reopened.ReadDialPinsAsync();
        Assert.Collection(pins,
            pin => { Assert.Equal(ActionType.OpenFolder, pin.Type); Assert.Equal(folder.Target, pin.Target); Assert.NotEmpty(pin.LastLaunch); },
            pin => { Assert.Equal(ActionType.OpenFolder, pin.Type); Assert.Equal(drive.Target, pin.Target); });
        Assert.True(await reopened.ToggleFavouriteAsync(folder));
        Assert.Equal(drive.Target, Assert.Single(await reopened.ReadDialPinsAsync()).Target);
    });

    [Fact]
    public Task StarterCreationIsIdempotentAndExistingCustomizationSurvives() => InDatabase(async database =>
    {
        var menus = new RadialMenuRepository(database);
        var actions = new ActionRepository(database);
        var starter = new StarterMenuService(database);
        var id = await starter.CreateAsync("fixture", initial: true);
        var first = (await menus.GetByIdAsync(id))!;
        Assert.Equal(8, first.Sectors.Count);
        Assert.All(first.Sectors, sector => Assert.True(sector.HasAssignment));
        Assert.Equal(8, (await actions.GetAllAsync()).Count);

        first.Name = "Customized";
        first.Sectors[0].ActionId = null;
        await menus.UpdateAsync(first);
        Assert.Equal(id, await starter.CreateAsync("fixture", initial: true));
        var after = (await menus.GetByIdAsync(id))!;
        Assert.Equal("Customized", after.Name);
        Assert.False(after.Sectors[0].HasAssignment);
        var restored = await starter.CreateAsync("fixture", initial: false);
        Assert.NotEqual(id, restored);
        Assert.False((await menus.GetByIdAsync(id))!.IsDefault);
        Assert.True((await menus.GetByIdAsync(restored))!.IsDefault);
    });

    [Fact]
    public Task InvalidReferencesAndSubmenuCyclesRollBackTheEntireMenuSave() => InDatabase(async database =>
    {
        var menus = new RadialMenuRepository(database);
        var parent = new RadialMenu { Name = "Parent", IsDefault = false };
        var child = new RadialMenu { Name = "Child", IsDefault = false };
        parent.Sectors.Add(new() { MenuId = parent.Id });
        child.Sectors.Add(new() { MenuId = child.Id });
        await menus.InsertAsync(parent);
        await menus.InsertAsync(child);

        parent.Sectors[0].SubMenuId = child.Id;
        await menus.UpdateAsync(parent);
        child.Name = "Unsaved replacement";
        child.Sectors[0].SubMenuId = parent.Id;
        var cycle = await Assert.ThrowsAsync<MenuAssignmentException>(() => menus.UpdateAsync(child));
        Assert.Contains("cycle", cycle.Message);
        Assert.Equal("Child", (await menus.GetByIdAsync(child.Id))!.Name);

        child.Sectors[0].SubMenuId = null;
        child.Sectors[0].ActionId = "missing";
        await Assert.ThrowsAsync<MenuAssignmentException>(() => menus.UpdateAsync(child));
        Assert.False((await menus.GetByIdAsync(child.Id))!.Sectors[0].HasAssignment);
        Assert.Equal(child.Id, (await menus.GetByIdAsync(parent.Id))!.Sectors[0].SubMenuId);
    });

    [Fact]
    public Task WorkflowUsesTheLatestSavedActionAndDisabledActionsNeverReachExecutor() => InDatabase(async database =>
    {
        var actions = new ActionRepository(database);
        var workflows = new WorkflowRepository(database);
        var executor = new RecordingExecutor();
        var registry = new ActionExecutorRegistry([executor], NullLogger<ActionExecutorRegistry>.Instance);
        var engine = new WorkflowEngine(registry, NullLogger<WorkflowEngine>.Instance,
            new ExecutionLogRepository(database), actions);
        var action = new OrbitAction { Type = ActionType.ShowNotification, Name = "Shared", Target = "Original" };
        await actions.InsertAsync(action);
        var workflow = new Workflow { Name = "Shared action fixture" };
        workflow.Steps.Add(new() { WorkflowId = workflow.Id, Name = action.Name, ActionId = action.Id, DelayAfterMs = 0 });
        await workflows.InsertAsync(workflow);
        var saved = (await workflows.GetByIdAsync(workflow.Id))!;

        action.Target = "Updated";
        await actions.UpdateAsync(action);
        Assert.Equal(WorkflowStatus.Completed, (await engine.ExecuteAsync(saved)).Status);
        Assert.Equal(new[] { "Updated" }, executor.Targets);
        Assert.False(await actions.DeleteAsync(action.Id));
        action.IsEnabled = false;
        await actions.UpdateAsync(action);
        var result = await engine.ExecuteAsync(saved);
        Assert.Equal(WorkflowStatus.Failed, result.Status);
        Assert.Contains("disabled", Assert.Single(result.Steps).ErrorMessage);
        Assert.Single(executor.Targets);
    });

    [Fact]
    public Task ProductionCatalogReusesSnippetByIdAndOffersOnlyCompatibleDestinations() => InDatabase(async database =>
    {
        var services = new ServiceCollection();
        services.AddLogging();
        App.ConfigureServices(services, System.Windows.Threading.Dispatcher.CurrentDispatcher);
        services.AddSingleton<IDatabaseService>(database);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        var actions = provider.GetRequiredService<IRepository<OrbitAction>>();
        var snippets = provider.GetRequiredService<ISnippetRepository>();
        var menus = provider.GetRequiredService<IRepository<RadialMenu>>();
        var catalog = provider.GetRequiredService<ActionCatalog>();
        var category = new SnippetCategory { Name = "Fixture category" };
        await provider.GetRequiredService<ISnippetCategoryRepository>().InsertAsync(category);
        var snippet = new Snippet { Title = "Protected fixture", Content = "encrypted-fixture",
            CategoryId = category.Id, IsProtected = true };
        await snippets.InsertAsync(snippet);
        var menu = new RadialMenu { Name = "Parent" };
        await menus.InsertAsync(menu);
        var other = new RadialMenu { Name = "Submenu", IsDefault = false };
        await menus.InsertAsync(other);
        await actions.InsertAsync(new OrbitAction { Name = "Disabled", IsEnabled = false });
        await actions.InsertAsync(new OrbitAction { Name = "Unsupported", Type = ActionType.ExecuteWorkflow });

        var options = await catalog.LoadAsync(menu.Id);
        Assert.Contains(options, option => option.Kind == AssignmentKind.Snippet && option.Id == snippet.Id);
        Assert.Contains(options, option => option.Kind == AssignmentKind.Submenu && option.Id == other.Id);
        Assert.DoesNotContain(options, option => option.Id == menu.Id || option.Name is "Disabled" or "Unsupported");
        Assert.DoesNotContain(await catalog.LoadAsync(), option => option.Kind == AssignmentKind.Submenu);
        var choice = Assert.Single(options, option => option.Kind == AssignmentKind.Snippet && option.Id == snippet.Id);
        var reference = await catalog.MaterializeAsync(choice);
        Assert.Equal(snippet.Id, reference!.Target);
        Assert.Equal(reference.Id, (await catalog.MaterializeAsync(choice))!.Id);
        Assert.False(await snippets.DeleteAsync(snippet.Id));
    });

    [Theory]
    [InlineData(" mail.google.com/mail/u/0 ", "Gmail", "https://mail.google.com/mail/u/0", "Gmail")]
    [InlineData("https://example.com/path?mode=view#notes", "", "https://example.com/path?mode=view#notes", "example.com")]
    [InlineData("http://127.0.0.1:9000/","Local","http://127.0.0.1:9000/","Local")]
    [InlineData("http://user:pass@example.com", "", null, null)]
    [InlineData("file:///C:/fixture.txt", "", null, null)]
    [InlineData("javascript:alert(1)", "", null, null)]
    [InlineData("", "", null, null)]
    public void DirectWebsiteChoiceValidatesAndKeepsTheExactDestination(string address, string label, string? url, string? name)
    {
        var choice = ActionCatalog.CreateWebsiteAssignment(address, label, out var error);
        Assert.Equal(url, choice?.Id);
        Assert.Equal(name, choice?.Name);
        Assert.Equal(url == null, error != null);
    }

    [Fact]
    public Task DirectWebsiteMaterializesAnOrdinaryActionUsingTheDefaultBrowser() => InDatabase(async database =>
    {
        var actions = new ActionRepository(database);
        var catalog = new ActionCatalog(actions, null!, null!, null!, null!);
        var choice = Assert.IsType<ActionAssignment>(ActionCatalog.CreateWebsiteAssignment("https://example.com/route", "Example", out _));
        await actions.InsertAsync(new OrbitAction
        {
            Name = choice.Name, Type = ActionType.OpenWebsite, Target = choice.Id, BrowserExecutable = @"C:\custom\browser.exe"
        });
        var action = Assert.IsType<OrbitAction>(await catalog.MaterializeAsync(choice));
        Assert.Equal(ActionType.OpenWebsite, action.Type);
        Assert.Equal("https://example.com/route", action.Target);
        Assert.Empty(action.BrowserExecutable);
        Assert.Empty(action.Arguments);
        Assert.Equal(action.Id, (await catalog.MaterializeAsync(choice))!.Id);
    });

    [Fact]
    public Task FolderChoiceCreatesAReusableActionForTheSavedMenu() => InDatabase(async database =>
    {
        var actions = new ActionRepository(database);
        var menus = new RadialMenuRepository(database);
        var catalog = new ActionCatalog(actions, null!, null!, menus, null!);
        var folder = ActionCatalog.CreateFolderAction(AppContext.BaseDirectory);
        var choice = new ActionAssignment(folder.Target, folder.Name, AssignmentKind.Folder,
            folder.CategoryName, folder.IconGlyph, "");
        var action = Assert.IsType<OrbitAction>(await catalog.MaterializeAsync(choice));
        Assert.Equal(ActionType.OpenFolder, action.Type);
        Assert.Equal(folder.Target, action.Target);
        Assert.Equal(action.Id, (await catalog.MaterializeAsync(choice))!.Id);
        Assert.Null(await catalog.MaterializeAsync(choice with { Id = Path.Combine(folder.Target, Guid.NewGuid().ToString("N")) }));

        var menu = new RadialMenu();
        menu.Sectors.Add(new RadialSector { MenuId = menu.Id, ActionId = action.Id });
        Assert.True(await menus.InsertAsync(menu));
        var reloaded = Assert.IsType<RadialMenu>(await menus.GetByIdAsync(menu.Id));
        Assert.Equal(action.Id, Assert.Single(reloaded.Sectors).ActionId);
        Assert.Empty(await new ApplicationHistory(database).ReadDialPinsAsync());

        var rootPath = Path.GetPathRoot(AppContext.BaseDirectory)!;
        var driveFolder = ActionCatalog.CreateFolderAction(rootPath);
        Assert.Equal(rootPath, driveFolder.Target);
        Assert.EndsWith(":", driveFolder.Name, StringComparison.Ordinal);

        var dialChoice = new ActionAssignment(folder.Target, folder.Name, AssignmentKind.Folder,
            folder.CategoryName, folder.IconGlyph, "Folder dial", "dial");
        var dialAction = Assert.IsType<OrbitAction>(await catalog.MaterializeAsync(dialChoice));
        Assert.Equal("dial", dialAction.Arguments);
    });

    [Fact]
    public void SmartTextContextDetectsMathColorJsonEpochAndSplitsDualRing()
    {
        var registry = new Orbit.Actions.Context.ContextActionRegistry(
            NullLogger<Orbit.Actions.Context.ContextActionRegistry>.Instance);
        var glass = new GlassPreferences();

        var mathSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "12 * 4 + 2" };
        var mathLayout = Assert.IsType<Orbit.App.Views.ContextDialLayout>(
            Orbit.App.Views.ContextDialLayout.Create(mathSnap, registry, glass));
        Assert.Equal(6, mathLayout.Menu.SectorCount);
        Assert.NotNull(mathLayout.OuterActions);
        Assert.Contains(mathLayout.Actions.Concat(mathLayout.OuterActions!), a => a?.Id == "ctx.text.eval_math");

        var colorSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "#6366F1" };
        Assert.Contains(registry.GetCompatibleActions(colorSnap), a => a.Id == "ctx.text.convert_color");

        var jsonSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "{\"a\":1}" };
        Assert.Contains(registry.GetCompatibleActions(jsonSnap), a => a.Id == "ctx.text.format_json");

        var epochSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "1700000000" };
        Assert.Contains(registry.GetCompatibleActions(epochSnap), a => a.Id == "ctx.text.convert_time");
    }

    private static Task InDatabase(Func<DatabaseService, Task> test) => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"Orbit-assignment-{Guid.NewGuid():N}.db");
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance, path);
        try
        {
            await database.InitializeAsync();
            await test(database);
        }
        finally
        {
            using var connection = new SqliteConnection(database.GetConnectionString());
            SqliteConnection.ClearPool(connection);
            File.Delete(path);
        }
    });

    private sealed class RecordingExecutor : IActionExecutor
    {
        public List<string> Targets { get; } = [];
        public ActionType SupportedType => ActionType.ShowNotification;
        public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
        {
            Targets.Add(action.Target);
            return Task.FromResult(ActionResult.Ok());
        }
    }
}
