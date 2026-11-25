using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Orbit.Core.Models;
using Orbit.Core.Interfaces;
using Orbit.Windows.Windows;

namespace Orbit.App.Views;

public partial class WindowSwitcherWindow : OverlayWindow
{
    private readonly WindowEnumerationService _enumerationService;
    private readonly WindowActivationService _activationService;
    private readonly string _excludedProcesses;
    private readonly INotificationService _notifications;
    private List<WindowItem> _allWindows = new();

    public WindowSwitcherWindow(
        WindowEnumerationService enumerationService,
        WindowActivationService activationService,
        INotificationService notifications,
        string excludedProcesses = "orbit;taskmgr;shellexperiencehost")
    {
        InitializeComponent();
        _enumerationService = enumerationService;
        _activationService = activationService;
        _notifications = notifications;
        _excludedProcesses = excludedProcesses;

        Loaded += OnLoaded;
        KeyDown += OnWindowKeyDown;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RefreshWindows();
        SearchBox.Focus();
    }

    public void RefreshWindows()
    {
        _allWindows = _enumerationService.GetOpenWindows(_excludedProcesses).ToList();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string query = SearchBox.Text.Trim();
        var filtered = string.IsNullOrEmpty(query)
            ? _allWindows
            : _allWindows.Where(w =>
                w.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                w.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        WindowsListBox.ItemsSource = filtered;
        if (filtered.Count > 0)
        {
            WindowsListBox.SelectedIndex = 0;
        }

        StatusTextBlock.Text = $"{filtered.Count} active window{(filtered.Count == 1 ? "" : "s")}";
    }

    private async void SwitchToSelected()
    {
        if (WindowsListBox.SelectedItem is WindowItem selected)
        {
            await ExecuteAfterDismissalAsync(_ =>
            {
                var result = _activationService.Activate(new WindowTarget(selected.Handle, selected.ProcessId, selected.ThreadId));
                if (!result.Success)
                    _notifications.ShowError(result.ErrorMessage ?? "Could not switch to the selected window.");
                return Task.CompletedTask;
            });
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            if (WindowsListBox.Items.Count > 0)
            {
                WindowsListBox.Focus();
                WindowsListBox.SelectedIndex = Math.Min(WindowsListBox.SelectedIndex + 1, WindowsListBox.Items.Count - 1);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            SwitchToSelected();
            e.Handled = true;
        }
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SwitchToSelected();
            e.Handled = true;
        }
    }

    private void OnWindowItemDoubleClicked(object sender, MouseButtonEventArgs e)
    {
        SwitchToSelected();
    }

    protected override void OnClosed(EventArgs e)
    {
        Loaded -= OnLoaded;
        KeyDown -= OnWindowKeyDown;
        base.OnClosed(e);
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Dismiss();
            e.Handled = true;
        }
    }
}
