using System.Collections.ObjectModel;
using System.Data.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Presets;
using Orbit.Infrastructure.Repositories;

namespace Orbit.App.ViewModels;

public partial class RadialMenuViewModel(
    IRepository<RadialMenu> menuRepo,
    IRepository<OrbitAction> actionRepo,
    PresetService presets,
    ISettingsRepository settings,
    INotificationService notifications,
    ILogger<RadialMenuViewModel> logger,
    ActionCatalog catalog, ActionExecutorRegistry registry, ActionsViewModel actionEditor,
    IRepository<Workflow> workflows, StarterMenuService? starterMenu = null) : ObservableObject
{
    private readonly Dictionary<string, RadialMenu> _drafts = new(StringComparer.Ordinal);
    [ObservableProperty] private RadialMenu? _selectedMenu;
    [ObservableProperty] private RadialMenu? _currentMenu;
    [ObservableProperty] private RadialSector? _selectedSector;
    [ObservableProperty] private OrbitAction? _selectedAction;
    [ObservableProperty] private Preset? _selectedPreset;
    [ObservableProperty] private PresetPreview? _presetPreview;
    [ObservableProperty] private string _status = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEdit))] private bool _isBusy;

    public ObservableCollection<RadialMenu> Menus { get; } = [];
    public ObservableCollection<RadialSector> Sectors { get; } = [];
    public ObservableCollection<OrbitAction> AvailableActions { get; } = [];
    public ObservableCollection<Preset> Presets { get; } = [];
    public bool CanEdit => !IsBusy;
    public IReadOnlyList<int> SupportedSectorCounts { get; } = [4, 6, 8, 10, 12];
    public IReadOnlyList<double> MenuSizes { get; } = [120, 150, 180];
    public double MenuSize
    {
        get => CurrentMenu?.OuterRadius ?? 180;
        set
        {
            if (CurrentMenu == null || !MenuSizes.Contains(value) || value <= CurrentMenu.InnerRadius) return;
            CurrentMenu.OuterRadius = value;
            OnPropertyChanged();
            PreviewChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    internal event EventHandler? PreviewChanged;
    internal ActionsViewModel ActionEditor => actionEditor;
    public bool CanTestAssignment => ActionsViewModel.IsSafeToTest(
        AvailableActions.FirstOrDefault(action => action.Id == SelectedSector?.ActionId));
    private IReadOnlyList<Workflow> _workflows = [];
    public string AssignmentStatus
    {
        get
        {
            if (SelectedSector is not { } sector) return "";
            if (!sector.HasAssignment) return "Unassigned";
            if (sector.SubMenuId is { Length: > 0 } submenuId)
                return Menus.FirstOrDefault(menu => menu.Id == submenuId) is { } menu ?
                    $"Submenu · {menu.Name}" : "Repair needed · The assigned submenu is missing.";
            if (sector.ActionId is { Length: > 0 } actionId)
            {
                var action = AvailableActions.FirstOrDefault(item => item.Id == actionId);
                if (action == null) return "Repair needed · The assigned action is missing.";
                if (!action.IsEnabled) return $"Disabled · {action.Name}";
                if (!registry.Supports(action.Type) && !ActionConfiguration.OpensOverlay(action.Type))
                    return $"Repair needed · No executor for {action.Type}.";
                if (ActionConfiguration.ValidateSavedAction(action) is { } error)
                    return $"Repair needed · {error}";
                return $"Action · {action.Name}";
            }
            var workflow = _workflows.FirstOrDefault(item => item.Id == sector.WorkflowId);
            return workflow == null ? "Repair needed · The assigned workflow is missing." :
                workflow.IsEnabled ? $"Workflow · {workflow.Name}" : $"Disabled · {workflow.Name}";
        }
    }

    public Task LoadAsync() => RunAsync("load menus", async () =>
    {
        var sectorId = SelectedSector?.Id;
        await ReloadActionsAsync();
        _workflows = await workflows.GetAllAsync();
        await ReloadMenusAsync(SelectedMenu?.Id);
        if (sectorId != null) RefreshSectors(sectorId);
        Presets.Clear();
        foreach (var preset in await presets.GetPresetsAsync())
            Presets.Add(preset);
        SelectedPreset = Presets.FirstOrDefault();
    });

    partial void OnSelectedMenuChanged(RadialMenu? value)
    {
        if (value == null)
            CurrentMenu = null;
        else if (_drafts.TryGetValue(value.Id, out var draft))
            CurrentMenu = draft;
        else
            CurrentMenu = _drafts[value.Id] = Clone(value, copy: false);
        RefreshSectors();
        OnPropertyChanged(nameof(MenuSize));
    }

    partial void OnSelectedSectorChanged(RadialSector? value)
    {
        SelectedAction = AvailableActions.FirstOrDefault(action => action.Id == value?.ActionId);
        OnPropertyChanged(nameof(AssignmentStatus));
        OnPropertyChanged(nameof(CanTestAssignment));
    }

    internal bool SelectPersistedSector(string menuId, string sectorId)
    {
        if (Menus.FirstOrDefault(menu => menu.Id == menuId) is not { } menu) return false;
        SelectedMenu = menu;
        SelectedSector = Sectors.FirstOrDefault(sector => sector.Id == sectorId);
        return SelectedSector != null;
    }

    internal async Task<IReadOnlyList<ActionAssignment>> GetAssignmentsAsync()
    {
        var saved = await catalog.LoadAsync(CurrentMenu?.Id);
        return [.. saved, .. await catalog.DiscoverApplicationsAsync()];
    }

    internal Task AssignAsync(ActionAssignment choice) => RunAsync("assign an action", async () =>
    {
        if (SelectedSector is not { } sector) return;
        string? id = choice.Id;
        if (choice.Kind is AssignmentKind.Snippet or AssignmentKind.Application or AssignmentKind.PackagedApplication
            or AssignmentKind.Bookmark or AssignmentKind.Favorite or AssignmentKind.Folder or AssignmentKind.Website)
        {
            id = (await catalog.MaterializeAsync(choice))?.Id;
            choice = choice with { Kind = AssignmentKind.Action };
        }
        if (id == null)
        {
            Status = "The selected item is no longer available.";
            return;
        }
        await ReloadActionsAsync();
        _workflows = await workflows.GetAllAsync();
        ApplyAssignment(sector, choice, id);
    });

    [RelayCommand]
    private Task TestAssignmentAsync() => RunAsync("test the assigned action", async () =>
    {
        if (SelectedSector?.ActionId is not { } id || !CanTestAssignment) return;
        var result = await actionEditor.TestSavedAsync(id);
        Status = result.Success ? "The assigned action completed." : result.ErrorMessage ?? "The assigned action failed.";
    });

    private async Task ReloadActionsAsync()
    {
        var items = await actionRepo.GetAllAsync();
        AvailableActions.Clear();
        foreach (var action in items) AvailableActions.Add(action);
    }

    internal void RefreshSavedAction(OrbitAction saved)
    {
        var previous = AvailableActions.FirstOrDefault(action => action.Id == saved.Id);
        if (previous == null)
            AvailableActions.Add(saved);
        else
            AvailableActions[AvailableActions.IndexOf(previous)] = saved;
        if (SelectedSector?.ActionId == saved.Id)
            OnSelectedSectorChanged(SelectedSector);
    }

    private void ApplyAssignment(RadialSector sector, ActionAssignment choice, string id)
    {
        var previousAction = AvailableActions.FirstOrDefault(item => item.Id == sector.ActionId);
        var previousName = previousAction?.Name ?? _workflows.FirstOrDefault(item => item.Id == sector.WorkflowId)?.Name ??
            Menus.FirstOrDefault(item => item.Id == sector.SubMenuId)?.Name;
        if (string.IsNullOrWhiteSpace(sector.Label) || sector.Label == "Unassigned" ||
            sector.Label == "Add action" || sector.Label == $"Action {sector.Index + 1}" ||
            sector.Label == previousName)
        {
            sector.Label = choice.Name[..Math.Min(120, choice.Name.Length)];
            if (previousAction == null || sector.IconGlyph == previousAction.IconGlyph || sector.IconGlyph == "\uE7FC")
                sector.IconGlyph = choice.Icon;
        }
        sector.ActionId = choice.Kind is AssignmentKind.Action or AssignmentKind.Snippet ? id : null;
        sector.WorkflowId = choice.Kind == AssignmentKind.Workflow ? id : null;
        sector.SubMenuId = choice.Kind == AssignmentKind.Submenu ? id : null;
        sector.IsEnabled = true;
        Status = "Save Menu to apply this assignment.";
        RefreshAssignment(sector);
    }

    [RelayCommand]
    private void AssignAction()
    {
        if (IsBusy || SelectedSector is not { } sector || SelectedAction is not { } action) return;
        ApplyAssignment(sector, new(action.Id, action.Name, AssignmentKind.Action, "", action.IconGlyph, ""), action.Id);
    }

    [RelayCommand]
    private void ClearAssignment()
    {
        if (IsBusy || SelectedSector is not { } sector) return;
        sector.ActionId = null;
        sector.WorkflowId = null;
        sector.SubMenuId = null;
        Status = "Save Menu to clear this assignment.";
        RefreshAssignment(sector);
    }

    private void RefreshAssignment(RadialSector sector)
    {
        int index = Sectors.IndexOf(sector);
        if (index >= 0) Sectors[index] = sector;
        SelectedSector = sector;
        OnSelectedSectorChanged(sector);
        OnPropertyChanged(nameof(SelectedSector));
        PreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSelectedPresetChanged(Preset? value) =>
        PresetPreview = value == null ? null : presets.Preview(value);

    private async Task ReloadMenusAsync(string? selectId)
    {
        var items = await menuRepo.GetAllAsync();
        SelectedMenu = null;
        Menus.Clear();
        foreach (var item in items)
            Menus.Add(item);
        SelectedMenu = Menus.FirstOrDefault(menu => menu.Id == selectId) ??
            Menus.FirstOrDefault(menu => menu.IsDefault) ?? Menus.FirstOrDefault();
    }

    private void RefreshSectors(string? selectedId = null)
    {
        Sectors.Clear();
        if (CurrentMenu != null)
        {
            foreach (var sector in CurrentMenu.Sectors.OrderBy(sector => sector.Index))
                Sectors.Add(sector);
        }
        SelectedSector = Sectors.FirstOrDefault(sector => sector.Id == selectedId) ?? Sectors.FirstOrDefault();
        PreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ChangeSectorCount(int count)
    {
        var menu = CurrentMenu;
        if (IsBusy || menu == null || !SupportedSectorCounts.Contains(count)) return;
        var selectedId = SelectedSector?.Id;
        var sectors = menu.Sectors.OrderBy(sector => sector.Index).Take(count).ToList();
        while (sectors.Count < count)
        {
            sectors.Add(new RadialSector
            {
                MenuId = menu.Id, Index = sectors.Count, Label = "Unassigned"
            });
        }
        menu.SectorCount = count;
        menu.Sectors = sectors;
        Status = "Save the menu to apply the new sector count.";
        RefreshSectors(selectedId);
    }

    [RelayCommand]
    private Task SaveSectorAsync() => RunAsync("save menu", async () =>
    {
        var menu = CurrentMenu;
        if (menu == null) return;
        var name = menu.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || name.Any(char.IsControl))
        {
            Status = "Enter a menu name between 1 and 120 characters.";
            return;
        }
        if (menu.Sectors.Any(sector => !IsColor(sector.Color) || string.IsNullOrWhiteSpace(sector.Label) ||
            sector.Label.Length > 120 || sector.IconGlyph?.Length > 16))
        {
            Status = "Each sector needs a label, a valid hex color and an icon of at most 16 characters.";
            return;
        }
        menu.Name = name;
        if (!await menuRepo.UpdateAsync(menu))
        {
            Status = "The menu was removed before it could be saved.";
            return;
        }
        string? sectorId = SelectedSector?.Id;
        _drafts.Remove(menu.Id);
        if (menu.IsDefault)
        {
            foreach (var draft in _drafts.Values.Where(draft => draft.ProfileId == menu.ProfileId))
                draft.IsDefault = false;
        }
        await ReloadMenusAsync(menu.Id);
        RefreshSectors(sectorId);
        Status = "Menu saved.";
    });

    [RelayCommand]
    private Task CreateMenuAsync() => RunAsync("create menu", async () =>
    {
        string profileId = (await settings.GetAsync()).ActiveProfileId;
        var menu = new RadialMenu
        {
            Name = "New menu", SectorCount = 6, ProfileId = profileId,
            IsDefault = !Menus.Any(menu => menu.ProfileId == profileId && menu.IsDefault)
        };
        for (int i = 0; i < menu.SectorCount; i++)
            menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = "Unassigned" });
        await InsertAndSelectAsync(menu);
    });

    [RelayCommand]
    private Task DuplicateMenuAsync() => RunAsync("duplicate menu", async () =>
    {
        if (SelectedMenu is { } saved)
            await InsertAndSelectAsync(Clone(saved, copy: true));
    });

    internal Task RestoreStarterAsync() => RunAsync("restore the starter menu", async () =>
    {
        if (starterMenu == null) return;
        var profile = (await settings.GetAsync()).ActiveProfileId;
        var id = await starterMenu.CreateAsync(profile, initial: false, glass: true);
        foreach (var draft in _drafts.Values.Where(draft => draft.ProfileId == profile))
            draft.IsDefault = false;
        await ReloadActionsAsync();
        await ReloadMenusAsync(id);
        Status = "A starter menu was created and made the default for this profile.";
    });

    [RelayCommand]
    private void MoveSectorUp() => MoveSector(-1);

    [RelayCommand]
    private void MoveSectorDown() => MoveSector(1);

    private void MoveSector(int delta)
    {
        if (IsBusy || CurrentMenu == null || SelectedSector is not { } sector) return;
        int index = Sectors.IndexOf(sector);
        int destination = index + delta;
        if (index < 0 || destination < 0 || destination >= Sectors.Count) return;
        var items = Sectors.ToList();
        (items[index], items[destination]) = (items[destination], items[index]);
        for (int i = 0; i < items.Count; i++)
            items[i].Index = i;
        CurrentMenu.Sectors = items;
        RefreshSectors(sector.Id);
    }

    internal Task DeleteConfirmedMenuAsync() => RunAsync("delete menu", async () =>
    {
        if (CurrentMenu is not { } menu) return;
        if (!await menuRepo.DeleteAsync(menu.Id))
        {
            Status = "The menu no longer exists.";
            return;
        }
        _drafts.Remove(menu.Id);
        foreach (var draft in _drafts.Values)
        {
            if (draft.ParentMenuId == menu.Id) draft.ParentMenuId = null;
            foreach (var sector in draft.Sectors.Where(sector => sector.SubMenuId == menu.Id))
                sector.SubMenuId = null;
        }
        await ReloadMenusAsync(null);
        Status = "Menu deleted.";
    });

    internal Task InstallConfirmedPresetAsync() => RunAsync("install preset", async () =>
    {
        if (SelectedPreset is not { } preset || PresetPreview is not { CanInstall: true }) return;
        string profileId = (await settings.GetAsync()).ActiveProfileId;
        var menuId = await presets.InstallAsMenuAsync(preset.Id, profileId);
        if (menuId == null)
        {
            Status = "The preset could not be installed.";
            return;
        }

        var actions = await actionRepo.GetAllAsync();
        AvailableActions.Clear();
        foreach (var action in actions)
            AvailableActions.Add(action);
        await ReloadMenusAsync(menuId);
        Status = "Preset installed. Choose Use as default and save to open it with the main radial shortcut.";
    });

    private async Task InsertAndSelectAsync(RadialMenu menu)
    {
        if (!await menuRepo.InsertAsync(menu))
        {
            Status = "The menu could not be created.";
            return;
        }
        await ReloadMenusAsync(menu.Id);
        Status = "Menu created.";
    }

    private async Task RunAsync(string operation, Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await action();
        }
        catch (DbException ex)
        {
            logger.LogError(ex, "Could not {Operation}", operation);
            Status = $"Orbit could not {operation}.";
            notifications.ShowError(Status);
        }
        catch (MenuAssignmentException ex)
        {
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool IsColor(string? value) =>
        value is { Length: 7 or 9 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    private static RadialMenu Clone(RadialMenu source, bool copy)
    {
        var target = new RadialMenu
        {
            Id = copy ? Guid.NewGuid().ToString() : source.Id,
            Name = copy ? source.Name[..Math.Min(113, source.Name.Length)] + " (copy)" : source.Name,
            SectorCount = source.SectorCount, InnerRadius = source.InnerRadius, OuterRadius = source.OuterRadius,
            ProfileId = source.ProfileId, Description = source.Description,
            ParentMenuId = copy ? null : source.ParentMenuId, IsDefault = !copy && source.IsDefault
        };
        target.Sectors = source.Sectors.Select(sector => new RadialSector
        {
            Id = copy ? Guid.NewGuid().ToString() : sector.Id,
            MenuId = target.Id, Index = sector.Index, Label = sector.Label,
            Color = sector.Color, IconGlyph = sector.IconGlyph,
            ActionId = sector.ActionId, WorkflowId = sector.WorkflowId,
            SubMenuId = sector.SubMenuId, IsEnabled = sector.IsEnabled
        }).ToList();
        return target;
    }
}
