using Microsoft.Extensions.DependencyInjection;
using Orbit.Actions.Packs;
using Orbit.Actions.Tools;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Windows;

namespace Orbit.App.Views;

public partial class RadialMenuWindow
{
    private void LoadAppPackOuterSectors(AppContextPack pack)
    {
        _outerSectors.Clear();
        foreach (var act in pack.PrimaryActions.Take(7))
        {
            var captured = act;
            AddOuter(captured.ShortLabel, captured.IconGlyph, () => ExecutePackActionAsync(pack, captured));
        }
        AddOuter(pack.Badge, "\uE71D", () => { LoadAppPackRing(pack, pushHistory: true); return Task.CompletedTask; });
    }

    private void LoadAppPackRing(AppContextPack pack, bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;

        var menu = new RadialMenu { Name = pack.Name, SectorCount = 8 };
        _menu = menu;

        foreach (var act in pack.PrimaryActions.Take(7))
        {
            var captured = act;
            var id = $"pack-act-{menu.Sectors.Count}";
            _inlineDialActions[id] = () => ExecutePackActionAsync(pack, captured);
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = menu.Sectors.Count,
                Label = captured.ShortLabel,
                ActionId = id,
                IconGlyph = captured.IconGlyph,
                Color = pack.AccentColor,
                IsEnabled = true
            });
        }

        var moreId = "pack-more";
        _inlineDialActions[moreId] = () => { LoadAppPackMoreRing(pack, pushHistory: true); return Task.CompletedTask; };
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

        foreach (var rot in pack.RotaryControls)
        {
            var capturedRot = rot;
            AddOuter(capturedRot.ShortLabel, capturedRot.IconGlyph, () => { OpenAppPackRotary(pack, capturedRot); return Task.CompletedTask; });
        }
        foreach (var sec in pack.SecondaryActions.Take(Math.Max(0, 8 - _outerSectors.Count)))
        {
            var capturedSec = sec;
            AddOuter(capturedSec.ShortLabel, capturedSec.IconGlyph, () => ExecutePackActionAsync(pack, capturedSec));
        }

        var descriptor = PresentationResolver.ResolveForProcess(null, _glass);
        var mode = _glass.UseClassicRadial
            ? RadialPresentationMode.StandardActionRing
            : pack.PackId switch
            {
                AppPackId.FileExplorer => RadialPresentationMode.IntelligentContextRing,
                AppPackId.Developer or AppPackId.Documents or AppPackId.Blender => RadialPresentationMode.DualLayerRing,
                AppPackId.Terminal or AppPackId.Spreadsheets or AppPackId.PdfReader or AppPackId.Presentations or AppPackId.Desktop => RadialPresentationMode.NavigationPad,
                AppPackId.MediaPlayer => RadialPresentationMode.ArcController,
                _ => descriptor.Mode
            };
        RadialControl.SetPresentationMode(mode);
        if (mode == RadialPresentationMode.ArcController)
            RadialControl.SetArcProgress(null);

        RadialControl.SetContextInfo(pack.Name, pack.Badge, $"{mode} · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void LoadAppPackMoreRing(AppContextPack pack, bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();

        var items = new List<(string Label, string Glyph, Func<Task> Handler)>();
        foreach (var rot in pack.RotaryControls)
        {
            var capturedRot = rot;
            items.Add((capturedRot.ShortLabel, capturedRot.IconGlyph, () => { OpenAppPackRotary(pack, capturedRot); return Task.CompletedTask; }));
        }
        foreach (var sec in pack.SecondaryActions)
        {
            var capturedSec = sec;
            items.Add((capturedSec.ShortLabel, capturedSec.IconGlyph, () => ExecutePackActionAsync(pack, capturedSec)));
        }
        items.Add(("Engineering", "\uE8EF", () => { LoadEngineeringDial(pushHistory: true); return Task.CompletedTask; }));
        if (pack.PackId != AppPackId.Desktop)
            items.Add(("Desktop", "\uE7C4", () => { LoadAppPackRing(AppContextCatalog.GetDesktopPack(), pushHistory: true); return Task.CompletedTask; }));

        int innerCount = Math.Clamp(((Math.Min(items.Count, 8) + 1) / 2) * 2, 4, 8);
        var menu = new RadialMenu { Name = $"{pack.Name} Tools", SectorCount = innerCount };
        _menu = menu;

        for (int i = 0; i < innerCount; i++)
        {
            if (i < items.Count)
            {
                var item = items[i];
                var id = $"pack-more-{i}";
                _inlineDialActions[id] = item.Handler;
                menu.Sectors.Add(new RadialSector
                {
                    MenuId = menu.Id,
                    Index = i,
                    Label = item.Label,
                    ActionId = id,
                    IconGlyph = item.Glyph,
                    Color = pack.AccentColor,
                    IsEnabled = true
                });
            }
            else
            {
                menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = "", IsEnabled = false });
            }
        }

        foreach (var extra in items.Skip(innerCount).Take(8))
            AddOuter(extra.Label, extra.Glyph, extra.Handler);

        RadialControl.SetContextInfo($"{pack.Name} Tools", pack.Badge, "Select a tool · Esc to go back");
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void LoadEngineeringDial(bool pushHistory = true)
    {
        if (pushHistory && _menu != null) _menuHistory.Push(_menu);
        ResetVolumeWheel();
        _inlineDialActions.Clear();
        _outerSectors.Clear();

        var menu = new RadialMenu { Name = "Engineering & QA", SectorCount = 6 };
        _menu = menu;

        void AddEng(string label, string glyph, string color, Func<Task> handler)
        {
            var id = $"eng-{menu.Sectors.Count}";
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

        AddEng("UUID v4", "\uE8C8", "#6366F1", async () =>
        {
            var uuid = EngineeringToolkit.NewUuidV4();
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(uuid);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess(uuid, "UUID v4 Copied");
        });
        AddEng("Epoch Now", "\uE823", "#10B981", async () =>
        {
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(ts);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess(EngineeringToolkit.CurrentUnixTimestamps(), "Unix Epoch Copied");
        });
        AddEng("Base Conv", "\uE8EF", "#3B82F6", async () =>
        {
            var clip = _serviceProvider.GetRequiredService<IClipboardService>();
            var raw = await clip.GetTextAsync();
            if (EngineeringToolkit.TryFormatNumberBases(raw, out var res))
            {
                await clip.SetTextAsync(res);
                _serviceProvider.GetService<INotificationService>()?.ShowSuccess(res, "Base Converter");
            }
            else
            {
                _serviceProvider.GetService<INotificationService>()?.ShowInfo("Copy an integer, 0x..., or 0b... first.", "Base Converter");
            }
        });
        AddEng("SHA-256", "\uE9D5", "#8B5CF6", async () =>
        {
            var clip = _serviceProvider.GetRequiredService<IClipboardService>();
            var raw = await clip.GetTextAsync();
            if (string.IsNullOrEmpty(raw))
            {
                _serviceProvider.GetService<INotificationService>()?.ShowInfo("Clipboard has no text to hash.", "SHA-256");
                return;
            }
            var hash = EngineeringToolkit.ComputeSha256Hex(raw);
            await clip.SetTextAsync(hash);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess($"{hash[..16]}… (copied)", "SHA-256");
        });
        AddEng("CRC-32", "\uE943", "#F59E0B", async () =>
        {
            var clip = _serviceProvider.GetRequiredService<IClipboardService>();
            var raw = await clip.GetTextAsync();
            if (string.IsNullOrEmpty(raw))
            {
                _serviceProvider.GetService<INotificationService>()?.ShowInfo("Clipboard has no text for CRC-32.", "CRC-32");
                return;
            }
            var crc = $"0x{EngineeringToolkit.ComputeCrc32(System.Text.Encoding.UTF8.GetBytes(raw)):X8}";
            await clip.SetTextAsync(crc);
            _serviceProvider.GetService<INotificationService>()?.ShowSuccess(crc, "CRC-32 Copied");
        });
        AddEng("Desktop", "\uE7C4", "#0EA5E9", () => { LoadAppPackRing(AppContextCatalog.GetDesktopPack(), pushHistory: true); return Task.CompletedTask; });

        RadialControl.SetContextInfo("Engineering & QA", "TOOLS", "Local utilities · Esc to go back");
        RadialControl.SetMenu(menu);
    }

    private void OpenAppPackRotary(AppContextPack pack, AppPackRotary rotary)
    {
        _browserRotaryLastPercent = 50;
        _lastBrowserRotaryTick = 0;
        RadialControl.SetPresentationMode(RadialPresentationMode.PrecisionDial);
        RadialControl.ShowLevelDial(
            rotary.Title,
            pack.Badge,
            50,
            isBrightness: false,
            step: 8,
            onChanged: next =>
            {
                double delta = next - _browserRotaryLastPercent;
                if (Math.Abs(delta) < 1) return;
                _browserRotaryLastPercent = next;
                bool forward = delta > 0;
                _ = DispatchPackRotaryStepAsync(
                    forward ? rotary.IncreaseKeys : rotary.DecreaseKeys,
                    forward ? rotary.IncreaseLabel : rotary.DecreaseLabel);
            },
            onExit: () =>
            {
                if (_menu != null) RadialControl.SetContextInfo(_menu.Name, pack.Badge);
            },
            onMute: rotary.ResetKeys != null
                ? () => { _ = DispatchPackRotaryStepAsync(rotary.ResetKeys, rotary.ResetLabel, bypassThrottle: true); }
                : null,
            centerText: rotary.IdleLabel);
    }

    private async Task DispatchPackRotaryStepAsync(ushort[] keys, string centerFeedback, bool bypassThrottle = false)
    {
        long now = Environment.TickCount64;
        int throttle = Math.Clamp(_glass.BrowserRotaryThrottleMs, 60, 500);
        if (!bypassThrottle && now - _lastBrowserRotaryTick < throttle) return;
        if (_browserStepBusy) return;
        if (Session is not { InputTarget: var target } || !target.IsKnown) return;

        _lastBrowserRotaryTick = now;
        _browserStepBusy = true;
        _suppressOutsideDismissal = true;
        try
        {
            RadialControl.UpdateLevelDialReading(_browserRotaryLastPercent, centerText: centerFeedback);
            var keyboard = _serviceProvider.GetRequiredService<KeyboardInputService>();
            var result = keyboard.Send(target, keys, SessionToken);
            if (!result.Success)
                _serviceProvider.GetService<INotificationService>()?.ShowError(result.ErrorMessage ?? "Target window unavailable.");
            if (CanInteract)
                Activate();
        }
        finally
        {
            _suppressOutsideDismissal = false;
            _browserStepBusy = false;
        }
    }

    private Task ExecutePackActionAsync(AppContextPack pack, AppPackAction action)
    {
        if (action.IsDestructive)
        {
            var confirm = System.Windows.MessageBox.Show(
                $"Run '{action.Name}' in {pack.Name}?",
                "Confirm Action",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);
            if (confirm != System.Windows.MessageBoxResult.Yes)
                return Task.CompletedTask;
        }
        return SendTargetShortcutAsync(action.Keys);
    }
}
