using System.Collections.ObjectModel;
using System.Data.Common;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Repositories;

namespace Orbit.App.ViewModels;

public partial class ActionsViewModel(
    IRepository<OrbitAction> actionRepo, ISnippetRepository snippets,
    ActionExecutorRegistry registry,
    INotificationService notifications,
    ILogger<ActionsViewModel> logger) : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanTest))] private OrbitAction? _selectedAction;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasEditor), nameof(ShowsTextTarget), nameof(ShowsSnippetTarget),
        nameof(RecordsShortcut), nameof(CanBrowse), nameof(ShowsWorkingDirectory), nameof(ShowsBrowser))] private ActionChoice? _selectedType;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _target = "";
    [ObservableProperty] private string _arguments = "";
    [ObservableProperty] private string _workingDirectory = "";
    [ObservableProperty] private string _browserExecutable = "";
    [ObservableProperty] private string _targetProcess = "";
    [ObservableProperty] private string _inputDelay = "0";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _usage = "";
    [ObservableProperty] private bool _enabled = true;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _category = "All categories";
    [ObservableProperty] private bool _assignmentEditor;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEdit))] private bool _isBusy;
    private bool _creating;

    public bool HasEditor => SelectedType != null;
    public bool ShowsTextTarget => SelectedType?.TargetLabel != null && !ShowsSnippetTarget;
    public bool ShowsSnippetTarget => SelectedType?.Type == ActionType.InsertSnippet;
    public bool RecordsShortcut => SelectedType?.Type == ActionType.SendKeyboardShortcut;
    public bool ShowsWorkingDirectory => SelectedType?.Type is ActionType.LaunchApplication or ActionType.LaunchWithArguments;
    public bool ShowsBrowser => SelectedType?.Type == ActionType.OpenWebsite;
    public bool CanBrowse => SelectedType?.Type is ActionType.LaunchApplication or ActionType.LaunchWithArguments or
        ActionType.OpenFile or ActionType.OpenFolder or ActionType.LaunchTerminal;
    public ObservableCollection<Snippet> AvailableSnippets { get; } = [];
    public bool CanEdit => !IsBusy;
    public IReadOnlyList<ActionChoice> ActionTypes => ActionConfiguration.Choices.Where(choice =>
        registry.Supports(choice.Type) || ActionConfiguration.OpensOverlay(choice.Type)).ToArray();
    public ObservableCollection<OrbitAction> Actions { get; } = [];
    public IEnumerable<string> Categories => ActionConfiguration.Choices.Select(choice => ActionConfiguration.Category(choice.Type))
        .Concat(Actions.Select(action => ActionConfiguration.Category(action.Type))).Distinct().Order().Prepend("All categories");
    private ICollectionView? _filteredActions;
    public ICollectionView FilteredActions => _filteredActions ??= new ListCollectionView(Actions) { Filter = Matches };
    public bool CanTest => IsSafeToTest(SelectedAction);

    internal static bool IsSafeToTest(OrbitAction? action) => action is { IsEnabled: true, Type: ActionType.LaunchApplication or
        ActionType.LaunchWithArguments or ActionType.OpenWebsite or ActionType.OpenFile or ActionType.OpenFolder or
        ActionType.OpenFileExplorer or ActionType.OpenSettings or ActionType.OpenTaskManager or
        ActionType.ShowNotification or ActionType.Wait };
    internal event Action<OrbitAction>? ActionSaved;

    private bool Matches(object item) => item is OrbitAction action &&
        (Category == "All categories" || Category == ActionConfiguration.Category(action.Type)) &&
        (action.Name.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase) ||
         action.Description.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase));

    partial void OnSearchChanged(string value) => FilteredActions.Refresh();
    partial void OnCategoryChanged(string value) => FilteredActions.Refresh();

    public async Task LoadAsync(string? selectId = null)
    {
        var items = await actionRepo.GetAllAsync();
        var snippetList = await snippets.GetAllAsync();
        SelectedAction = null;
        AvailableSnippets.Clear();
        foreach (var snippet in snippetList) AvailableSnippets.Add(snippet);
        Actions.Clear();
        foreach (var item in items) Actions.Add(item);
        OnPropertyChanged(nameof(Categories));
        SelectedAction = Actions.FirstOrDefault(action => action.Id == selectId) ?? Actions.FirstOrDefault();
    }

    partial void OnSelectedActionChanged(OrbitAction? value)
    {
        _creating = false;
        SelectedType = ActionTypes.FirstOrDefault(choice => choice.Type == value?.Type);
        Name = value?.Name ?? "";
        Description = value?.Description ?? "";
        Target = value?.Type == ActionType.SendKeyboardShortcut && !string.IsNullOrEmpty(value.Arguments)
            ? value.Arguments : value?.Target ?? "";
        Arguments = value?.Arguments ?? "";
        WorkingDirectory = value?.WorkingDirectory ?? "";
        BrowserExecutable = value?.BrowserExecutable ?? "";
        TargetProcess = value?.TargetProcess ?? "";
        InputDelay = (value?.InputDelayMs ?? 0).ToString();
        Enabled = value?.IsEnabled ?? true;
        Status = value != null && SelectedType == null ?
            registry.Supports(value.Type) ? "This action type has no editor here." : "This action type has no registered executor." : "";
        Usage = "";
    }

    [RelayCommand]
    private void NewAction()
    {
        if (IsBusy) return;
        SelectedAction = null;
        _creating = true;
        SelectedType = ActionTypes.FirstOrDefault();
        Name = "";
        Description = "";
        Target = "";
        Arguments = "";
        WorkingDirectory = "";
        BrowserExecutable = "";
        TargetProcess = "";
        InputDelay = "0";
        Enabled = true;
        Status = "";
    }

    [RelayCommand]
    private void DuplicateAction()
    {
        if (IsBusy || SelectedAction == null || SelectedType == null) return;
        var (type, name, description, target, arguments, workingDirectory, browser, targetProcess, inputDelay, enabled) =
            (SelectedType, Name, Description, Target, Arguments, WorkingDirectory, BrowserExecutable, TargetProcess, InputDelay, Enabled);
        NewAction();
        SelectedType = type;
        Name = name[..Math.Min(name.Length, 113)] + " (copy)";
        Description = description;
        Target = target;
        Arguments = arguments;
        WorkingDirectory = workingDirectory;
        BrowserExecutable = browser;
        TargetProcess = targetProcess;
        InputDelay = inputDelay;
        Enabled = enabled;
    }

    [RelayCommand]
    private Task SaveActionAsync() => RunChangeAsync(async () =>
    {
        if (SelectedType is not { } choice || (!_creating && SelectedAction == null)) return;
        if (!registry.Supports(choice.Type) && !ActionConfiguration.OpensOverlay(choice.Type))
        {
            Status = "This action type has no registered executor.";
            return;
        }
        var name = Name.Trim();
        if (name.Length is 0 or > 120 || name.Any(char.IsControl))
        {
            Status = "Enter an action name between 1 and 120 characters.";
            return;
        }

        string target = choice.TargetLabel == null ? "" : (Target ?? "").Trim();
        if (choice.Type == ActionType.InsertSnippet && !AvailableSnippets.Any(snippet => snippet.Id == target))
        {
            Status = "Choose an existing snippet.";
            return;
        }
        string arguments = choice.ArgumentsLabel != null || ShowsBrowser ? Arguments : "";
        int delay = 0;
        if (RecordsShortcut && !int.TryParse(InputDelay, out delay))
        {
            Status = "Enter the shortcut delay as a whole number of milliseconds.";
            return;
        }

        var original = SelectedAction;
        var action = new OrbitAction
        {
            Id = original?.Id ?? Guid.NewGuid().ToString(),
            Name = name, Description = Description.Trim(), Type = choice.Type, Target = target, Arguments = arguments,
            WorkingDirectory = ShowsWorkingDirectory ? WorkingDirectory.Trim() : "",
            BrowserExecutable = ShowsBrowser ? BrowserExecutable.Trim() : "",
            TargetProcess = RecordsShortcut ? TargetProcess.Trim() : "",
            InputDelayMs = delay,
            CategoryName = original?.Type == choice.Type ? original.CategoryName : ActionConfiguration.Category(choice.Type),
            ProfileId = original?.ProfileId ?? "",
            IsEnabled = Enabled, IconGlyph = original?.IconGlyph ?? "\uE7FC",
            Color = original?.Color ?? "#6366F1", CreatedAt = original?.CreatedAt ?? DateTime.UtcNow
        };
        if (ActionConfiguration.ValidateSavedAction(action) is { } error)
        {
            Status = error;
            return;
        }
        bool saved = _creating ? await actionRepo.InsertAsync(action) : await actionRepo.UpdateAsync(action);
        if (!saved)
        {
            Status = "The action could not be saved.";
            return;
        }
        if (!AssignmentEditor)
        {
            Search = "";
            Category = "All categories";
            await LoadAsync(action.Id);
        }
        Status = "Action saved.";
        ActionSaved?.Invoke(action);
    });

    internal Task DeleteConfirmedActionAsync() => RunChangeAsync(async () =>
    {
        if (SelectedAction is not { } action) return;
        if (!await actionRepo.DeleteAsync(action.Id))
        {
            Status = "This action is already removed or still assigned. Clear or replace its assignments before deleting.";
            await LoadUsageAsync(action);
            return;
        }
        await LoadAsync();
        Status = "Action deleted.";
    });

    [RelayCommand]
    private Task FindUsageAsync() => RunChangeAsync(() =>
        SelectedAction is { } action ? LoadUsageAsync(action) : Task.CompletedTask);

    private async Task LoadUsageAsync(OrbitAction action)
    {
        if (actionRepo is not ActionRepository repository) return;
        var assignments = await repository.GetUsageAsync(action.Id);
        if (SelectedAction?.Id == action.Id)
            Usage = assignments.Count == 0 ? "No saved assignments." : string.Join(Environment.NewLine, assignments);
    }

    [RelayCommand]
    private async Task ExecuteActionAsync(OrbitAction? action)
    {
        if (!CanTest || action == null || action != SelectedAction) return;
        var result = await TestSavedAsync(action.Id);
        if (result.Success)
            notifications.ShowSuccess($"Executed {action.Name}");
        else
            notifications.ShowError(result.ErrorMessage ?? "Action failed.");
    }

    internal async Task<ActionResult> TestSavedAsync(string id)
    {
        var saved = await actionRepo.GetByIdAsync(id);
        return saved != null && IsSafeToTest(saved) ? await registry.ExecuteAsync(saved) :
            ActionResult.Fail("This action is unavailable or requires a target application or an interactive overlay.");
    }

    private async Task RunChangeAsync(Func<Task> change)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await change();
        }
        catch (DbException ex)
        {
            logger.LogError(ex, "Could not save an action library change");
            Status = "Orbit could not save the action library change.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
