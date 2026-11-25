using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.Actions.Implementations;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Database;
using Orbit.Infrastructure.Repositories;
using Orbit.Workflows.Engine;
using Xunit;

namespace Orbit.App.Tests;

public sealed class LibraryEditorTests
{
    [Fact]
    public Task ActionEditorRejectsInvalidUrlAndRetainsReferencedAction() => InDatabase(async database =>
    {
        var actions = new ActionRepository(database);
        var vm = new ActionsViewModel(actions, new SnippetRepository(database), CreateRegistry(), new OverlaySessionTests.NoNotifications(),
            NullLogger<ActionsViewModel>.Instance);
        vm.NewActionCommand.Execute(null);
        vm.SelectedType = ActionConfiguration.Choices.Single(choice => choice.Type == ActionType.OpenWebsite);
        vm.Name = "Fixture website";
        vm.Target = "file:///unsafe";
        await vm.SaveActionCommand.ExecuteAsync(null);
        Assert.Empty(await actions.GetAllAsync());

        vm.Target = "https://example.invalid/";
        vm.BrowserExecutable = @"Z:\orbit-missing-browser.exe";
        await vm.SaveActionCommand.ExecuteAsync(null);
        Assert.Empty(await actions.GetAllAsync());
        vm.BrowserExecutable = "";
        await vm.SaveActionCommand.ExecuteAsync(null);
        var action = Assert.Single(await actions.GetAllAsync());
        Assert.Equal("https://example.invalid/", action.Target);

        var menu = new RadialMenu { Name = "Fixture" };
        menu.Sectors.Add(new RadialSector { MenuId = menu.Id, ActionId = action.Id });
        await new RadialMenuRepository(database).InsertAsync(menu);
        await vm.DeleteConfirmedActionAsync();
        Assert.NotNull(await actions.GetByIdAsync(action.Id));
    });

    [Fact]
    public Task WorkflowEditorPersistsOrderAndRunsSavedSteps() => InDatabase(async database =>
    {
        var workflows = new WorkflowRepository(database);
        var engine = new WorkflowEngine(CreateRegistry(), NullLogger<WorkflowEngine>.Instance,
            new ExecutionLogRepository(database));
        var vm = new WorkflowsViewModel(workflows, new SnippetRepository(database), engine, new OverlaySessionTests.NoNotifications(),
            NullLogger<WorkflowsViewModel>.Instance);
        await vm.CreateWorkflowCommand.ExecuteAsync(null);
        vm.Draft!.Name = "Fixture workflow";
        vm.AddStepCommand.Execute(null);
        vm.SelectedStep!.Name = "First item";
        vm.SelectedStep.Target = "0";
        vm.AddStepCommand.Execute(null);
        vm.SelectedStep!.Name = "Second item";
        vm.SelectedStep.Target = "0";
        vm.MoveStepUpCommand.Execute(null);
        await vm.SaveWorkflowCommand.ExecuteAsync(null);

        var saved = Assert.Single(await workflows.GetAllAsync());
        Assert.Equal("Fixture workflow", saved.Name);
        Assert.Equal(new[] { "Second item", "First item" }, saved.Steps.Select(step => step.Name));
        await vm.ExecuteWorkflowCommand.ExecuteAsync(saved);
        Assert.Equal(saved.Steps.Select(step => step.Name), vm.Results.Select(step => step.StepName));
        Assert.All(vm.Results, step => Assert.True(step.Success));
    });

    private static ActionExecutorRegistry CreateRegistry() =>
        new([new WaitExecutor(), new WebsiteFixtureExecutor()], NullLogger<ActionExecutorRegistry>.Instance);

    private sealed class WebsiteFixtureExecutor : IActionExecutor
    {
        public ActionType SupportedType => ActionType.OpenWebsite;
        public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default) =>
            Task.FromResult(ActionResult.Ok());
    }

    private static Task InDatabase(Func<DatabaseService, Task> work) => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"Orbit-library-{Guid.NewGuid():N}.db");
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance, path);
        try
        {
            await database.InitializeAsync();
            await work(database);
        }
        finally
        {
            using var connection = new SqliteConnection(database.GetConnectionString());
            SqliteConnection.ClearPool(connection);
            File.Delete(path);
        }
    });
}
