using System.Windows;
using System.Windows.Controls;
using System.Data.Common;
using Orbit.App.ViewModels;
using Orbit.Core.Models;

namespace Orbit.App.Views;

internal enum SectorEditMode { Editor, ChooseAction, ChooseFolder, ChooseWebsite }

public partial class RadialMenuView : UserControl
{
    private RadialMenuViewModel? _viewModel;
    private bool _openingAssignment;

    public RadialMenuView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            BindPreview(e.NewValue as RadialMenuViewModel);
        };
        Loaded += (_, _) => BindPreview(DataContext as RadialMenuViewModel);
        Unloaded += (_, _) => BindPreview(null);
        RadialControl.SectorSelected += async (_, sector) =>
        {
            if (_viewModel != null)
            {
                _viewModel.SelectedSector = _viewModel.Sectors.FirstOrDefault(item => item.Id == sector.Id);
                if (!sector.HasAssignment) await ChooseActionAsync();
            }
        };
    }

    private void BindPreview(RadialMenuViewModel? viewModel)
    {
        if (_viewModel != null) _viewModel.PreviewChanged -= RefreshPreview;
        _viewModel = viewModel;
        if (_viewModel != null) _viewModel.PreviewChanged += RefreshPreview;
        RefreshPreview(this, EventArgs.Empty);
    }

    private void RefreshPreview(object? sender, EventArgs e)
    {
        var menu = _viewModel?.CurrentMenu;
        RadialControl.SetContextInfo(menu?.Name ?? "Orbit");
        RadialControl.SetMenu(menu);
    }

    private async void DeleteMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel?.CurrentMenu is not RadialMenu menu) return;
        if (Confirm($"Delete “{menu.Name}” and its sectors?", "Delete menu"))
            await _viewModel.DeleteConfirmedMenuAsync();
    }

    private async void RestoreStarter_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is { } vm &&
            Confirm("Create a fresh starter menu and make it the default for the current profile?", "Restore starter menu"))
            await vm.RestoreStarterAsync();
    }

    private async void ChooseAction_Click(object sender, RoutedEventArgs e) => await ChooseActionAsync();

    internal async Task<bool> ChooseActionAsync()
    {
        if (_openingAssignment || _viewModel is not { SelectedSector: { } sector, CanEdit: true } vm) return false;
        _openingAssignment = true;
        try
        {
            var options = await vm.GetAssignmentsAsync();
            if (!ReferenceEquals(vm.SelectedSector, sector) || !IsVisible) return false;
            var picker = new ActionPickerWindow(options, allowDirectActions: true) { Owner = Window.GetWindow(this) };
            if (picker.ShowDialog() == true && picker.Selection is { } selection)
            {
                await vm.AssignAsync(selection);
                return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is DbException or System.IO.IOException or UnauthorizedAccessException)
        {
            vm.Status = "Orbit could not load the action picker.";
            return false;
        }
        finally { _openingAssignment = false; }
    }

    internal Task<bool> ChooseFolderAsync() => ChooseDirectAsync(ActionPickerWindow.ChooseFolder);

    internal Task<bool> ChooseWebsiteAsync() => ChooseDirectAsync(WebsiteLinkWindow.Choose);

    private async Task<bool> ChooseDirectAsync(Func<Window, ActionAssignment?> choose)
    {
        if (_openingAssignment || _viewModel is not { SelectedSector: { } sector, CanEdit: true } vm ||
            Window.GetWindow(this) is not { } owner) return false;
        _openingAssignment = true;
        try
        {
            if (choose(owner) is { } assignment && ReferenceEquals(sector, vm.SelectedSector))
            {
                await vm.AssignAsync(assignment);
                return true;
            }
            return false;
        }
        finally { _openingAssignment = false; }
    }

    private async void Website_Click(object sender, RoutedEventArgs e) => await ChooseWebsiteAsync();

    private async void Folder_Click(object sender, RoutedEventArgs e) => await ChooseFolderAsync();

    private async void CreateAction_Click(object sender, RoutedEventArgs e)
    {
        if (_openingAssignment || _viewModel is not { SelectedSector: { } sector, CanEdit: true } vm) return;
        _openingAssignment = true;
        try
        {
            var action = await ActionsView.CreateAsync(Window.GetWindow(this), vm.ActionEditor);
            if (action != null && ReferenceEquals(sector, vm.SelectedSector))
                await vm.AssignAsync(new(action.Id, action.Name, AssignmentKind.Action,
                    ActionConfiguration.Category(action.Type), action.IconGlyph, action.Description));
        }
        finally { _openingAssignment = false; }
    }

    private async void InstallPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel?.PresetPreview is not { CanInstall: true } preset) return;
        if (Confirm($"Install “{preset.MenuName}” as a new menu? Review its listed actions, targets and arguments before installing. Actions run only when selected.", "Install preset"))
            await _viewModel.InstallConfirmedPresetAsync();
    }

    private bool Confirm(string message, string title)
    {
        var owner = Window.GetWindow(this);
        return MessageBox.Show(owner, message, title, MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    }
}
