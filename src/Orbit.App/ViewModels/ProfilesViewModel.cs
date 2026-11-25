using System.Collections.ObjectModel;
using System.Data.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.App.Views;

namespace Orbit.App.ViewModels;

public partial class ProfilesViewModel : ObservableObject
{
    private readonly IRepository<Profile> _profileRepo;
    private readonly ISettingsRepository _settingsRepo;
    private readonly INotificationService _notificationService;
    private readonly AppHotkeys _hotkeys;
    private readonly IRepository<ApplicationRule> _rules;
    private readonly IRepository<RadialMenu> _menus;

    [ObservableProperty] private Profile? _selectedProfile;
    [ObservableProperty] private ApplicationRule? _selectedRule;
    [ObservableProperty] private RadialMenu? _ruleMenu;
    [ObservableProperty] private string _ruleProcess = "";
    [ObservableProperty] private string _ruleTitle = "";
    [ObservableProperty] private bool _ruleEnabled = true;
    [ObservableProperty] private string _ruleStatus = "";
    public ObservableCollection<Profile> Profiles { get; } = new();
    public ObservableCollection<ApplicationRule> ApplicationRules { get; } = [];
    public ObservableCollection<RadialMenu> RuleMenus { get; } = [];
    private IReadOnlyList<ApplicationRule> _loadedRules = [];
    private IReadOnlyList<RadialMenu> _loadedMenus = [];

    public ProfilesViewModel(
        IRepository<Profile> profileRepo,
        ISettingsRepository settingsRepo,
        INotificationService notificationService, AppHotkeys hotkeys,
        IRepository<ApplicationRule> rules, IRepository<RadialMenu> menus)
    {
        _profileRepo = profileRepo;
        _settingsRepo = settingsRepo;
        _notificationService = notificationService;
        _hotkeys = hotkeys;
        _rules = rules;
        _menus = menus;
    }

    public async Task LoadAsync()
    {
        var list = await _profileRepo.GetAllAsync();
        _loadedRules = await _rules.GetAllAsync();
        _loadedMenus = await _menus.GetAllAsync();
        Profiles.Clear();
        foreach (var p in list) Profiles.Add(p);
        SelectedProfile = Profiles.FirstOrDefault(p => p.IsActive) ?? Profiles.FirstOrDefault();
    }

    partial void OnSelectedProfileChanged(Profile? value)
    {
        SelectedRule = null;
        RuleMenus.Clear();
        ApplicationRules.Clear();
        if (value == null) return;
        foreach (var menu in _loadedMenus.Where(menu => menu.ProfileId == value.Id || string.IsNullOrEmpty(menu.ProfileId)))
            RuleMenus.Add(menu);
        foreach (var rule in _loadedRules.Where(rule => rule.ProfileId == value.Id))
            ApplicationRules.Add(rule);
        NewRule();
    }

    partial void OnSelectedRuleChanged(ApplicationRule? value)
    {
        if (value == null) return;
        RuleProcess = value.ProcessName;
        RuleTitle = value.WindowTitlePattern;
        RuleMenu = RuleMenus.FirstOrDefault(menu => menu.Id == value.RadialMenuId);
        RuleEnabled = value.IsEnabled;
        RuleStatus = RuleMenu == null ? "Choose a menu to repair this rule." : "";
    }

    [RelayCommand]
    private void NewRule()
    {
        SelectedRule = null;
        RuleMenu = null;
        RuleProcess = "";
        RuleTitle = "";
        RuleEnabled = true;
        RuleStatus = "";
    }

    [RelayCommand]
    private async Task SaveRuleAsync()
    {
        if (SelectedProfile is not { } profile || RuleMenu is not { } menu ||
            ActionConfiguration.Validate(ActionType.FocusProcess, RuleProcess.Trim(), "") != null ||
            RuleTitle.Length > 240 || RuleTitle.Any(char.IsControl))
        {
            RuleStatus = "Choose a menu and enter a process name such as notepad.";
            return;
        }

        var process = RuleProcess.Trim();
        if (process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) process = process[..^4];
        if (process.Length == 0) { RuleStatus = "Enter the name of the application process."; return; }
        var old = SelectedRule;
        var rule = new ApplicationRule
        {
            Id = old?.Id ?? Guid.NewGuid().ToString(), ProfileId = profile.Id, RadialMenuId = menu.Id,
            ApplicationName = old != null && old.ProcessName == process ? old.ApplicationName : process, ProcessName = process,
            WindowTitlePattern = RuleTitle.Trim(), IsEnabled = RuleEnabled, Priority = old?.Priority ?? 100,
            IconGlyph = old?.IconGlyph ?? "\uE7AC", ExecutablePath = old?.ExecutablePath ?? ""
        };
        try
        {
            if (!await (old == null ? _rules.InsertAsync(rule) : _rules.UpdateAsync(rule)))
            {
                RuleStatus = "Orbit could not save the application rule.";
                return;
            }
            _loadedRules = await _rules.GetAllAsync();
            OnSelectedProfileChanged(profile);
            SelectedRule = ApplicationRules.FirstOrDefault(item => item.Id == rule.Id);
            RuleStatus = "Rule saved. It applies to the next radial invocation.";
        }
        catch (DbException)
        {
            RuleStatus = "Orbit could not save the application rule.";
        }
    }

    [RelayCommand]
    private async Task DeleteRuleAsync()
    {
        if (SelectedRule is not { } rule) return;
        try
        {
            if (await _rules.DeleteAsync(rule.Id))
            {
                _loadedRules = await _rules.GetAllAsync();
                OnSelectedProfileChanged(SelectedProfile);
                RuleStatus = "Rule deleted.";
            }
        }
        catch (DbException)
        {
            RuleStatus = "Orbit could not delete the application rule.";
        }
    }

    [RelayCommand]
    private async Task ActivateProfileAsync(Profile? profile)
    {
        if (profile == null) return;
        foreach (var p in Profiles)
        {
            p.IsActive = (p.Id == profile.Id);
            await _profileRepo.UpdateAsync(p);
        }
        var settings = await _settingsRepo.GetAsync();
        settings.ActiveProfileId = profile.Id;
        await _settingsRepo.SaveAsync(settings);
        await _hotkeys.ApplyAsync(settings);
        _notificationService.ShowSuccess($"Profile '{profile.Name}' activated");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task CreateProfileAsync()
    {
        var p = new Profile { Name = "Custom Profile", IconGlyph = "", Color = "#8B5CF6" };
        await _profileRepo.InsertAsync(p);
        Profiles.Add(p);
        SelectedProfile = p;
        _notificationService.ShowSuccess("Profile created");
    }

    [RelayCommand]
    private async Task DeleteProfileAsync(Profile? profile)
    {
        if (profile == null) return;
        if (profile.IsDefault || profile.IsActive)
        {
            _notificationService.ShowError("Switch away from the active profile before deleting it. The default profile cannot be deleted.");
            return;
        }
        await _profileRepo.DeleteAsync(profile.Id);
        Profiles.Remove(profile);
        SelectedProfile = Profiles.FirstOrDefault();
        _notificationService.ShowSuccess("Profile deleted");
    }
}
