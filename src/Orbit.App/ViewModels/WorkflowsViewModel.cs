using System.Collections.ObjectModel;
using System.Data.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Repositories;
using Orbit.Workflows.Engine;

namespace Orbit.App.ViewModels;

public partial class WorkflowsViewModel(
    IRepository<Workflow> workflowRepo, ISnippetRepository snippets,
    WorkflowEngine workflowEngine,
    INotificationService notifications,
    ILogger<WorkflowsViewModel> logger,
    ActionCatalog? catalog = null) : ObservableObject
{
    private readonly Dictionary<string, Workflow> _drafts = new(StringComparer.Ordinal);

    [ObservableProperty] private Workflow? _selectedWorkflow;
    [ObservableProperty] private Workflow? _draft;
    [ObservableProperty] private WorkflowStep? _selectedStep;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEdit))] private bool _isExecuting;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEdit))] private bool _isSaving;
    [ObservableProperty] private string _executionStatus = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowsTextTarget), nameof(ShowsSnippetTarget))] private ActionChoice? _stepType;
    public bool ShowsSnippetTarget => StepType?.Type == ActionType.InsertSnippet;
    public bool ShowsTextTarget => StepType?.TargetLabel != null && !ShowsSnippetTarget;
    public string StepAssignment => SelectedStep?.ActionId is { } id ?
        _savedActions.FirstOrDefault(item => item.Id == id)?.Name ?? "Missing or disabled saved action" : "";
    public bool UsesStepParameters => SelectedStep?.ActionId == null;
    private IReadOnlyList<ActionAssignment> _savedActions = [];
    public ObservableCollection<Snippet> AvailableSnippets { get; } = [];

    public bool CanEdit => !IsExecuting && !IsSaving;
    public ObservableCollection<Workflow> Workflows { get; } = [];
    public ObservableCollection<WorkflowStep> SelectedSteps { get; } = [];
    public ObservableCollection<StepResult> Results { get; } = [];
    public IReadOnlyList<ActionChoice> ActionTypes => ActionConfiguration.Choices.Where(choice =>
        !ActionConfiguration.OpensOverlay(choice.Type)).ToArray();

    public async Task LoadAsync(string? selectId = null)
    {
        var all = await workflowRepo.GetAllAsync();
        var snippetList = await snippets.GetAllAsync();
        _savedActions = catalog == null ? [] : await catalog.LoadAsync(actionsOnly: true);
        SelectedWorkflow = null;
        AvailableSnippets.Clear();
        foreach (var snippet in snippetList) AvailableSnippets.Add(snippet);
        Workflows.Clear();
        foreach (var workflow in all) Workflows.Add(workflow);
        SelectedWorkflow = Workflows.FirstOrDefault(workflow => workflow.Id == selectId) ?? Workflows.FirstOrDefault();
    }

    partial void OnSelectedWorkflowChanged(Workflow? value)
    {
        if (value == null)
            Draft = null;
        else if (_drafts.TryGetValue(value.Id, out var draft))
            Draft = draft;
        else
            Draft = _drafts[value.Id] = Copy(value, duplicate: false);
        RefreshSteps();
    }

    partial void OnSelectedStepChanged(WorkflowStep? value)
    {
        StepType = ActionTypes.FirstOrDefault(choice => choice.Type == value?.ActionType);
        OnPropertyChanged(nameof(StepAssignment));
        OnPropertyChanged(nameof(UsesStepParameters));
    }

    internal IReadOnlyList<ActionAssignment> SavedActions => _savedActions;

    internal void AssignSavedAction(ActionAssignment? action)
    {
        if (!CanEdit || SelectedStep is not { } step) return;
        step.ActionId = action?.Id;
        if (action != null) step.Name = action.Name;
        RefreshSteps(step.Id);
    }

    partial void OnStepTypeChanged(ActionChoice? value)
    {
        if (value != null && SelectedStep != null)
            SelectedStep.ActionType = value.Type;
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ExecuteWorkflowAsync(Workflow? workflow, CancellationToken ct)
    {
        if (workflow == null || !CanEdit) return;
        IsExecuting = true;
        ExecutionStatus = $"Running {workflow.Name}…";
        Results.Clear();
        try
        {
            var saved = await workflowRepo.GetByIdAsync(workflow.Id);
            if (saved == null || !saved.IsEnabled)
            {
                ExecutionStatus = "This workflow is unavailable or disabled.";
                return;
            }
            if (!saved.Steps.Any(step => step.IsEnabled))
            {
                ExecutionStatus = "Save at least one enabled step before running.";
                return;
            }

            var result = await workflowEngine.ExecuteAsync(saved, ct);
            foreach (var step in result.Steps) Results.Add(step);
            int failed = result.Steps.Count(step => !step.Success);
            ExecutionStatus = $"{result.Status} · {result.Steps.Count} steps · {failed} unsuccessful";
        }
        catch (DbException ex)
        {
            logger.LogError(ex, "Could not load a workflow for execution");
            ExecutionStatus = "Orbit could not load the saved workflow.";
        }
        finally
        {
            IsExecuting = false;
        }
    }

    [RelayCommand]
    private Task CreateWorkflowAsync() => RunEditAsync(() =>
        InsertAsync(new Workflow { Name = "New workflow" }));

    [RelayCommand]
    private Task DuplicateWorkflowAsync() => RunEditAsync(async () =>
    {
        if (SelectedWorkflow != null) await InsertAsync(Copy(SelectedWorkflow, duplicate: true));
    });

    [RelayCommand]
    private Task SaveWorkflowAsync() => RunEditAsync(async () =>
    {
        if (Draft is not { } workflow) return;
        var name = workflow.Name.Trim();
        if (name.Length is 0 or > 120 || name.Any(char.IsControl))
        {
            ExecutionStatus = "Enter a workflow name between 1 and 120 characters.";
            return;
        }

        foreach (var step in workflow.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.Name) || step.DelayAfterMs is < 0 or > ActionConfiguration.MaximumWaitMs)
            {
                ExecutionStatus = "Every step needs a name and a valid delay.";
                return;
            }
            if (step.ActionId != null) continue;
            if (step.ActionType == ActionType.InsertSnippet && !AvailableSnippets.Any(snippet => snippet.Id == step.Target))
            {
                ExecutionStatus = $"Step {step.StepOrder + 1} needs an existing snippet.";
                return;
            }
            if (ActionConfiguration.Validate(step.ActionType, step.Target ?? "", step.Arguments) is { } error)
            {
                ExecutionStatus = $"Step {step.StepOrder + 1} — {error}";
                return;
            }
        }

        workflow.Name = name;
        if (!await workflowRepo.UpdateAsync(workflow))
        {
            ExecutionStatus = "This workflow no longer exists.";
            return;
        }
        _drafts.Remove(workflow.Id);
        await LoadAsync(workflow.Id);
        ExecutionStatus = "Workflow saved.";
    });

    [RelayCommand]
    private void AddStep()
    {
        if (!CanEdit || Draft is not { } workflow) return;
        var step = new WorkflowStep
        {
            WorkflowId = workflow.Id, Name = "Wait", ActionType = ActionType.Wait, Target = "250", DelayAfterMs = 0
        };
        workflow.Steps.Add(step);
        RefreshSteps(step.Id);
    }

    [RelayCommand]
    private void RemoveStep()
    {
        if (!CanEdit || Draft == null || SelectedStep == null) return;
        Draft.Steps.Remove(SelectedStep);
        RefreshSteps();
    }

    [RelayCommand] private void MoveStepUp() => MoveStep(-1);
    [RelayCommand] private void MoveStepDown() => MoveStep(1);

    internal Task DeleteConfirmedWorkflowAsync() => RunEditAsync(async () =>
    {
        if (SelectedWorkflow is not { } workflow) return;
        if (!await workflowRepo.DeleteAsync(workflow.Id))
        {
            ExecutionStatus = "This workflow was removed or is still assigned to a menu or shortcut.";
            return;
        }
        _drafts.Remove(workflow.Id);
        await LoadAsync();
        ExecutionStatus = "Workflow deleted.";
    });

    private void MoveStep(int delta)
    {
        if (!CanEdit || Draft == null || SelectedStep is not { } step) return;
        int index = Draft.Steps.IndexOf(step);
        int destination = index + delta;
        if (index < 0 || destination < 0 || destination >= Draft.Steps.Count) return;
        (Draft.Steps[index], Draft.Steps[destination]) = (Draft.Steps[destination], Draft.Steps[index]);
        RefreshSteps(step.Id);
    }

    private void RefreshSteps(string? selectedId = null)
    {
        SelectedSteps.Clear();
        if (Draft != null)
        {
            for (int index = 0; index < Draft.Steps.Count; index++)
            {
                Draft.Steps[index].StepOrder = index;
                SelectedSteps.Add(Draft.Steps[index]);
            }
        }
        SelectedStep = SelectedSteps.FirstOrDefault(step => step.Id == selectedId) ?? SelectedSteps.FirstOrDefault();
    }

    private async Task InsertAsync(Workflow workflow)
    {
        if (!await workflowRepo.InsertAsync(workflow))
        {
            ExecutionStatus = "The workflow could not be created.";
            return;
        }
        await LoadAsync(workflow.Id);
        ExecutionStatus = "Workflow created.";
    }

    private async Task RunEditAsync(Func<Task> edit)
    {
        if (!CanEdit) return;
        IsSaving = true;
        try
        {
            await edit();
        }
        catch (DbException ex)
        {
            logger.LogError(ex, "Could not save a workflow change");
            ExecutionStatus = "Orbit could not save the workflow change.";
            notifications.ShowError(ExecutionStatus);
        }
        catch (WorkflowActionException ex)
        {
            ExecutionStatus = ex.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static Workflow Copy(Workflow source, bool duplicate)
    {
        var target = new Workflow
        {
            Id = duplicate ? Guid.NewGuid().ToString() : source.Id,
            Name = duplicate ? source.Name[..Math.Min(source.Name.Length, 113)] + " (copy)" : source.Name,
            Description = source.Description, IconGlyph = source.IconGlyph, Color = source.Color,
            ProfileId = source.ProfileId, IsEnabled = source.IsEnabled,
            HotkeyId = duplicate ? null : source.HotkeyId,
            CreatedAt = duplicate ? DateTime.UtcNow : source.CreatedAt, ModifiedAt = source.ModifiedAt
        };
        target.Steps = source.Steps.OrderBy(step => step.StepOrder).Select(step => new WorkflowStep
        {
            Id = duplicate ? Guid.NewGuid().ToString() : step.Id, WorkflowId = target.Id,
            StepOrder = step.StepOrder, Name = step.Name, ActionType = step.ActionType,
            ActionId = step.ActionId,
            Target = step.ActionType == ActionType.SendKeyboardShortcut && !string.IsNullOrEmpty(step.Arguments)
                ? step.Arguments : step.Target,
            Arguments = step.ActionType == ActionType.SendKeyboardShortcut ? "" : step.Arguments,
            DelayAfterMs = step.DelayAfterMs,
            IsEnabled = step.IsEnabled, ContinueOnError = step.ContinueOnError
        }).ToList();
        return target;
    }
}
