using Microsoft.Extensions.DependencyInjection;
using Orbit.Actions.Browser;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Windows;

namespace Orbit.App.Views;

public partial class RadialMenuWindow
{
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
        AddOuter("Tab Wheel", "\uE737", () => { OpenBrowserTabRotary(profile); return Task.CompletedTask; });
        AddOuter("Zoom Dial", "\uE8A3", () => { OpenBrowserZoomRotary(profile); return Task.CompletedTask; });
        AddOuter("Forward", "\uE72A", () => ExecuteBrowserActionAsync(profile, "browser.navigation.forward"));
        AddOuter("Address", "\uE70F", () => ExecuteBrowserActionAsync(profile, "browser.navigation.address"));
        AddOuter("Find", "\uE721", () => ExecuteBrowserActionAsync(profile, "browser.page.find"));
        AddOuter("Downloads", "\uE896", () => ExecuteBrowserActionAsync(profile, "browser.utility.downloads"));
        AddOuter("History", "\uE81C", () => ExecuteBrowserActionAsync(profile, "browser.utility.history"));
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

        AddTool("Tab Wheel", "\uE737", "#3B82F6", () => { OpenBrowserTabRotary(profile); return Task.CompletedTask; });
        AddTool("Zoom Dial", "\uE8A3", "#10B981", () => { OpenBrowserZoomRotary(profile); return Task.CompletedTask; });
        AddTool("Tabs", "\uE710", "#6366F1", () => { LoadBrowserCategoryRing(profile, BrowserCategory.TabManagement, "Tab Management"); return Task.CompletedTask; });
        AddTool("Navigate", "\uE80F", "#0EA5E9", () => { LoadBrowserCategoryRing(profile, BrowserCategory.Navigation, "Navigation"); return Task.CompletedTask; });
        AddTool("Page", "\uE72C", "#8B5CF6", () => { LoadBrowserCategoryRing(profile, BrowserCategory.PageControls, "Page Controls"); return Task.CompletedTask; });
        AddTool("Utilities", "\uE896", "#F59E0B", () => { LoadBrowserCategoryRing(profile, BrowserCategory.Utilities, "Utilities"); return Task.CompletedTask; });
        AddTool("Privacy", "\uE72E", "#EC4899", () => { LoadBrowserCategoryRing(profile, BrowserCategory.WindowPrivacy, "Window & Privacy"); return Task.CompletedTask; });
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

    private void OpenBrowserTabRotary(BrowserProfile profile)
    {
        _browserRotaryLastPercent = 50;
        _lastBrowserRotaryTick = 0;
        RadialControl.ShowLevelDial(
            "Tab Switcher",
            profile.DisplayName.ToUpperInvariant(),
            50,
            isBrightness: false,
            step: 8,
            onChanged: next =>
            {
                double delta = next - _browserRotaryLastPercent;
                if (Math.Abs(delta) < 1) return;
                _browserRotaryLastPercent = next;
                bool forward = delta > 0;
                _ = DispatchBrowserRotaryStepAsync(
                    profile,
                    forward ? "browser.tab.next" : "browser.tab.previous",
                    forward ? "Next →" : "← Prev");
            },
            onExit: () =>
            {
                if (_menu != null) RadialControl.SetContextInfo(_menu.Name, profile.DisplayName.ToUpperInvariant());
            },
            centerText: "Tabs");
    }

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
}
