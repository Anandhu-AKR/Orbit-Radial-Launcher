using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Orbit.App.Views;

public partial class RadialMenuWindow
{
    private readonly Dictionary<string, Snippet> _quickTextSectors = new();
    private string _quickTextFilter = string.Empty;
    private bool _quickTextFilterActive;
    private int _quickTextPage;
    private Action? _carouselConfirmAction;
    private string _quickTextDefaultTitle = "Quick Text";
    private string _quickTextDefaultBadge = "QUICK TEXT";
    private string _quickTextDefaultHint = "Hover to preview · Type to search";

    private async Task LoadQuickTextDialAsync(
        string? categoryId = null,
        string? categoryName = null,
        bool pushHistory = false,
        int page = 0,
        string? filter = null)
    {
        var snippetRepo = _serviceProvider.GetRequiredService<ISnippetRepository>();
        var catRepo = _serviceProvider.GetRequiredService<ISnippetCategoryRepository>();
        var allSnippets = (await snippetRepo.GetAllAsync()).ToList();
        var categories = (await catRepo.GetOrderedAsync()).ToList();
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        if (pushHistory)
        {
            if (_currentQuickTextDial is { } currentQuick)
                _quickTextHistory.Push(currentQuick);
            else if (_menu != null)
                _menuHistory.Push(_menu);
        }

        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _quickTextSectors.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = (categoryId, categoryName);
        _quickTextPage = Math.Max(0, page);
        if (filter != null) _quickTextFilter = filter;
        else if (pushHistory) { _quickTextFilter = string.Empty; _quickTextFilterActive = false; }

        HideSnippetPreview();
        RadialControl.SetPresentationMode(RadialPresentationMode.IntelligentContextRing);

        var title = categoryId == null ? "Quick Text" : (categoryName ?? "Snippets");
        var dialMenu = new RadialMenu { Name = title, SectorCount = 6 };
        _menu = dialMenu;

        IEnumerable<Snippet> baseList = categoryId == null
            ? allSnippets
            : allSnippets.Where(s => string.Equals(s.CategoryId, categoryId, StringComparison.Ordinal));

        if (!string.IsNullOrWhiteSpace(_quickTextFilter))
        {
            var q = _quickTextFilter.Trim();
            baseList = baseList.Where(s =>
                s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Content.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Tags.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = baseList
            .OrderByDescending(s => s.IsPinned)
            .ThenByDescending(s => s.IsFavorite)
            .ThenByDescending(s => s.UsageCount)
            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        const int innerSlots = 4;
        int startIdx = _quickTextPage * innerSlots;
        if (startIdx >= ordered.Count && _quickTextPage > 0)
        {
            _quickTextPage = 0;
            startIdx = 0;
        }

        var pageItems = ordered.Skip(startIdx).Take(innerSlots).ToList();
        foreach (var snippet in pageItems)
            AddSnippetSector(dialMenu.Sectors, snippet, inner: true);

        if (ordered.Count == 0 && dialMenu.Sectors.Count == 0)
        {
            AddInner(string.IsNullOrEmpty(_quickTextFilter) ? "Add Snippet" : "No Matches",
                string.IsNullOrEmpty(_quickTextFilter) ? "\uE710" : "\uE711",
                string.IsNullOrEmpty(_quickTextFilter) ? OpenPickerAsync : () => LoadQuickTextDialAsync(categoryId, categoryName, pushHistory: false, page: 0, filter: string.Empty));
        }

        while (dialMenu.Sectors.Count < innerSlots)
            AddInner("", "\uE8C8", () => Task.CompletedTask, enabled: false);

        if (ordered.Count > 0)
            AddInner("Browse All", "\uE8FD", () => { OpenQuickTextCarousel(ordered); return Task.CompletedTask; });
        else
            AddInner("Picker", "\uE721", OpenPickerAsync);

        AddInner("Back", "\uE72B", async () =>
        {
            if (!await NavigateBackAsync()) CloseWithFade();
        });

        // Outer ring: categories on root, or pagination + remaining snippets
        if (categoryId == null && string.IsNullOrEmpty(_quickTextFilter) && _quickTextPage == 0)
        {
            foreach (var cat in categories.Take(6))
            {
                var capturedCat = cat;
                var id = $"qt-cat-{_outerSectors.Count}";
                _inlineDialActions[id] = () => LoadQuickTextDialAsync(capturedCat.Id, capturedCat.Name, pushHistory: true);
                _outerSectors.Add(new RadialSector
                {
                    Index = _outerSectors.Count,
                    Label = cat.Name,
                    ActionId = id,
                    IconGlyph = cat.IconGlyph,
                    IsEnabled = true
                });
            }
            if (ordered.Count > innerSlots)
            {
                var nextId = $"qt-page-next";
                _inlineDialActions[nextId] = () => LoadQuickTextDialAsync(categoryId, categoryName, pushHistory: false, page: _quickTextPage + 1);
                _outerSectors.Add(new RadialSector { Index = _outerSectors.Count, Label = "Next Page", ActionId = nextId, IconGlyph = "\uE72A", IsEnabled = true });
            }
            var pickId = "qt-open-picker";
            _inlineDialActions[pickId] = OpenPickerAsync;
            _outerSectors.Add(new RadialSector { Index = _outerSectors.Count, Label = "Search UI", ActionId = pickId, IconGlyph = "\uE721", IsEnabled = true });
        }
        else
        {
            if (_quickTextPage > 0)
            {
                var prevId = "qt-page-prev";
                _inlineDialActions[prevId] = () => LoadQuickTextDialAsync(categoryId, categoryName, pushHistory: false, page: _quickTextPage - 1);
                _outerSectors.Add(new RadialSector { Index = _outerSectors.Count, Label = "Prev Page", ActionId = prevId, IconGlyph = "\uE72B", IsEnabled = true });
            }
            foreach (var extra in ordered.Skip(startIdx + innerSlots).Take(6))
                AddSnippetSector(_outerSectors, extra, inner: false);
            if (startIdx + innerSlots < ordered.Count)
            {
                var nextId = "qt-page-next";
                _inlineDialActions[nextId] = () => LoadQuickTextDialAsync(categoryId, categoryName, pushHistory: false, page: _quickTextPage + 1);
                _outerSectors.Add(new RadialSector { Index = _outerSectors.Count, Label = "Next Page", ActionId = nextId, IconGlyph = "\uE72A", IsEnabled = true });
            }
        }

        _quickTextDefaultTitle = string.IsNullOrEmpty(_quickTextFilter) ? title : $"Filter: {_quickTextFilter}";
        _quickTextDefaultBadge = $"{ordered.Count} SNIPPET{(ordered.Count == 1 ? "" : "S")}";
        _quickTextDefaultHint = ordered.Count == 0
            ? "Esc to clear · Click Add Snippet"
            : "Hover to preview · Type to filter · Browse All for wheel";

        RadialControl.SetContextInfo(_quickTextDefaultTitle, _quickTextDefaultBadge, _quickTextDefaultHint);
        RadialControl.SetMenu(dialMenu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);

        Task OpenPickerAsync()
        {
            if (Session == null || !_serviceProvider.GetRequiredService<OverlayLauncher>()
                .TryQueueOverlay(ActionType.OpenQuickTextPicker, Session))
                Report(ActionResult.Fail("Orbit could not open Quick Text picker."));
            else
                Dismiss();
            return Task.CompletedTask;
        }

        void AddInner(string label, string glyph, Func<Task> handler, bool enabled = true)
        {
            var id = $"qt-inner-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = enabled
            });
        }

        void AddSnippetSector(ICollection<RadialSector> target, Snippet snippet, bool inner)
        {
            var captured = snippet;
            var id = $"qt-snip-{(inner ? "i" : "o")}-{target.Count}";
            _quickTextSectors[id] = captured;
            _inlineDialActions[id] = () => InsertSnippetAsync(captured);
            target.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = target.Count,
                Label = captured.IsPinned ? $"★ {captured.Title}" : captured.Title,
                ActionId = id,
                IconGlyph = captured.IconGlyph,
                Color = captured.IsPinned ? "#F59E0B" : "#6366F1",
                IsEnabled = true
            });
        }
    }

    private async Task InsertSnippetAsync(Snippet snippet)
    {
        HideSnippetPreview();
        await ExecuteAfterDismissalAsync(async ct =>
        {
            var svc = _serviceProvider.GetRequiredService<SnippetInsertionService>();
            var paste = snippet.InsertionMode == InsertionMode.PasteToApplication;
            Report(await svc.UseAsync(snippet, paste, Session?.InputTarget ?? default, ct));
        });
    }

    private void OpenQuickTextCarousel(IReadOnlyList<Snippet> snippets)
    {
        if (snippets.Count == 0) return;
        int idx = 0;
        double lastPct = 50;
        long lastTick = 0;

        void RenderCurrent()
        {
            var cur = snippets[idx];
            var prev = snippets[(idx - 1 + snippets.Count) % snippets.Count];
            var next = snippets[(idx + 1) % snippets.Count];
            RadialControl.UpdateLevelDialReading(lastPct, centerText: $"{idx + 1}/{snippets.Count}");
            RadialControl.SetContextInfo(
                cur.Title,
                $"{prev.Title}  ‹  ›  {next.Title}",
                "Rotate to browse · Click center or Enter to insert · Esc to cancel");
            ShowSnippetPreview(cur);
        }

        _carouselConfirmAction = () =>
        {
            var selected = snippets[idx];
            _carouselConfirmAction = null;
            _ = InsertSnippetAsync(selected);
        };

        RadialControl.SetPresentationMode(RadialPresentationMode.CarouselDial);
        RadialControl.ShowLevelDial(
            snippets[0].Title,
            $"1/{snippets.Count}",
            50,
            isBrightness: false,
            step: 8,
            onChanged: next =>
            {
                double delta = next - lastPct;
                if (Math.Abs(delta) < 1) return;
                long now = Environment.TickCount64;
                if (now - lastTick < Math.Clamp(_glass.BrowserRotaryThrottleMs, 60, 400)) return;
                lastTick = now;
                lastPct = next;
                idx = delta > 0 ? (idx + 1) % snippets.Count : (idx - 1 + snippets.Count) % snippets.Count;
                RenderCurrent();
            },
            onExit: () =>
            {
                _carouselConfirmAction = null;
                HideSnippetPreview();
                RadialControl.SetPresentationMode(RadialPresentationMode.IntelligentContextRing);
                RadialControl.SetContextInfo(_quickTextDefaultTitle, _quickTextDefaultBadge, _quickTextDefaultHint);
            },
            onMute: () => _carouselConfirmAction?.Invoke(),
            centerText: $"1/{snippets.Count}");

        RenderCurrent();
    }

    private void OnSectorHovered(object? sender, RadialSector? sector)
    {
        if (_currentQuickTextDial == null || RadialControl.IsLevelDialActive) return;

        if (sector?.ActionId is { } id && _quickTextSectors.TryGetValue(id, out var snippet))
        {
            int lines = CountLines(snippet.Content);
            RadialControl.SetContextInfo(
                snippet.Title,
                $"{snippet.Content.Length} chars · {lines} ln",
                "Click to insert · Right-click for options");
            ShowSnippetPreview(snippet);
        }
        else
        {
            RadialControl.SetContextInfo(_quickTextDefaultTitle, _quickTextDefaultBadge, _quickTextDefaultHint);
            HideSnippetPreview();
        }
    }

    private void ShowSnippetPreview(Snippet snippet)
    {
        int lines = CountLines(snippet.Content);
        PreviewTitle.Text = snippet.Title;
        PreviewMeta.Text = string.IsNullOrWhiteSpace(snippet.Tags)
            ? $"{snippet.Content.Length} chars · {lines} ln"
            : $"{snippet.Tags} · {snippet.Content.Length} chars";
        PreviewBody.Text = snippet.Content;
        PreviewCard.Visibility = Visibility.Visible;
    }

    private void HideSnippetPreview()
    {
        if (PreviewCard.Visibility != Visibility.Collapsed)
            PreviewCard.Visibility = Visibility.Collapsed;
    }

    private static int CountLines(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        int count = 1;
        foreach (char c in text)
            if (c == '\n') count++;
        return count;
    }

    private void OpenQuickTextContextMenu(Snippet snippet)
    {
        var menu = new ContextMenu();
        var insertItem = new MenuItem { Header = "Insert into active app" };
        insertItem.Click += (_, _) => _ = InsertSnippetAsync(snippet);
        menu.Items.Add(insertItem);

        var copyItem = new MenuItem { Header = "Copy to clipboard" };
        copyItem.Click += async (_, _) =>
        {
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(snippet.Content);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess("Copied snippet to clipboard", snippet.Title);
            Dismiss();
        };
        menu.Items.Add(copyItem);

        var pinItem = new MenuItem { Header = snippet.IsPinned ? "Unpin snippet" : "Pin to top" };
        pinItem.Click += async (_, _) =>
        {
            snippet.IsPinned = !snippet.IsPinned;
            snippet.ModifiedAt = DateTime.UtcNow;
            await _serviceProvider.GetRequiredService<ISnippetRepository>().UpdateAsync(snippet);
            if (_currentQuickTextDial is { } qt)
                await LoadQuickTextDialAsync(qt.CategoryId, qt.CategoryName, pushHistory: false, page: _quickTextPage, filter: _quickTextFilter);
        };
        menu.Items.Add(pinItem);

        _editorMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_editorMenu, menu)) _editorMenu = null;
        };
        menu.PlacementTarget = this;
        menu.IsOpen = true;
    }
}
