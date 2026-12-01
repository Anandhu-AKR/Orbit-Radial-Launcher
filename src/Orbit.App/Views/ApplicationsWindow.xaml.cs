using Orbit.App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Orbit.Actions.ActionRegistry;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Repositories;
using Orbit.Windows.Processes;
using Orbit.Windows.Windows;

namespace Orbit.App.Views;

public partial class ApplicationsWindow : OverlayWindow
{
    private readonly ApplicationLibrary _library;
    private readonly WindowEnumerationService _windows;
    private readonly WindowActivationService _activation;
    private readonly ActionExecutorRegistry _actions;
    private readonly INotificationService _notifications;
    private readonly ApplicationHistory _history;
    private IReadOnlyList<Entry> _installed = [];
    private IReadOnlyList<Entry> _running = [];
    private IReadOnlyList<ApplicationHistoryItem> _activity = [];
    private bool _ready;
    private bool _browsing;
    private bool _savingPin;

    private sealed record Entry(string Name, string Source, ImageSource? Icon, OrbitAction? Action, WindowTarget Target = default);

    internal ApplicationsWindow(ApplicationLibrary library, WindowEnumerationService windows, WindowActivationService activation,
        ActionExecutorRegistry actions, INotificationService notifications, ApplicationHistory history)
    {
        _library = library;
        _windows = windows;
        _activation = activation;
        _actions = actions;
        _notifications = notifications;
        _history = history;
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        SearchBox.Focus();
        Status.Text = "Discovering Windows applications…";
        try
        {
            var found = await _library.GetAsync();
            if (!CanInteract) return;
            _installed = found.Select(item => new Entry(item.Name, item.Source, item.Icon,
                new OrbitAction { Name = item.Name, Target = item.Target, Type = item.Packaged
                    ? ActionType.LaunchPackagedApplication : ActionType.LaunchApplication })).ToArray();
            _running = _windows.GetOpenWindows().Select(window => new Entry(window.Title, window.ProcessName,
                string.IsNullOrEmpty(window.ExecutablePath) ? null : ApplicationLibrary.ReadIcon(window.ExecutablePath), null,
                new(window.Handle, window.ProcessId, window.ThreadId))).ToArray();
            _activity = await _history.ReadAsync();
            if (!CanInteract) return;
            _ready = true;
            Filter();
        }
        catch (Exception e) when (e is System.IO.IOException or System.Data.Common.DbException or UnauthorizedAccessException)
        {
            if (CanInteract)
            {
                EmptyState.Text = "Orbit could not load the application library.";
                Status.Text = "Reopen Applications to try again.";
            }
        }
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Filter(string? selectedTarget = null)
    {
        var query = SearchBox.Text.Trim();
        IEnumerable<Entry> entries = Mode.SelectedIndex switch
        {
            1 => _running,
            2 => _activity.Where(item => item.LastLaunch != "").Select(ResolveHistory),
            3 => _activity.Where(item => item.Favourite).OrderBy(item => item.Name).Select(ResolveHistory),
            _ => _installed.Concat(_activity.Where(item => !_installed.Any(entry => entry.Action?.Target == item.Target))
                .Select(ResolveHistory))
        };
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var matched = terms.Length == 0 ? entries.ToArray() : entries
            .Select(item => (Item: item, Rank: SearchRank(item.Name, item.Source, query, terms)))
            .Where(result => result.Rank >= 0).OrderBy(result => result.Rank).Select(result => result.Item).ToArray();
        Items.ItemsSource = matched;
        var requested = selectedTarget == null ? -1 :
            Array.FindIndex(matched, item => string.Equals(item.Action?.Target, selectedTarget, StringComparison.OrdinalIgnoreCase));
        Items.SelectedIndex = matched.Length == 0 ? -1 : Math.Max(0, requested);
        var pins = _activity.Count(item => item.Favourite);
        EmptyState.Visibility = matched.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Text = query.Length != 0 ? "No matches. Try a different search." : Mode.SelectedIndex switch
        {
            1 => "No running windows.",
            2 => "Recently opened apps and locations will appear here.",
            3 => "Pin an app or location to find it here.",
            _ => "No applications found."
        };
        Status.Text = $"{matched.Length} {(matched.Length == 1 ? "result" : "results")}  ·  {pins} pinned";
        UpdateButtons();
    }

    internal static int SearchRank(string name, string source, string query, IReadOnlyList<string> terms)
    {
        const StringComparison comparison = StringComparison.CurrentCultureIgnoreCase;
        if (name.Equals(query, comparison)) return 0;
        if (name.StartsWith(query, comparison)) return 1;
        if (name.Contains(query, comparison)) return 2;
        if (terms.All(term => name.Contains(term, comparison))) return 3;
        return terms.All(term => name.Contains(term, comparison) || source.Contains(term, comparison)) ? 4 : -1;
    }

    private Entry ResolveHistory(ApplicationHistoryItem item) => _installed.FirstOrDefault(entry => entry.Action?.Target == item.Target)
        ?? new(item.Name, item.Type == ActionType.OpenFolder ? item.Target : "Saved application", null, new OrbitAction { Name = item.Name, Target = item.Target, Type = item.Type });

    private void Selection_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) UpdateButtons(); }

    private async void LoadIcon(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Image { DataContext: Entry { Action: { } action } entry } image ||
            image.Source != null) return;
        try
        {
            var icon = await _library.GetIconAsync(action.Target, action.Type == ActionType.LaunchPackagedApplication);
            if (CanInteract && ReferenceEquals(image.DataContext, entry)) image.Source = icon;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ArgumentException or InvalidOperationException)
        {
            // The application remains selectable if its icon handler is unavailable.
        }
    }

    private void UpdateButtons()
    {
        OpenButton.IsEnabled = Items.SelectedItem is Entry;
        OpenButton.Content = Items.SelectedItem is Entry { Action: null } ? "Switch to" : "Open";
        PinLocation.IsEnabled = _ready && !_savingPin && !_browsing;
        Favourite.IsEnabled = !_savingPin && Items.SelectedItem is Entry { Action: not null };
        Favourite.Content = Items.SelectedItem is Entry { Action: { } action } &&
            _activity.Any(item => item.Favourite && string.Equals(item.Target, action.Target, StringComparison.OrdinalIgnoreCase))
            ? "Unpin from dial" : "Pin to dial";
    }

    private async void Favourite_Click(object sender, RoutedEventArgs e)
    {
        if (Items.SelectedItem is Entry { Action: { } action })
            await SavePinAsync(action, fromLocationPicker: false);
    }

    private async void PinLocation_Click(object sender, RoutedEventArgs e)
    {
        if (_browsing || _savingPin || !CanInteract) return;
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder or drive to pin" };
        _browsing = true;
        try
        {
            if (dialog.ShowDialog(this) == true && CanInteract)
                await SavePinAsync(ActionCatalog.CreateFolderAction(dialog.FolderName), fromLocationPicker: true);
        }
        finally
        {
            _browsing = false;
            if (CanInteract) UpdateButtons();
        }
    }

    private async Task SavePinAsync(OrbitAction action, bool fromLocationPicker)
    {
        if (_savingPin || !CanInteract) return;
        _savingPin = true;
        UpdateButtons();
        try
        {
            var saved = fromLocationPicker ? await _history.PinAsync(action) :
                await _history.ToggleFavouriteAsync(action);
            _activity = await _history.ReadAsync();
            if (!CanInteract) return;
            if (saved && fromLocationPicker)
            {
                SearchBox.Clear();
                Mode.SelectedIndex = 3;
            }
            Filter(action.Target);
            if (!saved) Status.Text = $"The outer dial holds {ApplicationHistory.MaximumDialPins} pins. Unpin one to make room.";
        }
        catch (System.Data.Common.DbException) { if (CanInteract) Status.Text = "Orbit could not save the pin."; }
        finally
        {
            _savingPin = false;
            if (CanInteract) UpdateButtons();
        }
    }

    private async Task OpenAsync(Entry? selection)
    {
        if (selection == null) return;
        await ExecuteAfterDismissalAsync(async token =>
        {
            var result = selection.Action is { } action
                ? await _actions.ExecuteAsync(action, token) : _activation.Activate(selection.Target);
            if (!result.Success)
                _notifications.ShowError(result.ErrorMessage ?? "Windows could not open the selected item.");
            else if (selection.Action is { } opened)
            {
                try { await _history.RecordLaunchAsync(opened); }
                catch (System.Data.Common.DbException) { _notifications.ShowInfo("The item opened. Orbit could not save its recent entry."); }
            }
        });
    }
    private async void Open_Click(object sender, RoutedEventArgs e) => await OpenAsync(Items.SelectedItem as Entry);
    private async void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Items, source) is ListBoxItem)
            await OpenAsync(Items.SelectedItem as Entry);
    }
    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Windows executables (*.exe)|*.exe" };
        _browsing = true;
        try
        {
            if (dialog.ShowDialog(this) == true)
                await OpenAsync(new(dialog.SafeFileName, "Executable", null, new OrbitAction
                { Name = dialog.SafeFileName, Target = dialog.FileName, Type = ActionType.LaunchApplication }));
        }
        finally { _browsing = false; }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Dismiss();
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!_browsing) Dismiss();
    }
    protected override async void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Dismiss();
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
        {
            e.Handled = true;
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else if (e.Key == Key.Enter && (SearchBox.IsKeyboardFocusWithin || Items.IsKeyboardFocusWithin))
        {
            e.Handled = true;
            await OpenAsync(Items.SelectedItem as Entry);
        }
        else if (SearchBox.IsKeyboardFocusWithin && Items.Items.Count > 0 && e.Key is Key.Down or Key.Up)
        {
            e.Handled = true;
            Items.SelectedIndex = Math.Clamp(Items.SelectedIndex + (e.Key == Key.Down ? 1 : -1),
                0, Items.Items.Count - 1);
            Items.ScrollIntoView(Items.SelectedItem);
        }
    }
}
