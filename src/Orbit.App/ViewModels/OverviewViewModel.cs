using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

public partial class OverviewViewModel : ObservableObject
{
    private readonly ISnippetRepository _snippetRepo;
    private readonly IHotkeyService _hotkeys;
    private readonly IRepository<Workflow> _workflowRepo;
    private readonly IRepository<ExecutionLog> _logRepo;
    private readonly INotificationService _notificationService;

    [ObservableProperty] private int _totalSnippets;
    [ObservableProperty] private int _totalHotkeys;
    [ObservableProperty] private int _totalWorkflows;
    [ObservableProperty] private int _favoriteSnippets;

    public ObservableCollection<Snippet> RecentFavorites { get; } = new();
    public ObservableCollection<ExecutionLog> RecentLogs { get; } = new();

    public event EventHandler? RequestOpenRadialMenu;
    public event EventHandler? RequestOpenQuickTextPicker;

    public OverviewViewModel(
        ISnippetRepository snippetRepo,
        IHotkeyService hotkeys,
        IRepository<Workflow> workflowRepo,
        IRepository<ExecutionLog> logRepo,
        INotificationService notificationService)
    {
        _snippetRepo = snippetRepo;
        _hotkeys = hotkeys;
        _workflowRepo = workflowRepo;
        _logRepo = logRepo;
        _notificationService = notificationService;
    }

    public async Task LoadAsync()
    {
        var snippets = await _snippetRepo.GetAllAsync();
        var workflows = await _workflowRepo.GetAllAsync();
        var logs = await _logRepo.GetAllAsync();

        TotalSnippets = snippets.Count;
        TotalHotkeys = _hotkeys.GetRegisteredHotkeys().Count;
        TotalWorkflows = workflows.Count;
        FavoriteSnippets = snippets.Count(s => s.IsFavorite);

        RecentFavorites.Clear();
        foreach (var s in snippets.Where(s => s.IsFavorite).Take(5))
            RecentFavorites.Add(s);

        RecentLogs.Clear();
        foreach (var l in logs.Take(8))
            RecentLogs.Add(l);
    }

    [RelayCommand]
    private void TriggerRadialMenu()
    {
        RequestOpenRadialMenu?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void TriggerQuickTextPicker()
    {
        RequestOpenQuickTextPicker?.Invoke(this, EventArgs.Empty);
    }
}
