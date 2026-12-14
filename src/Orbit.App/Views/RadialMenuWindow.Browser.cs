using Microsoft.Extensions.DependencyInjection;
using Orbit.Actions.Browser;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Context;
using Orbit.Windows.Processes;
using Orbit.Windows.Windows;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Orbit.App.Views;

public partial class RadialMenuWindow
{
    private readonly Dictionary<string, Bookmark> _websiteSectors = new();
    private int _websitePage;
    private BrowserProfile? _websiteBrowserProfile;
    private long _lastBrowserRotaryTick;
    private double _browserRotaryLastPercent = 50;
    private bool _browserStepBusy;

    private BrowserProfile? DetectActiveBrowser()
    {
        if (Session is not { InputTarget: { ProcessId: > 0 } target })
            return null;
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById((int)target.ProcessId);
            return BrowserCatalog.Detect(p.ProcessName);
        }
        catch
        {
            return null;
        }
    }

    private void LoadBrowserOuterSectors(BrowserProfile profile)
    {
        _outerSectors.Clear();
        AddOuter("Reload", "\uE72C", () => ExecuteBrowserActionAsync(profile, "browser.page.reload"));
        AddOuter("New Tab", "\uE710", () => ExecuteBrowserActionAsync(profile, "browser.tab.new"));
        AddOuter("Next Tab", "\uE72A", () => ExecuteBrowserActionAsync(profile, "browser.tab.next"));
        AddOuter("Close Tab", "\uE711", () => ExecuteBrowserActionAsync(profile, "browser.tab.close"));
        AddOuter("Restore", "\uE7A7", () => ExecuteBrowserActionAsync(profile, "browser.tab.restore"));
        AddOuter("Back", "\uE72B", () => ExecuteBrowserActionAsync(profile, "browser.navigation.back"));
        AddOuter("Prev Tab", "\uE72B", () => ExecuteBrowserActionAsync(profile, "browser.tab.previous"));
        AddOuter("Browser", "\uE774", () => { LoadBrowserRing(profile, pushHistory: true); return Task.CompletedTask; });
    }

    private void LoadBrowserRing(BrowserProfile profile, bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var menu = new RadialMenu { Name = profile.DisplayName, SectorCount = 8 };
        _menu = menu;

        void AddPrimary(string id)
        {
            var def = BrowserCatalog.FindById(id);
            if (def == null) return;
            var actionId = $"browser-act-{menu.Sectors.Count}";
            _inlineDialActions[actionId] = () => ExecuteBrowserActionAsync(profile, def.Id);
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = menu.Sectors.Count,
                Label = def.ShortLabel,
                ActionId = actionId,
                IconGlyph = def.IconGlyph,
                Color = profile.AccentColor,
                IsEnabled = BrowserCatalog.IsSupported(def, profile)
            });
        }

        // Clockwise from North: Reload, New Tab, Next Tab, Close, Restore, Back, Prev Tab, More
        foreach (var id in BrowserCatalog.DefaultPrimaryRingIds)
            AddPrimary(id);

        var moreId = "browser-more";
        _inlineDialActions[moreId] = () => { LoadBrowserMoreRing(profile, pushHistory: true); return Task.CompletedTask; };
        menu.Sectors.Add(new RadialSector
        {
            MenuId = menu.Id,
            Index = menu.Sectors.Count,
            Label = "More",
            ActionId = moreId,
            IconGlyph = "\uE712",
            Color = "#6366F1",
            IsEnabled = true
        });

        // High-frequency outer shortcuts
        AddOuter("Sites", "\uE71B", () => LoadWebsitesDialAsync(profile, pushHistory: true));
        AddOuter("Tab Wheel", "\uE737", () => LoadBrowserTabsDialAsync(profile, pushHistory: true));
        AddOuter("Zoom Dial", "\uE8A3", () => { OpenBrowserZoomRotary(profile); return Task.CompletedTask; });
        AddOuter("Forward", "\uE72A", () => ExecuteBrowserActionAsync(profile, "browser.navigation.forward"));
        AddOuter("Address", "\uE70F", () => ExecuteBrowserActionAsync(profile, "browser.navigation.address"));
        AddOuter("Find", "\uE721", () => ExecuteBrowserActionAsync(profile, "browser.page.find"));
        AddOuter("Downloads", "\uE896", () => ExecuteBrowserActionAsync(profile, "browser.utility.downloads"));
        AddOuter("DevTools", "\uE943", () => ExecuteBrowserActionAsync(profile, "browser.developer.devtools"));

        RadialControl.SetPresentationMode(_glass.UseClassicRadial
            ? RadialPresentationMode.StandardActionRing
            : RadialPresentationMode.DualLayerRing);
        RadialControl.SetContextInfo(profile.DisplayName, "BROWSER", "Clockwise primary controls · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void LoadBrowserMoreRing(BrowserProfile profile, bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();

        var menu = new RadialMenu { Name = "Browser Tools", SectorCount = 8 };
        _menu = menu;

        void AddTool(string label, string glyph, string color, Func<Task> handler)
        {
            var id = $"browser-tool-{menu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = menu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                Color = color,
                IsEnabled = true
            });
        }

        AddTool("Sites", "\uE71B", "#0EA5E9", () => LoadWebsitesDialAsync(profile, pushHistory: true));
        AddTool("Tab Wheel", "\uE737", "#3B82F6", () => LoadBrowserTabsDialAsync(profile, pushHistory: true));
        AddTool("Zoom Dial", "\uE8A3", "#10B981", () => { OpenBrowserZoomRotary(profile); return Task.CompletedTask; });
        AddTool("Tabs", "\uE710", "#6366F1", () => { LoadBrowserCategoryRing(profile, BrowserCategory.TabManagement, "Tab Management"); return Task.CompletedTask; });
        AddTool("Navigate", "\uE80F", "#0EA5E9", () => { LoadBrowserCategoryRing(profile, BrowserCategory.Navigation, "Navigation"); return Task.CompletedTask; });
        AddTool("Page", "\uE72C", "#8B5CF6", () => { LoadBrowserCategoryRing(profile, BrowserCategory.PageControls, "Page Controls"); return Task.CompletedTask; });
        AddTool("Utilities", "\uE896", "#F59E0B", () => { LoadBrowserCategoryRing(profile, BrowserCategory.Utilities, "Utilities"); return Task.CompletedTask; });
        AddTool("DevTools", "\uE943", "#14B8A6", () => { LoadBrowserCategoryRing(profile, BrowserCategory.Developer, "Developer Tools"); return Task.CompletedTask; });

        RadialControl.SetContextInfo("Browser Tools", profile.DisplayName.ToUpperInvariant(), "Select a category · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void LoadBrowserCategoryRing(BrowserProfile profile, BrowserCategory category, string title, bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();

        var items = BrowserCatalog.GetByCategory(category, profile);
        int sectorCount = Math.Clamp(((items.Count + 1) / 2) * 2, 4, 8);
        var menu = new RadialMenu { Name = title, SectorCount = sectorCount };
        _menu = menu;

        for (int i = 0; i < sectorCount; i++)
        {
            if (i < items.Count)
            {
                var def = items[i];
                var id = $"browser-cat-{i}";
                _inlineDialActions[id] = () => ExecuteBrowserActionAsync(profile, def.Id);
                menu.Sectors.Add(new RadialSector
                {
                    MenuId = menu.Id,
                    Index = i,
                    Label = def.ShortLabel,
                    ActionId = id,
                    IconGlyph = def.IconGlyph,
                    Color = profile.AccentColor,
                    IsEnabled = true
                });
            }
            else
            {
                menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = "", IsEnabled = false });
            }
        }

        RadialControl.SetContextInfo(title, profile.DisplayName.ToUpperInvariant(), "Click to run · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private async Task LoadBrowserTabsDialAsync(BrowserProfile profile, bool pushHistory = true, int page = 0)
    {
        var target = Session?.InputTarget ?? default;
        var enumSvc = _serviceProvider.GetService<WindowEnumerationService>();
        var tabs = target.IsKnown
            ? await BrowserTabService.GetTabsAsync(target.Handle, profile.ProcessName, enumSvc)
            : [];
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        HideSnippetPreview();
        _inlineDialActions.Clear();
        _websiteSectors.Clear();
        _outerSectors.Clear();

        if (tabs.Count == 0)
        {
            // Fallback when UIA exposes no tabs (e.g., minimized/PWA): quick tab-slot shortcuts
            var fallbackMenu = new RadialMenu { Name = $"{profile.DisplayName} Tabs", SectorCount = 6 };
            _menu = fallbackMenu;
            void AddFallback(string label, string glyph, string actionId)
            {
                var id = $"btab-fb-{fallbackMenu.Sectors.Count}";
                _inlineDialActions[id] = () => ExecuteBrowserActionAsync(profile, actionId);
                fallbackMenu.Sectors.Add(new RadialSector
                {
                    MenuId = fallbackMenu.Id,
                    Index = fallbackMenu.Sectors.Count,
                    Label = label,
                    ActionId = id,
                    IconGlyph = glyph,
                    Color = profile.AccentColor,
                    IsEnabled = true
                });
            }
            AddFallback("Prev Tab", "\uE72B", "browser.tab.previous");
            AddFallback("Tab 1", "\uE737", "browser.tab.1");
            AddFallback("Tab 2", "\uE737", "browser.tab.2");
            AddFallback("Next Tab", "\uE72A", "browser.tab.next");
            AddFallback("Last Tab", "\uE893", "browser.tab.last");
            AddFallback("New Tab", "\uE710", "browser.tab.new");
            RadialControl.SetPresentationMode(RadialPresentationMode.StandardActionRing);
            RadialControl.SetContextInfo("Open Tabs", profile.DisplayName.ToUpperInvariant(), "Click to switch · Esc to go back");
            RadialControl.SetMenu(fallbackMenu);
            return;
        }

        const int innerSlots = 6;
        const int maxOuterTabs = 6;
        int pageCapacity = innerSlots + maxOuterTabs;
        int startIdx = Math.Max(0, page) * pageCapacity;
        if (startIdx >= tabs.Count) { page = 0; startIdx = 0; }

        var menu = new RadialMenu { Name = "Open Tabs", SectorCount = Math.Clamp(Math.Min(tabs.Count - startIdx, innerSlots), 4, 6) };
        if (tabs.Count - startIdx is 5) menu.SectorCount = 6;
        _menu = menu;

        void AddTabSector(ICollection<RadialSector> dest, BrowserTabEntry tab, bool inner)
        {
            var captured = tab;
            var id = $"btab-{(inner ? "i" : "o")}-{dest.Count}";
            _inlineDialActions[id] = () => ActivateBrowserTabAsync(profile, captured);
            var label = captured.IsActive ? $"● {captured.Title}" : captured.Title;
            dest.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = dest.Count,
                Label = label,
                ActionId = id,
                IconGlyph = captured.IsActive ? "\uE735" : "\uE737",
                Color = captured.IsActive ? profile.AccentColor : "#64748B",
                IsEnabled = true
            });
        }

        foreach (var tab in tabs.Skip(startIdx).Take(menu.SectorCount))
            AddTabSector(menu.Sectors, tab, inner: true);

        while (menu.Sectors.Count < menu.SectorCount)
        {
            var id = $"btab-new-{menu.Sectors.Count}";
            _inlineDialActions[id] = () => ExecuteBrowserActionAsync(profile, "browser.tab.new");
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = menu.Sectors.Count,
                Label = "New Tab",
                ActionId = id,
                IconGlyph = "\uE710",
                Color = profile.AccentColor,
                IsEnabled = true
            });
        }

        bool hasPrev = page > 0;
        bool hasNext = startIdx + menu.SectorCount + maxOuterTabs < tabs.Count;
        int outerTabSlots = maxOuterTabs - (hasPrev ? 1 : 0) - (hasNext ? 1 : 0);

        if (hasPrev)
            AddOuter("Prev Page", "\uE72B", () => LoadBrowserTabsDialAsync(profile, pushHistory: false, page: page - 1));

        foreach (var extra in tabs.Skip(startIdx + menu.SectorCount).Take(outerTabSlots))
            AddTabSector(_outerSectors, extra, inner: false);

        if (hasNext)
            AddOuter("Next Page", "\uE72A", () => LoadBrowserTabsDialAsync(profile, pushHistory: false, page: page + 1));

        AddOuter("Prev Tab", "\uE72B", () => ExecuteBrowserActionAsync(profile, "browser.tab.previous"));
        AddOuter("Next Tab", "\uE72A", () => ExecuteBrowserActionAsync(profile, "browser.tab.next"));

        RadialControl.SetPresentationMode(_outerSectors.Count > 0 ? RadialPresentationMode.DualLayerRing : RadialPresentationMode.StandardActionRing);
        RadialControl.SetContextInfo($"{tabs.Count} Open Tab{(tabs.Count == 1 ? "" : "s")}", profile.DisplayName.ToUpperInvariant(), "Click any tab to switch · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private Task ActivateBrowserTabAsync(BrowserProfile profile, BrowserTabEntry tab) => ExecuteAfterDismissalAsync(ct =>
    {
        var activation = _serviceProvider.GetRequiredService<WindowActivationService>();
        var target = tab.WindowHandle != IntPtr.Zero
            ? activation.Capture(tab.WindowHandle)
            : (Session?.InputTarget ?? default);
        if (target.IsKnown)
            activation.Activate(target);

        if (BrowserTabService.TrySelectTab(tab))
        {
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess(tab.Title, profile.DisplayName);
            return Task.CompletedTask;
        }

        // Fallback to Ctrl+1..8 if UIA SelectionItemPattern is not exposed
        if (tab.Index is >= 1 and <= 8 && target.IsKnown)
        {
            var keyboard = _serviceProvider.GetRequiredService<KeyboardInputService>();
            Report(keyboard.Send(target, [0x11, (ushort)(0x30 + tab.Index)], ct));
        }
        return Task.CompletedTask;
    });

    private void OpenBrowserZoomRotary(BrowserProfile profile)
    {
        _browserRotaryLastPercent = 50;
        _lastBrowserRotaryTick = 0;
        RadialControl.ShowLevelDial(
            "Browser Zoom",
            profile.DisplayName.ToUpperInvariant(),
            50,
            isBrightness: false,
            step: 8,
            onChanged: next =>
            {
                double delta = next - _browserRotaryLastPercent;
                if (Math.Abs(delta) < 1) return;
                _browserRotaryLastPercent = next;
                bool zoomIn = delta > 0;
                _ = DispatchBrowserRotaryStepAsync(
                    profile,
                    zoomIn ? "browser.zoom.in" : "browser.zoom.out",
                    zoomIn ? "Zoom +" : "Zoom -");
            },
            onExit: () =>
            {
                if (_menu != null) RadialControl.SetContextInfo(_menu.Name, profile.DisplayName.ToUpperInvariant());
            },
            onMute: () =>
            {
                _ = DispatchBrowserRotaryStepAsync(profile, "browser.zoom.reset", "100%", bypassThrottle: true);
            },
            centerText: "Zoom");
    }

    private async Task DispatchBrowserRotaryStepAsync(BrowserProfile profile, string actionId, string centerFeedback, bool bypassThrottle = false)
    {
        long now = Environment.TickCount64;
        int throttle = Math.Clamp(_glass.BrowserRotaryThrottleMs, 60, 500);
        if (!bypassThrottle && now - _lastBrowserRotaryTick < throttle) return;
        if (_browserStepBusy) return;

        var keys = BrowserCatalog.ResolveShortcut(actionId, profile);
        if (keys == null || Session is not { InputTarget: var target } || !target.IsKnown) return;

        _lastBrowserRotaryTick = now;
        _browserStepBusy = true;
        _suppressOutsideDismissal = true;
        try
        {
            RadialControl.UpdateLevelDialReading(_browserRotaryLastPercent, centerText: centerFeedback);
            var keyboard = _serviceProvider.GetRequiredService<KeyboardInputService>();
            var result = keyboard.Send(target, keys, SessionToken);
            if (!result.Success)
                _serviceProvider.GetService<INotificationService>()?.ShowError(result.ErrorMessage ?? "Browser target unavailable.");
            if (CanInteract)
                Activate();
        }
        finally
        {
            _suppressOutsideDismissal = false;
            _browserStepBusy = false;
        }
    }

    private Task ExecuteBrowserActionAsync(BrowserProfile profile, string actionId)
    {
        var def = BrowserCatalog.FindById(actionId);
        var keys = BrowserCatalog.ResolveShortcut(actionId, profile);
        if (keys == null)
        {
            _serviceProvider.GetService<INotificationService>()?.ShowInfo(
                $"{def?.Name ?? actionId} is not supported in {profile.DisplayName}.",
                profile.DisplayName);
            return Task.CompletedTask;
        }
        return SendTargetShortcutAsync(keys);
    }

    private async Task LoadWebsitesDialAsync(BrowserProfile? profile = null, bool pushHistory = true, int page = 0)
    {
        var repo = _serviceProvider.GetRequiredService<IRepository<Bookmark>>();
        var bookmarks = (await repo.GetAllAsync()).ToList();
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        if (bookmarks.Count == 0)
        {
            var defaults = new (string Title, string Url, string Color)[]
            {
                ("Google", "https://www.google.com", "#4285F4"),
                ("YouTube", "https://www.youtube.com", "#EF4444"),
                ("GitHub", "https://github.com", "#6366F1"),
                ("ChatGPT", "https://chatgpt.com", "#10B981"),
                ("Gmail", "https://mail.google.com", "#EA4335"),
                ("Reddit", "https://www.reddit.com", "#F97316")
            };
            foreach (var (title, url, color) in defaults)
            {
                var bm = new Bookmark { Title = title, Url = url, Color = color, IconGlyph = "\uE774", IsFavorite = true };
                await repo.InsertAsync(bm);
                bookmarks.Add(bm);
            }
        }

        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        HideSnippetPreview();
        _inlineDialActions.Clear();
        _websiteSectors.Clear();
        _outerSectors.Clear();
        _websiteBrowserProfile = profile;
        _websitePage = Math.Max(0, page);

        var ordered = bookmarks
            .OrderByDescending(b => b.IsFavorite)
            .ThenByDescending(b => b.ClickCount)
            .ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        const int innerSlots = 6;
        const int maxOuterSites = 7;
        int pageCapacity = innerSlots + maxOuterSites;
        int startIdx = _websitePage * pageCapacity;
        if (startIdx >= ordered.Count && _websitePage > 0)
        {
            _websitePage = 0;
            startIdx = 0;
        }

        var menu = new RadialMenu { Name = "Websites", SectorCount = 6 };
        _menu = menu;

        void AddSiteSector(ICollection<RadialSector> target, Bookmark bm, bool inner)
        {
            var captured = bm;
            var id = $"site-{(inner ? "i" : "o")}-{target.Count}";
            _websiteSectors[id] = captured;
            _inlineDialActions[id] = () => OpenWebsiteBookmarkAsync(captured, repo);
            target.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = target.Count,
                Label = captured.IsFavorite ? $"★ {captured.Title}" : captured.Title,
                ActionId = id,
                IconGlyph = string.IsNullOrWhiteSpace(captured.IconGlyph) ? "\uE774" : captured.IconGlyph,
                Color = string.IsNullOrWhiteSpace(captured.Color) ? "#0EA5E9" : captured.Color,
                IsEnabled = true
            });
        }

        foreach (var bm in ordered.Skip(startIdx).Take(innerSlots))
            AddSiteSector(menu.Sectors, bm, inner: true);

        while (menu.Sectors.Count < innerSlots)
        {
            var addId = $"site-add-empty-{menu.Sectors.Count}";
            _inlineDialActions[addId] = AddWebsiteBookmarkAsync;
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = menu.Sectors.Count,
                Label = "Add Site",
                ActionId = addId,
                IconGlyph = "\uE710",
                Color = "#6366F1",
                IsEnabled = true
            });
        }

        bool hasPrev = _websitePage > 0;
        bool hasNext = startIdx + pageCapacity < ordered.Count;
        int outerSiteSlots = maxOuterSites - (hasPrev ? 1 : 0) - (hasNext ? 1 : 0);

        if (hasPrev)
            AddOuter("Prev Page", "\uE72B", () => LoadWebsitesDialAsync(_websiteBrowserProfile, pushHistory: false, page: _websitePage - 1));

        foreach (var extra in ordered.Skip(startIdx + innerSlots).Take(outerSiteSlots))
            AddSiteSector(_outerSectors, extra, inner: false);

        if (hasNext)
            AddOuter("Next Page", "\uE72A", () => LoadWebsitesDialAsync(_websiteBrowserProfile, pushHistory: false, page: _websitePage + 1));

        AddOuter("Add Site", "\uE710", AddWebsiteBookmarkAsync);

        RadialControl.SetPresentationMode(RadialPresentationMode.DualLayerRing);
        RadialControl.SetContextInfo("Websites", "BOOKMARKS", "Click to open · Right-click to manage · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private Task OpenWebsiteBookmarkAsync(Bookmark bookmark, IRepository<Bookmark> repo) => ExecuteAfterDismissalAsync(async _ =>
    {
        bookmark.ClickCount++;
        bookmark.ModifiedAt = DateTime.UtcNow;
        await repo.UpdateAsync(bookmark);
        var ok = _serviceProvider.GetRequiredService<ProcessService>().OpenUrl(bookmark.Url);
        if (ok)
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess(bookmark.Title, "Website");
        else
            _serviceProvider.GetService<INotificationService>()?.ShowError($"Could not open {bookmark.Url}", "Website");
    });

    private async Task AddWebsiteBookmarkAsync()
    {
        _suppressOutsideDismissal = true;
        Orbit.App.ViewModels.ActionAssignment? chosen = null;
        try
        {
            chosen = WebsiteLinkWindow.Choose(this);
        }
        finally
        {
            _suppressOutsideDismissal = false;
            if (CanInteract) Activate();
        }

        if (chosen == null || string.IsNullOrWhiteSpace(chosen.Id)) return;

        var repo = _serviceProvider.GetRequiredService<IRepository<Bookmark>>();
        var bm = new Bookmark
        {
            Title = string.IsNullOrWhiteSpace(chosen.Name) ? chosen.Id : chosen.Name,
            Url = chosen.Id,
            IconGlyph = "\uE774",
            Color = "#0EA5E9",
            IsFavorite = true
        };
        await repo.InsertAsync(bm);
        _serviceProvider.GetService<INotificationService>()?.ShowSuccess($"Added {bm.Title}", "Websites");
        await LoadWebsitesDialAsync(_websiteBrowserProfile, pushHistory: false, page: 0);
    }

    private void OpenWebsiteContextMenu(Bookmark bookmark)
    {
        var repo = _serviceProvider.GetRequiredService<IRepository<Bookmark>>();
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = $"Open {bookmark.Title}" };
        openItem.Click += (_, _) => _ = OpenWebsiteBookmarkAsync(bookmark, repo);
        menu.Items.Add(openItem);

        var copyItem = new MenuItem { Header = "Copy URL" };
        copyItem.Click += async (_, _) =>
        {
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(bookmark.Url);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess("URL copied", bookmark.Title);
            Dismiss();
        };
        menu.Items.Add(copyItem);

        var favItem = new MenuItem { Header = bookmark.IsFavorite ? "Remove from favorites" : "Pin to favorites" };
        favItem.Click += async (_, _) =>
        {
            bookmark.IsFavorite = !bookmark.IsFavorite;
            bookmark.ModifiedAt = DateTime.UtcNow;
            await repo.UpdateAsync(bookmark);
            await LoadWebsitesDialAsync(_websiteBrowserProfile, pushHistory: false, page: _websitePage);
        };
        menu.Items.Add(favItem);

        var addItem = new MenuItem { Header = "Add new website…" };
        addItem.Click += (_, _) => _ = AddWebsiteBookmarkAsync();
        menu.Items.Add(addItem);

        var removeItem = new MenuItem { Header = "Delete website" };
        removeItem.Click += async (_, _) =>
        {
            await repo.DeleteAsync(bookmark.Id);
            await LoadWebsitesDialAsync(_websiteBrowserProfile, pushHistory: false, page: _websitePage);
        };
        menu.Items.Add(removeItem);

        _editorMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_editorMenu, menu)) _editorMenu = null;
        };
        menu.PlacementTarget = this;
        menu.IsOpen = true;
    }
}
