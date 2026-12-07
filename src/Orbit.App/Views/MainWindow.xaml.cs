using System.ComponentModel;
using System.Windows;
using Orbit.App.ViewModels;
using Orbit.Core.Models;

namespace Orbit.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly OverlayLauncher _overlays;
    private bool _exiting;

    public MainWindow(MainViewModel vm, OverlayLauncher overlays)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = _vm;
        _overlays = overlays;

        Loaded += OnLoaded;
        _vm.OverviewVM.RequestOpenRadialMenu += OpenRadial;
        _vm.OverviewVM.RequestOpenQuickTextPicker += OpenQuickPicker;
    }

    private Task? _initTask;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        _initTask ??= _vm.InitializeAsync();
        await _initTask;
    }

    private async void OpenRadial(object? sender, EventArgs e) => await _overlays.ShowRadialAsync();
    private async void OpenQuickPicker(object? sender, EventArgs e) => await _overlays.ShowQuickPickerAsync();

    private void OpenRadialMenu_Click(object sender, RoutedEventArgs e) => OpenRadial(sender, e);
    private void OpenQuickPicker_Click(object sender, RoutedEventArgs e) => OpenQuickPicker(sender, e);

    internal void PrepareToExit() => _exiting = true;

    internal Task ShowSettingsAsync() => _vm.NavigateCommand.ExecuteAsync("Settings");

    private async void GetStarted_Click(object sender, RoutedEventArgs e)
    {
        var setup = new SetupWindow { Owner = this };
        if (setup.ShowDialog() != true) return;
        if (setup.Selection == ActionType.OpenOrbitSettings) await ShowSettingsAsync();
        else await _overlays.ShowAssignedAsync(setup.Selection);
    }

    internal async Task EditSectorAsync(string menuId, string sectorId, SectorEditMode mode)
    {
        _initTask ??= _vm.InitializeAsync();
        await _initTask;
        await _vm.NavigateCommand.ExecuteAsync("RadialMenu");
        if (!_vm.RadialMenuVM.SelectPersistedSector(menuId, sectorId)) return;
        if (mode == SectorEditMode.Editor) return;
        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Loaded);
        bool assigned = mode switch
        {
            SectorEditMode.ChooseFolder => await RadialEditor.ChooseFolderAsync(),
            SectorEditMode.ChooseWebsite => await RadialEditor.ChooseWebsiteAsync(),
            _ => await RadialEditor.ChooseActionAsync()
        };
        if (assigned)
            await _vm.RadialMenuVM.SaveSectorCommand.ExecuteAsync(null);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting && _vm.SettingsVM.Settings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            Orbit.Windows.SystemActions.WindowManager.TrimWorkingSet();
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Loaded -= OnLoaded;
        _vm.OverviewVM.RequestOpenRadialMenu -= OpenRadial;
        _vm.OverviewVM.RequestOpenQuickTextPicker -= OpenQuickPicker;
        base.OnClosed(e);
    }
}
