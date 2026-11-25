using System.Windows;
using System.Data.Common;
using Microsoft.Extensions.Logging;
using System.Windows.Input;
using System.Windows.Controls;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class QuickTextPickerWindow : OverlayWindow
{
    private readonly ISnippetRepository _snippetRepo;
    private readonly SnippetInsertionService _insertion;
    private readonly INotificationService _notifications;
    private readonly ILogger<QuickTextPickerWindow> _logger;
    private List<Snippet> _allSnippets = new();

    public QuickTextPickerWindow(
        ISnippetRepository snippetRepo,
        SnippetInsertionService insertion,
        INotificationService notifications,
        ILogger<QuickTextPickerWindow> logger)
    {
        InitializeComponent();
        _snippetRepo = snippetRepo;
        _insertion = insertion;
        _notifications = notifications;
        _logger = logger;

        Loaded += OnLoaded;
        DismissOnDeactivation = true;
        KeyDown += OnKeyDown;
        SearchBox.TextChanged += OnSearchTextChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var snippets = await _snippetRepo.GetAllAsync();
            if (!CanInteract || SessionToken.IsCancellationRequested) return;
            _allSnippets = snippets.ToList();
            FilterSnippets();
            SearchBox.Focus();
        }
        catch (DbException ex)
        {
            _logger.LogError(ex, "Quick Text load failed. Session={SessionId}", Session?.Id);
            if (CanInteract)
            {
                Dismiss();
                _notifications.ShowError("Orbit could not load saved snippets.");
            }
        }
    }

    private void OnSearchTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => FilterSnippets();

    protected override void OnClosed(EventArgs e)
    {
        Loaded -= OnLoaded;
        KeyDown -= OnKeyDown;
        SearchBox.TextChanged -= OnSearchTextChanged;
        base.OnClosed(e);
    }

    private void FilterSnippets()
    {
        var q = SearchBox.Text.Trim().ToLowerInvariant();
        var filtered = string.IsNullOrEmpty(q)
            ? _allSnippets
            : _allSnippets.Where(s => s.Title.ToLowerInvariant().Contains(q) || (!s.IsProtected && s.Content.ToLowerInvariant().Contains(q))).ToList();

        SnippetsList.ItemsSource = filtered;
        SnippetsList.SelectedIndex = filtered.Count == 0 ? -1 : 0;
        EmptyState.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Text = q.Length == 0 ? "No saved snippets. Add one in Quick Text on the dashboard." :
            "No snippets match your search.";
    }

    private async Task UseSnippetAsync(Snippet snippet, bool paste)
    {
        try
        {
            await ExecuteAfterDismissalAsync(async ct =>
            {
                var result = await _insertion.UseAsync(snippet, paste, Session?.InputTarget ?? default, ct);
                if (!result.Success && !ct.IsCancellationRequested)
                    _notifications.ShowError(result.ErrorMessage ?? "Quick Text failed.");
            });
        }
        catch (OperationCanceledException) when (SessionToken.IsCancellationRequested)
        {
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Dismiss();

    private async void OnSnippetDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(SnippetsList, source) is System.Windows.Controls.ListViewItem { Content: Snippet snippet })
        {
            e.Handled = true;
            await UseSnippetAsync(snippet, snippet.InsertionMode == InsertionMode.PasteToApplication);
        }
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Dismiss();
            return;
        }

        if (e.Key == Key.Enter && SnippetsList.SelectedItem is Snippet selected)
        {
            e.Handled = true;
            await UseSnippetAsync(selected, selected.InsertionMode == InsertionMode.PasteToApplication);
        }
        else if (e.Key == Key.C && (Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == System.Windows.Input.ModifierKeys.Control && SnippetsList.SelectedItem is Snippet copyTarget)
        {
            e.Handled = true;
            await UseSnippetAsync(copyTarget, paste: false);
        }
        else if (e.Key == Key.Down && SnippetsList.SelectedIndex < SnippetsList.Items.Count - 1)
        {
            SnippetsList.SelectedIndex++;
            SnippetsList.ScrollIntoView(SnippetsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && SnippetsList.SelectedIndex > 0)
        {
            SnippetsList.SelectedIndex--;
            SnippetsList.ScrollIntoView(SnippetsList.SelectedItem);
            e.Handled = true;
        }
    }
}
