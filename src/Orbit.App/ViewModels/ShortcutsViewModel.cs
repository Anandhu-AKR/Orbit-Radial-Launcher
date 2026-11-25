using System.Collections.ObjectModel;
using System.Data.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.App.Views;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

public partial class ShortcutsViewModel(
    IRepository<HotkeyBinding> repository, ISettingsRepository settings, ActionCatalog catalog,
    AppHotkeys coordinator, IHotkeyService hotkeys, AppDiagnostics diagnostics) : ObservableObject
{
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private HotkeyBinding? _selectedBinding;
    [ObservableProperty] private ActionAssignment? _destination;
    [ObservableProperty] private string _editingName = "";
    [ObservableProperty] private string _chord = "";
    [ObservableProperty] private bool _enabled = true;
    [ObservableProperty] private bool _activeProfileOnly;
    [ObservableProperty] private string _status = "";
    private bool _creating;
    private List<HotkeyBinding> _all = [];
    public ObservableCollection<HotkeyBinding> Hotkeys { get; } = [];
    public ObservableCollection<ActionAssignment> Destinations { get; } = [];
    internal async Task<IReadOnlyList<ActionAssignment>> GetPickerChoicesAsync() => [.. Destinations, .. await catalog.DiscoverApplicationsAsync()];

    internal void ChooseDestination(ActionAssignment choice)
    {
        if (!Destinations.Contains(choice)) Destinations.Add(choice);
        Destination = choice;
    }

    public async Task LoadAsync(string? id = null)
    {
        _all = (await repository.GetAllAsync()).Where(binding =>
            binding.Id is not ("radial_activation" or "quicktext_picker" or "window_switcher")).ToList();
        var choices = await catalog.LoadAsync();
        Destinations.Clear();
        foreach (var choice in choices.Where(item => item.Kind is AssignmentKind.Action or AssignmentKind.Snippet or AssignmentKind.Workflow))
            Destinations.Add(choice);
        Filter();
        SelectedBinding = Hotkeys.FirstOrDefault(binding => binding.Id == id);
    }

    partial void OnSearchQueryChanged(string value) => Filter();

    private void Filter()
    {
        Hotkeys.Clear();
        var query = SearchQuery.Trim();
        foreach (var binding in _all.Where(b => b.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            b.DisplayString.Contains(query, StringComparison.OrdinalIgnoreCase)))
            Hotkeys.Add(binding);
    }

    partial void OnSelectedBindingChanged(HotkeyBinding? value)
    {
        if (value == null) return;
        _creating = false;
        EditingName = value.Name;
        Chord = value.DisplayString;
        Enabled = value.IsEnabled;
        ActiveProfileOnly = !string.IsNullOrEmpty(value.ProfileId);
        Destination = Destinations.FirstOrDefault(d => d.Id == (d.Kind switch
        {
            AssignmentKind.Action => value.ActionId,
            AssignmentKind.Snippet => value.SnippetId,
            AssignmentKind.Workflow => value.WorkflowId,
            _ => null
        }));
        Status = Destination == null ? "Choose a replacement for the missing or disabled target." :
            hotkeys.IsRegistered(value) ? "Registered." : "Currently inactive.";
    }

    [RelayCommand]
    private void NewShortcut()
    {
        SelectedBinding = null;
        _creating = true;
        EditingName = "";
        Chord = "";
        Destination = null;
        Enabled = true;
        ActiveProfileOnly = false;
        Status = "Choose a target and enter a shortcut.";
    }

    [RelayCommand]
    private async Task SaveShortcutAsync()
    {
        var name = EditingName.Trim();
        if ((!_creating && SelectedBinding == null) || Destination is not { } destination || name.Length is 0 or > 120)
        {
            Status = "Choose New or select a shortcut, then enter its name, keys and target.";
            return;
        }

        var binding = AppHotkeys.Parse(SelectedBinding?.Id ?? Guid.NewGuid().ToString(), name, Chord);
        if (binding == null)
        {
            Status = "Enter one key with modifiers, such as Ctrl+Shift+F9.";
            return;
        }

        try
        {
            var current = await settings.GetAsync();
            if (Enabled && AppHotkeys.GetReservedShortcut(current, binding) is { } reserved)
            {
                Status = $"That key combination is assigned to {reserved}.";
                return;
            }
            binding.ProfileId = ActiveProfileOnly ? (SelectedBinding?.ProfileId is { Length: > 0 } profile ? profile : current.ActiveProfileId) : "";
            var other = _all.FirstOrDefault(b => b.Id != binding.Id && b.IsEnabled &&
                b.Modifiers == binding.Modifiers && b.VirtualKeyCode == binding.VirtualKeyCode &&
                (string.IsNullOrEmpty(binding.ProfileId) || string.IsNullOrEmpty(b.ProfileId) || b.ProfileId == binding.ProfileId));
            if (Enabled && other != null)
            {
                Status = $"That key combination is assigned to {other.Name}.";
                return;
            }

            binding.IsEnabled = Enabled;
            if (destination.Kind is AssignmentKind.Application or AssignmentKind.PackagedApplication)
            {
                if (await catalog.MaterializeAsync(destination) is not { } action)
                {
                    Status = "The selected application is no longer available.";
                    return;
                }
                binding.ActionId = action.Id;
            }
            else binding.ActionId = destination.Kind == AssignmentKind.Action ? destination.Id : null;
            binding.SnippetId = destination.Kind == AssignmentKind.Snippet ? destination.Id : null;
            binding.WorkflowId = destination.Kind == AssignmentKind.Workflow ? destination.Id : null;
            bool saved = _creating ? await repository.InsertAsync(binding) : await repository.UpdateAsync(binding);
            if (!saved)
            {
                Status = "Orbit could not save the shortcut.";
                return;
            }

            var failed = await coordinator.ApplyAsync(current);
            SearchQuery = "";
            await LoadAsync(binding.Id);
            Status = failed.Any(item => item.Id == binding.Id) ? "Saved, but Windows reports a shortcut conflict." :
                hotkeys.IsRegistered(binding) ? "Saved and registered." : "Saved. The shortcut is inactive for the current settings.";
        }
        catch (DbException ex)
        {
            diagnostics.Record("Shortcuts", "Save shortcut", ex);
            Status = "Orbit could not save the shortcut.";
        }
    }

    internal async Task DeleteConfirmedAsync()
    {
        if (SelectedBinding is not { } binding) return;
        try
        {
            if (!await repository.DeleteAsync(binding.Id))
            {
                Status = "The shortcut no longer exists.";
                return;
            }
            hotkeys.Unregister(binding);
            await LoadAsync();
            Status = "Shortcut deleted.";
        }
        catch (DbException ex)
        {
            diagnostics.Record("Shortcuts", "Delete shortcut", ex);
            Status = "Orbit could not delete the shortcut.";
        }
    }
}
