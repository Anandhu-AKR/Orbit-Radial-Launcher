using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IHotkeyService _hotkeyService;
    private readonly ISettingsRepository _settingsRepo;
    private readonly IRepository<Profile> _profileRepo;

    [ObservableProperty]
    private string _currentPage = "Overview";

    [ObservableProperty]
    private string _activeProfileName = "Default";

    [ObservableProperty]
    private bool _areShortcutsEnabled = true;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    public OverviewViewModel OverviewVM { get; }
    public RadialMenuViewModel RadialMenuVM { get; }
    public ShortcutsViewModel ShortcutsVM { get; }
    public QuickTextViewModel QuickTextVM { get; }
    public ClipboardViewModel ClipboardVM { get; }
    public WorkflowsViewModel WorkflowsVM { get; }
    public ProfilesViewModel ProfilesVM { get; }
    public SettingsViewModel SettingsVM { get; }
    public ActionsViewModel ActionsVM { get; }

    public MainViewModel(
        IHotkeyService hotkeyService,
        ISettingsRepository settingsRepo,
        IRepository<Profile> profileRepo,
        OverviewViewModel overviewVM,
        RadialMenuViewModel radialMenuVM,
        ShortcutsViewModel shortcutsVM,
        QuickTextViewModel quickTextVM,
        ClipboardViewModel clipboardVM,
        WorkflowsViewModel workflowsVM,
        ProfilesViewModel profilesVM,
        SettingsViewModel settingsVM,
        ActionsViewModel actionsVM)
    {
        _hotkeyService = hotkeyService;
        _settingsRepo = settingsRepo;
        _profileRepo = profileRepo;

        OverviewVM = overviewVM;
        RadialMenuVM = radialMenuVM;
        ShortcutsVM = shortcutsVM;
        QuickTextVM = quickTextVM;
        ClipboardVM = clipboardVM;
        WorkflowsVM = workflowsVM;
        ProfilesVM = profilesVM;
        SettingsVM = settingsVM;
        ActionsVM = actionsVM;
        ActionsVM.ActionSaved += RadialMenuVM.RefreshSavedAction;
    }

    public async Task InitializeAsync()
    {
        var settings = await _settingsRepo.GetAsync();
        AreShortcutsEnabled = settings.GlobalShortcutsEnabled;

        var profiles = await _profileRepo.GetAllAsync();
        var active = profiles.FirstOrDefault(p => p.IsActive) ?? profiles.FirstOrDefault();
        if (active != null) ActiveProfileName = active.Name;

        await OverviewVM.LoadAsync();
        await ShortcutsVM.LoadAsync();
        await QuickTextVM.LoadAsync();
        await RadialMenuVM.LoadAsync();
        await WorkflowsVM.LoadAsync();
        await ProfilesVM.LoadAsync();
        await SettingsVM.LoadAsync();
        await ActionsVM.LoadAsync();
    }

    [RelayCommand]
    private async Task NavigateAsync(string? page)
    {
        if (string.IsNullOrWhiteSpace(page)) return;
        CurrentPage = page;
        if (page == "RadialMenu") await RadialMenuVM.LoadAsync();
        else if (page == "Actions") await ActionsVM.LoadAsync(ActionsVM.SelectedAction?.Id);
        else if (page == "Shortcuts") await ShortcutsVM.LoadAsync(ShortcutsVM.SelectedBinding?.Id);
        else if (page == "QuickText") await QuickTextVM.LoadAsync();
        else if (page == "Workflows") await WorkflowsVM.LoadAsync(WorkflowsVM.SelectedWorkflow?.Id);
        else if (page == "Settings") await SettingsVM.LoadAsync();
        else if (page == "Profiles") await ProfilesVM.LoadAsync();
        else if (page == "Overview") await OverviewVM.LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleKillSwitchAsync()
    {
        AreShortcutsEnabled = !AreShortcutsEnabled;
        _hotkeyService.SetEnabled(AreShortcutsEnabled);
        var settings = await _settingsRepo.GetAsync();
        settings.GlobalShortcutsEnabled = AreShortcutsEnabled;
        SettingsVM.Settings.GlobalShortcutsEnabled = AreShortcutsEnabled;
        await _settingsRepo.SaveAsync(settings);
        StatusMessage = AreShortcutsEnabled ? "Global shortcuts enabled" : "Global shortcuts disabled (Kill Switch active)";
    }
}
