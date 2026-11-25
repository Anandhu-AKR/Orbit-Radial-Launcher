using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.App.ViewModels;
using Orbit.Core.Models;
using Orbit.Infrastructure.Database;
using Orbit.Infrastructure.Presets;
using Orbit.Infrastructure.Repositories;
using Xunit;

namespace Orbit.App.Tests;

public sealed class RadialEditorTests
{
    [Fact]
    public Task MenuAndPresetEditsPersistInIsolatedSqlite() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"Orbit-editor-{Guid.NewGuid():N}.db");
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance, path);
        try
        {
            await database.InitializeAsync();
            var menus = new RadialMenuRepository(database);
            var actions = new ActionRepository(database);
            var settings = new SettingsRepository(database);
            var presetService = new PresetService(new PresetRepository(database), database, NullLogger<PresetService>.Instance);
            await settings.SaveAsync(new UserSettings { ActiveProfileId = "test-profile" });
            await presetService.SeedBuiltInPresetsAsync();
            var action = new OrbitAction { Name = "Fixture launch", Type = ActionType.LaunchApplication, Target = "notepad.exe" };
            Assert.True(await actions.InsertAsync(action));

            var registry = new ActionExecutorRegistry([], NullLogger<ActionExecutorRegistry>.Instance);
            var snippets = new SnippetRepository(database);
            var workflows = new WorkflowRepository(database);
            var notifications = new OverlaySessionTests.NoNotifications();
            var vm = new RadialMenuViewModel(menus, actions, presetService, settings,
                notifications, NullLogger<RadialMenuViewModel>.Instance,
                new ActionCatalog(actions, snippets, workflows, menus, registry), registry,
                new ActionsViewModel(actions, snippets, registry, notifications, NullLogger<ActionsViewModel>.Instance),
                workflows);
            await vm.LoadAsync();
            await vm.CreateMenuCommand.ExecuteAsync(null);
            var original = Assert.Single(vm.Menus);
            Assert.Equal("test-profile", original.ProfileId);
            Assert.True(original.IsDefault);
            vm.ChangeSectorCountCommand.Execute(4);
            Assert.Equal(6, (await menus.GetByIdAsync(original.Id))!.SectorCount);
            vm.CurrentMenu!.Name = "Fixture menu";
            vm.SelectedAction = Assert.Single(vm.AvailableActions);
            vm.AssignActionCommand.Execute(null);
            vm.MoveSectorDownCommand.Execute(null);
            await vm.SaveSectorCommand.ExecuteAsync(null);

            var saved = (await menus.GetByIdAsync(original.Id))!;
            Assert.Equal("Fixture menu", saved.Name);
            Assert.Equal(4, saved.Sectors.Count);
            Assert.Equal(action.Id, saved.Sectors[1].ActionId);
            Assert.Equal(action.Name, saved.Sectors[1].Label);
            vm.SelectedSector = vm.Sectors[1];
            await vm.LoadAsync();
            Assert.Equal(saved.Sectors[1].Id, vm.SelectedSector!.Id);
            vm.SelectedSector.Label = "Custom label";
            var replacement = new OrbitAction { Name = "Replacement", Type = ActionType.LaunchApplication, Target = "calc.exe" };
            await actions.InsertAsync(replacement);
            await vm.AssignAsync(new(replacement.Id, replacement.Name, AssignmentKind.Action, "Applications", replacement.IconGlyph, ""));
            Assert.Equal("Custom label", vm.SelectedSector.Label);
            await vm.SaveSectorCommand.ExecuteAsync(null);
            Assert.Equal(replacement.Id, (await menus.GetByIdAsync(original.Id))!.Sectors[1].ActionId);

            await vm.DuplicateMenuCommand.ExecuteAsync(null);
            var duplicate = vm.CurrentMenu!;
            Assert.NotEqual(saved.Id, duplicate.Id);
            Assert.False(duplicate.IsDefault);
            Assert.Empty(saved.Sectors.Select(sector => sector.Id).Intersect(duplicate.Sectors.Select(sector => sector.Id)));
            await vm.DeleteConfirmedMenuAsync();
            Assert.Null(await menus.GetByIdAsync(duplicate.Id));

            vm.SelectedPreset = Assert.Single(vm.Presets, preset => preset.Id == "preset_general");
            await vm.InstallConfirmedPresetAsync();
            var installed = vm.CurrentMenu!;
            Assert.Equal("General Windows", installed.Name);
            Assert.Equal("test-profile", installed.ProfileId);
            installed.IsDefault = true;
            await vm.SaveSectorCommand.ExecuteAsync(null);
            Assert.False((await menus.GetByIdAsync(original.Id))!.IsDefault);
            Assert.True((await menus.GetByIdAsync(installed.Id))!.IsDefault);
        }
        finally
        {
            using var connection = new SqliteConnection(database.GetConnectionString());
            SqliteConnection.ClearPool(connection);
            File.Delete(path);
        }
    });
}
