using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using Orbit.Actions.ActionRegistry;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Native;
using Orbit.Windows.Processes;
using Orbit.Windows.SystemActions;
using Orbit.Windows.Windows;

namespace Orbit.App.Views;

public partial class RadialMenuWindow
{
    private bool IsWindowsMenu(RadialMenu menu) => menu.IsSubMenu && menu.Sectors.Any(sector =>
        sector.ActionId != null && _actions.TryGetValue(sector.ActionId, out var action) &&
        action.Type is ActionType.MinimizeWindow or ActionType.MaximizeWindow or ActionType.RestoreWindow or ActionType.OpenAppSwitcher);

    private bool IsToolsMenu(RadialMenu menu) => menu.IsSubMenu && menu.Sectors.Any(sector =>
        sector.ActionId != null && _actions.TryGetValue(sector.ActionId, out var action) &&
        action.Type is ActionType.OpenFileExplorer or ActionType.LaunchTerminal or ActionType.OpenTaskManager);

    private void LoadWindowsOuterSectors()
    {
        _outerSectors.Clear();
        AddOuter("Snap Left", "\uE8A0", () => SnapTargetAsync(WindowManager.SnapRegion.LeftHalf));
        AddOuter("Snap Right", "\uE89F", () => SnapTargetAsync(WindowManager.SnapRegion.RightHalf));
        AddOuter("Top Half", "\uE74A", () => SnapTargetAsync(WindowManager.SnapRegion.TopHalf));
        AddOuter("Bottom Half", "\uE74B", () => SnapTargetAsync(WindowManager.SnapRegion.BottomHalf));
        AddOuter("Center 70%", "\uE740", () => SnapTargetAsync(WindowManager.SnapRegion.Center70));
        AddOuter("Always Top", "\uE718", ToggleTopMostTargetAsync);
        AddOuter("Next Screen", "\uE7F4", MoveNextMonitorAsync);
        AddOuter("New Desktop", "\uE710", () => SendGlobalShortcutAndDismissAsync(0x5B, 0x11, 0x44)); // Win+Ctrl+D
    }

    private void LoadToolsOuterSectors()
    {
        _outerSectors.Clear();
        AddOuter("Clipboard", "\uE77F", () => LoadClipboardDialAsync(pushHistory: true));
        AddOuter("Capture", "\uE722", () => { LoadCaptureDial(pushHistory: true); return Task.CompletedTask; });
        AddOuter("Timer", "\uE823", () => { LoadTimerDial(pushHistory: true); return Task.CompletedTask; });
        AddOuter("Workspaces", "\uE7F4", () => { LoadWorkspacesDial(pushHistory: true); return Task.CompletedTask; });
        AddOuter("Quick Text", "\uE8C8", () => LoadQuickTextDialAsync(pushHistory: true));
        AddOuter("Drive C:", "\uE838", () => { LoadFolderDial(@"C:\", 0, pushHistory: true); return Task.CompletedTask; });
        AddOuter("Snip", "\uE8D2", () => SendGlobalShortcutAndDismissAsync(0x5B, 0x10, 0x53)); // Win+Shift+S
        AddOuter("Brightness", "\uE706", () => { ShowLevel(ActionType.OpenBrightness); return Task.CompletedTask; });
    }

    private void LoadAppContextOuterSectors()
    {
        _outerSectors.Clear();
        var process = string.Empty;
        if (Session is { InputTarget: { ProcessId: > 0 } target })
        {
            try
            {
                using var p = System.Diagnostics.Process.GetProcessById((int)target.ProcessId);
                process = p.ProcessName.ToLowerInvariant();
            }
            catch { }
        }
        if (process is "code" or "cursor" or "devenv" or "windsurf" or "rider64")
        {
            AddOuter("Terminal", "\uE756", () => SendTargetShortcutAsync(0x11, 0xC0)); // Ctrl+`
            AddOuter("Cmd Palette", "\uE756", () => SendTargetShortcutAsync(0x11, 0x10, 0x50)); // Ctrl+Shift+P
            AddOuter("Quick Open", "\uE721", () => SendTargetShortcutAsync(0x11, 0x50)); // Ctrl+P
            AddOuter("Format", "\uE943", () => SendTargetShortcutAsync(0x10, 0x12, 0x46)); // Shift+Alt+F
            AddOuter("Find Files", "\uE721", () => SendTargetShortcutAsync(0x11, 0x10, 0x46)); // Ctrl+Shift+F
            AddOuter("Sidebar", "\uE8A0", () => SendTargetShortcutAsync(0x11, 0x42)); // Ctrl+B
            AddOuter("Clipboard", "\uE77F", () => LoadClipboardDialAsync(pushHistory: true));
            AddOuter("Timer", "\uE823", () => { LoadTimerDial(pushHistory: true); return Task.CompletedTask; });
        }
        else if (process is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "arc")
        {
            AddOuter("New Tab", "\uE710", () => SendTargetShortcutAsync(0x11, 0x54)); // Ctrl+T
            AddOuter("Reopen Tab", "\uE7A7", () => SendTargetShortcutAsync(0x11, 0x10, 0x54)); // Ctrl+Shift+T
            AddOuter("Close Tab", "\uE711", () => SendTargetShortcutAsync(0x11, 0x57)); // Ctrl+W
            AddOuter("Find", "\uE721", () => SendTargetShortcutAsync(0x11, 0x46)); // Ctrl+F
            AddOuter("DevTools", "\uE943", () => SendTargetShortcutAsync(0x7B)); // F12
            AddOuter("History", "\uE81C", () => SendTargetShortcutAsync(0x11, 0x48)); // Ctrl+H
            AddOuter("Downloads", "\uE896", () => SendTargetShortcutAsync(0x11, 0x4A)); // Ctrl+J
            AddOuter("Clipboard", "\uE77F", () => LoadClipboardDialAsync(pushHistory: true));
        }
        else if (process is "explorer")
        {
            AddOuter("New Folder", "\uE8F4", () => SendTargetShortcutAsync(0x11, 0x10, 0x4E)); // Ctrl+Shift+N
            AddOuter("Refresh", "\uE72C", () => SendTargetShortcutAsync(0x74)); // F5
            AddOuter("Properties", "\uE946", () => SendTargetShortcutAsync(0x12, 0x0D)); // Alt+Enter
            AddOuter("Address", "\uE70F", () => SendTargetShortcutAsync(0x12, 0x44)); // Alt+D
            AddOuter("Search", "\uE721", () => SendTargetShortcutAsync(0x11, 0x46)); // Ctrl+F
            AddOuter("Drive C:", "\uE838", () => { LoadFolderDial(@"C:\", 0, pushHistory: true); return Task.CompletedTask; });
            AddOuter("Clipboard", "\uE77F", () => LoadClipboardDialAsync(pushHistory: true));
            AddOuter("Capture", "\uE722", () => { LoadCaptureDial(pushHistory: true); return Task.CompletedTask; });
        }
        else
        {
            AddOuter("Clipboard", "\uE77F", () => LoadClipboardDialAsync(pushHistory: true));
            AddOuter("Capture", "\uE722", () => { LoadCaptureDial(pushHistory: true); return Task.CompletedTask; });
            AddOuter("Timer", "\uE823", () => { LoadTimerDial(pushHistory: true); return Task.CompletedTask; });
            AddOuter("Workspaces", "\uE7F4", () => { LoadWorkspacesDial(pushHistory: true); return Task.CompletedTask; });
            AddOuter("Brightness", "\uE706", () => { ShowLevel(ActionType.OpenBrightness); return Task.CompletedTask; });
            AddOuter("Prev Track", "\uE892", () => SendMediaKey(0xB1, "Previous Track"));
            AddOuter("Play / Pause", "\uE768", () => SendMediaKey(0xB3, "Play / Pause"));
            AddOuter("Next Track", "\uE893", () => SendMediaKey(0xB0, "Next Track"));
        }
    }

    private RadialMenu? _prePowerDragMenu;
    private (RadialMenu Menu, ContextSnapshot Snapshot, IReadOnlyList<ContextActionDescriptor?> Actions)? _prePowerDragContext;
    private bool _prePowerDragWasContextual;

    private void OnCenterDragStarted(object? sender, EventArgs e)
    {
        if (!CanInteract || _selecting) return;
        _prePowerDragMenu = _menu;
        _prePowerDragContext = _contextDial;
        _prePowerDragWasContextual = _contextSnapshot != null;

        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();

        var powerMenu = new RadialMenu { Name = "Power & Session", SectorCount = 6 };
        _menu = powerMenu;

        void AddPower(string label, string glyph, Func<Task> handler)
        {
            var id = $"power-in-{powerMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            powerMenu.Sectors.Add(new RadialSector
            {
                MenuId = powerMenu.Id,
                Index = powerMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }

        AddPower("Sleep", "\uE708", () => ExecuteAfterDismissalAsync(_ =>
        {
            var notify = _serviceProvider?.GetService<INotificationService>();
            if (_serviceProvider?.GetService<WindowManager>()?.SleepPc() == true)
                notify?.ShowInfo("Putting PC to sleep…", "Power");
            else
                notify?.ShowError("Could not put PC to sleep.", "Power");
            return Task.CompletedTask;
        }));
        AddPower("Restart", "\uE777", () => ExecuteAfterDismissalAsync(_ =>
        {
            var notify = _serviceProvider?.GetService<INotificationService>();
            if (_serviceProvider?.GetService<WindowManager>()?.RunSystemShutdown("/r /t 0") == true)
                notify?.ShowInfo("Restarting Windows…", "Power");
            else
                notify?.ShowError("Could not restart Windows.", "Power");
            return Task.CompletedTask;
        }));
        AddPower("Shut Down", "\uE7E8", () => ExecuteAfterDismissalAsync(_ =>
        {
            var notify = _serviceProvider?.GetService<INotificationService>();
            if (_serviceProvider?.GetService<WindowManager>()?.RunSystemShutdown("/s /t 0") == true)
                notify?.ShowInfo("Shutting down Windows…", "Power");
            else
                notify?.ShowError("Could not shut down Windows.", "Power");
            return Task.CompletedTask;
        }));
        AddPower("Close Tabs", "\uE711", () => ExecuteAfterDismissalAsync(_ =>
        {
            var notify = _serviceProvider?.GetService<INotificationService>();
            var enumSvc = _serviceProvider?.GetService<Orbit.Windows.Windows.WindowEnumerationService>();
            var wm = _serviceProvider?.GetService<WindowManager>();
            if (enumSvc == null || wm == null)
            {
                notify?.ShowError("Window manager unavailable.", "Close All Tabs");
                return Task.CompletedTask;
            }
            var open = enumSvc.GetOpenWindows("orbit;taskmgr;shellexperiencehost;searchhost;startmenuexperiencehost;textinputhost;lockapp");
            int closed = wm.CloseAllWindows(open);
            if (closed > 0)
                notify?.ShowSuccess($"Closed {closed} open window{(closed == 1 ? "" : "s")}", "Close All Tabs");
            else
                notify?.ShowInfo("No open windows to close", "Close All Tabs");
            return Task.CompletedTask;
        }));
        AddPower("Sign Out", "\uE77B", () => ExecuteAfterDismissalAsync(_ =>
        {
            var notify = _serviceProvider?.GetService<INotificationService>();
            if (_serviceProvider?.GetService<WindowManager>()?.RunSystemShutdown("/l") == true)
                notify?.ShowInfo("Signing out…", "Power");
            else
                notify?.ShowError("Could not sign out.", "Power");
            return Task.CompletedTask;
        }));
        AddPower("Lock PC", "\uE72E", () => ExecuteAfterDismissalAsync(_ =>
        {
            if (_serviceProvider?.GetService<WindowManager>()?.LockWorkstation() != true)
                _serviceProvider?.GetService<INotificationService>()?.ShowError("Could not lock PC.", "Power");
            return Task.CompletedTask;
        }));

        RadialControl.SetContextInfo("Release to run", "POWER MENU", "Drop on an option to execute · Release on center to cancel");
        RadialControl.SetMenu(powerMenu);
    }

    private void OnCenterDragCancelled(object? sender, EventArgs e)
    {
        if (!CanInteract) return;
        if (_prePowerDragWasContextual && _prePowerDragContext is { } ctx && !ctx.Snapshot.IsExpired)
            LoadContextMenu(ctx.Menu, ctx.Snapshot, ctx.Actions, _regularRoot);
        else if (_prePowerDragMenu != null)
            LoadMenu(_prePowerDragMenu);
        _prePowerDragMenu = null;
        _prePowerDragContext = null;
        _prePowerDragWasContextual = false;
    }

    private void AddOuter(string label, string glyph, Func<Task> handler)
    {
        var id = $"dial-outer-{_outerSectors.Count}";
        _inlineDialActions[id] = handler;
        _outerSectors.Add(new RadialSector
        {
            Index = _outerSectors.Count,
            Label = label,
            ActionId = id,
            IconGlyph = glyph,
            IsEnabled = true
        });
    }

    private async Task LoadClipboardDialAsync(bool pushHistory = false)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var history = _serviceProvider.GetService<ClipboardHistoryService>();
        if (history != null) await history.CaptureLatestAsync();
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        var dialMenu = new RadialMenu { Name = "Clipboard Ring", SectorCount = 6 };
        _menu = dialMenu;

        void AddClipInner(string label, string glyph, Func<Task> handler)
        {
            var id = $"clip-in-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }

        AddClipInner("Paste Latest", "\uE77F", async () =>
        {
            var text = history?.Items.FirstOrDefault() ?? await _serviceProvider.GetRequiredService<IClipboardService>().GetTextAsync();
            if (string.IsNullOrEmpty(text))
            {
                Report(ActionResult.Fail("Clipboard is empty."));
                return;
            }
            await ExecuteAfterDismissalAsync(async ct =>
            {
                Report(await _serviceProvider.GetRequiredService<IClipboardService>()
                    .PasteAsync(text, Session?.InputTarget ?? default, ct));
            });
        });
        AddClipInner("Copy Plain", "\uE8C8", async () =>
        {
            var clip = _serviceProvider.GetRequiredService<IClipboardService>();
            var text = await clip.GetTextAsync();
            if (string.IsNullOrEmpty(text)) { Report(ActionResult.Fail("Clipboard is empty.")); return; }
            await clip.SetTextAsync(text.Trim(), SessionToken);
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("Cleaned plain text on clipboard");
        });
        AddClipInner("Save Snippet", "\uE74E", async () =>
        {
            var text = history?.Items.FirstOrDefault() ?? await _serviceProvider.GetRequiredService<IClipboardService>().GetTextAsync();
            if (string.IsNullOrWhiteSpace(text)) { Report(ActionResult.Fail("Clipboard has no text to save.")); return; }
            var title = text.Trim().ReplaceLineEndings(" ");
            if (title.Length > 28) title = title[..28].Trim() + "...";
            var ok = await _serviceProvider.GetRequiredService<ISnippetRepository>().InsertAsync(new Snippet
            {
                Title = title,
                Content = text,
                Tags = "clipboard"
            });
            if (ok) _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Saved \"{title}\" to Quick Text");
            else Report(ActionResult.Fail("Could not save snippet."));
        });
        AddClipInner("Clear", "\uE74D", async () =>
        {
            await _serviceProvider.GetRequiredService<IClipboardService>().ClearAsync();
            history?.Clear();
            _serviceProvider.GetRequiredService<INotificationService>().ShowInfo("Clipboard cleared");
            await LoadClipboardDialAsync(pushHistory: false);
        });
        AddClipInner("Refresh", "\uE72C", () => LoadClipboardDialAsync(pushHistory: false));
        AddClipInner("Back", "\uE72B", async () => { if (!await NavigateBackAsync()) CloseWithFade(); });

        if (history != null)
        {
            foreach (var item in history.Items.Take(8))
            {
                var captured = item;
                var preview = captured.Trim().ReplaceLineEndings(" ");
                if (preview.Length > 14) preview = preview[..13] + "…";
                AddOuter(preview, "\uE8C8", async () =>
                {
                    await ExecuteAfterDismissalAsync(async ct =>
                    {
                        Report(await _serviceProvider.GetRequiredService<IClipboardService>()
                            .PasteAsync(captured, Session?.InputTarget ?? default, ct));
                    });
                });
            }
        }

        RadialControl.SetContextInfo("Clipboard", "CLIPBOARD RING", "Click an outer clip to paste · Center or Backspace to go back");
        RadialControl.SetMenu(dialMenu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void LoadCaptureDial(bool pushHistory = false)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var dialMenu = new RadialMenu { Name = "Capture & Color", SectorCount = 6 };
        _menu = dialMenu;

        void AddCap(string label, string glyph, Func<Task> handler)
        {
            var id = $"cap-in-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }

        AddCap("Snip Region", "\uE722", () => SendGlobalShortcutAndDismissAsync(0x5B, 0x10, 0x53)); // Win+Shift+S
        AddCap("Capture Win", "\uE7C4", CaptureTargetWindowAsync);
        AddCap("Color Picker", "\uE790", SampleCursorColorAsync);
        AddCap("Screenshots", "\uE8B9", () =>
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
            if (!Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            LoadFolderDial(dir, 0, pushHistory: true);
            return Task.CompletedTask;
        });
        AddCap("Paint", "\uE790", () => ExecuteAfterDismissalAsync(_ =>
        {
            using var _proc = _serviceProvider.GetRequiredService<ProcessService>().LaunchApplication("mspaint.exe");
            return Task.CompletedTask;
        }));
        AddCap("Back", "\uE72B", async () => { if (!await NavigateBackAsync()) CloseWithFade(); });

        RadialControl.SetContextInfo("Capture", "CAPTURE & COLOR", "Sample screen color, capture window, or snip");
        RadialControl.SetMenu(dialMenu);
    }

    private void LoadWorkspacesDial(bool pushHistory = false)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var dialMenu = new RadialMenu { Name = "Workspaces", SectorCount = 6 };
        _menu = dialMenu;

        void AddScene(string label, string glyph, Func<Task> handler)
        {
            var id = $"scene-in-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }

        AddScene("Coding", "\uE943", () => ExecuteAfterDismissalAsync(async ct =>
        {
            var proc = _serviceProvider.GetRequiredService<ProcessService>();
            using var p = proc.LaunchApplication("code");
            await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
                .ExecuteAsync(new OrbitAction { Type = ActionType.LaunchTerminal, Name = "Terminal" }, Session?.InputTarget ?? default, ct);
            if (_serviceProvider.GetService<AudioLevel>() is { } audio)
            {
                try { await audio.SetAsync("", 30, ct); } catch (COMException) { }
            }
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("Coding workspace ready", "Workspace");
        }));
        AddScene("Focus 25m", "\uE823", async () =>
        {
            _serviceProvider.GetService<FocusTimerService>()?.Start(TimeSpan.FromMinutes(25));
            if (_serviceProvider.GetService<MicrophoneLevel>() is { } mic)
            {
                try
                {
                    var r = await mic.ReadAsync("", SessionToken);
                    if (r.Muted != true) await mic.ToggleMuteAsync("", SessionToken);
                }
                catch (COMException) { }
            }
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("25-minute Focus scene started (Mic muted)", "Workspace");
            CloseWithFade();
        });
        AddScene("Meeting", "\uE720", async () =>
        {
            if (_serviceProvider.GetService<MicrophoneLevel>() is { } mic)
            {
                try
                {
                    var r = await mic.ReadAsync("", SessionToken);
                    if (r.Muted == true) await mic.ToggleMuteAsync("", SessionToken);
                }
                catch (COMException) { }
            }
            if (_serviceProvider.GetService<AudioLevel>() is { } audio)
            {
                try { await audio.SetAsync("", 70, SessionToken); } catch (COMException) { }
            }
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("Meeting audio ready (Mic live, Vol 70%)", "Workspace");
            CloseWithFade();
        });
        AddScene("Study 45m", "\uE736", async () =>
        {
            _serviceProvider.GetService<FocusTimerService>()?.Start(TimeSpan.FromMinutes(45));
            if (_serviceProvider.GetService<AudioLevel>() is { } audio)
            {
                try { await audio.SetAsync("", 25, SessionToken); } catch (COMException) { }
            }
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("45-minute Study scene started", "Workspace");
            CloseWithFade();
        });
        AddScene("Break 5m", "\uE708", () =>
        {
            _serviceProvider.GetService<FocusTimerService>()?.Start(TimeSpan.FromMinutes(5));
            _serviceProvider.GetService<WindowManager>()?.ShowDesktop();
            _serviceProvider.GetRequiredService<INotificationService>().ShowInfo("5-minute Break timer started", "Workspace");
            CloseWithFade();
            return Task.CompletedTask;
        });
        AddScene("Back", "\uE72B", async () => { if (!await NavigateBackAsync()) CloseWithFade(); });

        RadialControl.SetContextInfo("Workspaces", "SCENES", "One-click workspace & focus scenes");
        RadialControl.SetMenu(dialMenu);
    }

    private void LoadTimerDial(bool pushHistory = false)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var timer = _serviceProvider.GetService<FocusTimerService>();
        var dialMenu = new RadialMenu { Name = "Focus Timer", SectorCount = 6 };
        _menu = dialMenu;

        void AddTimerItem(string label, string glyph, Action handler)
        {
            var id = $"timer-in-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = () => { handler(); return Task.CompletedTask; };
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }

        AddTimerItem("5 min", "\uE823", () => StartMinutes(5));
        AddTimerItem("15 min", "\uE823", () => StartMinutes(15));
        AddTimerItem("25 min", "\uE823", () => StartMinutes(25));
        AddTimerItem("45 min", "\uE823", () => StartMinutes(45));
        AddTimerItem(timer?.IsRunning == true ? "Pause" : "Resume", "\uE768", () =>
        {
            timer?.TogglePause();
            LoadTimerDial(pushHistory: false);
        });
        AddTimerItem("Reset", "\uE72C", () =>
        {
            timer?.Reset();
            LoadTimerDial(pushHistory: false);
        });

        var title = timer is { HasActiveTimer: true } ? timer.FormattedRemaining : "Focus Timer";
        var badge = timer is { IsRunning: true } ? "RUNNING" : timer is { IsPaused: true } ? "PAUSED" : "TIMER";
        RadialControl.SetContextInfo(title, badge, "Pick a duration · Center or Backspace to go back");
        RadialControl.SetMenu(dialMenu);

        void StartMinutes(int mins)
        {
            timer?.Start(TimeSpan.FromMinutes(mins));
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Started {mins}-minute focus timer", "Orbit Timer");
            LoadTimerDial(pushHistory: false);
        }
    }

    private Task SnapTargetAsync(WindowManager.SnapRegion region) => ExecuteAfterDismissalAsync(_ =>
    {
        var hwnd = Session?.InputTarget.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero || _serviceProvider.GetService<WindowManager>()?.SnapWindow(hwnd, region) != true)
            Report(ActionResult.Fail("Could not snap the target window."));
        else
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess($"Snapped {region}", "Window");
        return Task.CompletedTask;
    });

    private Task ToggleTopMostTargetAsync() => ExecuteAfterDismissalAsync(_ =>
    {
        var hwnd = Session?.InputTarget.Handle ?? IntPtr.Zero;
        var wm = _serviceProvider.GetService<WindowManager>();
        if (hwnd == IntPtr.Zero || wm == null) { Report(ActionResult.Fail("No target window.")); return Task.CompletedTask; }
        var (ok, topMost) = wm.ToggleAlwaysOnTop(hwnd);
        if (ok) _serviceProvider.GetRequiredService<INotificationService>()
            .ShowInfo(topMost ? "Window pinned Always on Top" : "Window unpinned from Top", "Window");
        else Report(ActionResult.Fail("Could not update window pin state."));
        return Task.CompletedTask;
    });

    private Task MoveNextMonitorAsync() => ExecuteAfterDismissalAsync(_ =>
    {
        var hwnd = Session?.InputTarget.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero || _serviceProvider.GetService<WindowManager>()?.MoveToNextMonitor(hwnd) != true)
            Report(ActionResult.Fail("No secondary display or target window available."));
        else
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess("Moved to next display", "Window");
        return Task.CompletedTask;
    });

    private Task SampleCursorColorAsync()
    {
        NativeMethods.GetCursorPos(out var pt);
        var hex = WindowManager.SampleScreenColorHex(pt.X, pt.Y);
        if (hex == null)
        {
            Report(ActionResult.Fail("Could not sample screen color."));
            return Task.CompletedTask;
        }
        return ExecuteAfterDismissalAsync(async ct =>
        {
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(hex, ct);
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Copied {hex}", "Color Picker");
        });
    }

    private Task CaptureTargetWindowAsync() => ExecuteAfterDismissalAsync(_ =>
    {
        var hwnd = Session?.InputTarget.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            Report(ActionResult.Fail("Could not capture target window."));
            return Task.CompletedTask;
        }
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return Task.CompletedTask;

        using var bmp = new System.Drawing.Bitmap(width, height);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height));
        var hBitmap = bmp.GetHbitmap();
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            System.Windows.Clipboard.SetImage(source);
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess("Captured window screenshot to clipboard", "Capture");
        }
        finally
        {
            DeleteObject(hBitmap);
        }
        return Task.CompletedTask;
    });

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    private Task SendTargetShortcutAsync(params ushort[] keys) => ExecuteAfterDismissalAsync(async ct =>
    {
        if (Session is not { InputTarget: var target } || !target.IsKnown)
        {
            Report(ActionResult.Fail("No foreground target window."));
            return;
        }
        var keyboard = _serviceProvider.GetRequiredService<KeyboardInputService>();
        if (!await keyboard.WaitForModifiersAsync(target, ct))
        {
            Report(ActionResult.Fail("Release held keys or keep target window focused."));
            return;
        }
        Report(keyboard.Send(target, keys, ct));
    });

    private Task SendGlobalShortcutAndDismissAsync(params ushort[] keys) => ExecuteAfterDismissalAsync(_ =>
    {
        var platform = _serviceProvider.GetRequiredService<IWindowPlatform>();
        var inputs = keys.Select(k => new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = k } }
        }).Concat(keys.Reverse().Select(k => new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = k, dwFlags = NativeMethods.KEYEVENTF_KEYUP } }
        })).ToArray();
        platform.SendInput(inputs);
        return Task.CompletedTask;
    });
}
