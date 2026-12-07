using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orbit.Actions.Browser;
using Orbit.Actions.Packs;
using Orbit.Core.Models;
using Orbit.Radial.Controls;
using Xunit;
using Xunit.Abstractions;

namespace Orbit.App.Tests;

public class Phase35ValidationTests(ITestOutputHelper output)
{
    private static readonly string ScreenshotDir =
        @"C:\Users\ASUS\.gemini\antigravity\brain\6efae8ff-854c-41a8-8de4-76224c236c6b\scratch\morph_screenshots";

    [Fact]
    public Task CaptureRuntimePresentationScreenshots() => RadialLifecycleTests.OnStaAsync(() =>
    {
        Directory.CreateDirectory(ScreenshotDir);

        void SaveControl(RadialMenuControl ctrl, string fileName)
        {
            ctrl.Measure(new Size(400, 400));
            ctrl.Arrange(new Rect(0, 0, 400, 400));
            ctrl.UpdateLayout();
            var rtb = new RenderTargetBitmap(400, 400, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(ctrl);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(ScreenshotDir, fileName));
            encoder.Save(fs);
        }

        // 1. StandardActionRing
        var stdCtrl = new RadialMenuControl();
        stdCtrl.SetPresentationMode(RadialPresentationMode.StandardActionRing);
        var stdMenu = new RadialMenu { Name = "Orbit", SectorCount = 6 };
        string[] stdLabels = ["Apps", "Quick Text", "Media", "Clipboard", "Capture", "Settings"];
        string[] stdGlyphs = ["\uE71D", "\uE8C8", "\uE8D6", "\uE77F", "\uE722", "\uE713"];
        for (int i = 0; i < 6; i++)
            stdMenu.Sectors.Add(new RadialSector { MenuId = stdMenu.Id, Index = i, Label = stdLabels[i], IconGlyph = stdGlyphs[i], ActionId = $"s{i}", IsEnabled = true });
        stdCtrl.SetContextInfo("Orbit", "STANDARD", "Click a sector");
        stdCtrl.SetMenu(stdMenu);
        SaveControl(stdCtrl, "01_StandardActionRing.png");

        // 2. NavigationPad
        var navCtrl = new RadialMenuControl();
        navCtrl.SetPresentationMode(RadialPresentationMode.NavigationPad);
        var navMenu = new RadialMenu { Name = "Terminal", SectorCount = 4 };
        string[] navLabels = ["New Tab", "Next Tab", "Split", "Prev Tab"];
        string[] navGlyphs = ["\uE710", "\uE72A", "\uE8A0", "\uE72B"];
        for (int i = 0; i < 4; i++)
            navMenu.Sectors.Add(new RadialSector { MenuId = navMenu.Id, Index = i, Label = navLabels[i], IconGlyph = navGlyphs[i], ActionId = $"n{i}", IsEnabled = true });
        navCtrl.SetContextInfo("Terminal", "NAV PAD", "Directional controls");
        navCtrl.SetMenu(navMenu);
        SaveControl(navCtrl, "02_NavigationPad.png");

        // 3. DualLayerRing (Browser)
        var dualCtrl = new RadialMenuControl();
        dualCtrl.SetPresentationMode(RadialPresentationMode.DualLayerRing);
        var chrome = BrowserCatalog.Detect("chrome")!;
        var dualMenu = new RadialMenu { Name = chrome.DisplayName, SectorCount = 8 };
        for (int i = 0; i < BrowserCatalog.DefaultPrimaryRingIds.Length; i++)
        {
            var def = BrowserCatalog.FindById(BrowserCatalog.DefaultPrimaryRingIds[i])!;
            dualMenu.Sectors.Add(new RadialSector { MenuId = dualMenu.Id, Index = i, Label = def.ShortLabel, IconGlyph = def.IconGlyph, ActionId = def.Id, IsEnabled = true });
        }
        dualMenu.Sectors.Add(new RadialSector { MenuId = dualMenu.Id, Index = 7, Label = "More", IconGlyph = "\uE712", ActionId = "more", IsEnabled = true });
        var outer = new[] { "Tab Wheel", "Zoom Dial", "Forward", "Address", "Find", "Downloads", "History", "DevTools" }
            .Select((lbl, idx) => new RadialSector { Index = idx, Label = lbl, IconGlyph = "\uE774", ActionId = $"o{idx}", IsEnabled = true }).ToList();
        dualCtrl.SetContextInfo("Google Chrome", "BROWSER", "DualLayerRing");
        dualCtrl.SetMenu(dualMenu, outerSectors: outer);
        SaveControl(dualCtrl, "03_DualLayerRing.png");

        // 4. PrecisionDial
        var precCtrl = new RadialMenuControl();
        precCtrl.SetPresentationMode(RadialPresentationMode.PrecisionDial);
        precCtrl.ShowLevelDial("Browser Zoom", "CHROME", 65, isBrightness: false, step: 5, _ => { }, null, null, "Zoom +");
        SaveControl(precCtrl, "04_PrecisionDial.png");

        // 5. CarouselDial
        var carCtrl = new RadialMenuControl();
        carCtrl.SetPresentationMode(RadialPresentationMode.CarouselDial);
        carCtrl.ShowLevelDial("SQL Query Snippet", "Prev ‹ › Next", 35, isBrightness: false, step: 8, _ => { }, null, null, "3/12");
        SaveControl(carCtrl, "05_CarouselDial.png");

        // 6. ArcController (Relative & Absolute)
        var arcCtrl = new RadialMenuControl();
        arcCtrl.SetPresentationMode(RadialPresentationMode.ArcController);
        var arcMenu = new RadialMenu { Name = "VLC Media Player", SectorCount = 6 };
        string[] arcLabels = ["Play/Pause", "Prev", "Next", "Rewind", "Forward", "Mute"];
        string[] arcGlyphs = ["\uE768", "\uE892", "\uE893", "\uE892", "\uE893", "\uE74F"];
        for (int i = 0; i < 6; i++)
            arcMenu.Sectors.Add(new RadialSector { MenuId = arcMenu.Id, Index = i, Label = arcLabels[i], IconGlyph = arcGlyphs[i], ActionId = $"m{i}", IsEnabled = true });
        arcCtrl.SetContextInfo("VLC Media Player", "MEDIA", "ArcController (Relative)");
        arcCtrl.SetArcProgress(null);
        arcCtrl.SetMenu(arcMenu);
        SaveControl(arcCtrl, "06_ArcController_Relative.png");

        arcCtrl.SetArcProgress(0.62);
        SaveControl(arcCtrl, "07_ArcController_Absolute.png");

        return Task.CompletedTask;
    });

    [Fact]
    public Task StressTest500Cycles_CompletesFastWithoutLeaks() => RadialLifecycleTests.OnStaAsync(() =>
    {
        var ctrl = new RadialMenuControl();
        var menu = new RadialMenu { Name = "Stress", SectorCount = 8 };
        for (int i = 0; i < 8; i++)
            menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = $"Item {i}", ActionId = $"a{i}", IsEnabled = true });

        var modes = new[]
        {
            RadialPresentationMode.StandardActionRing,
            RadialPresentationMode.NavigationPad,
            RadialPresentationMode.DualLayerRing,
            RadialPresentationMode.ArcController,
            RadialPresentationMode.IntelligentContextRing
        };

        var sw = Stopwatch.StartNew();
        long memBefore = GC.GetTotalMemory(true);
        for (int i = 0; i < 500; i++)
        {
            ctrl.SetPresentationMode(modes[i % modes.Length]);
            ctrl.SetMenu(menu);
            if (i % 5 == 0)
            {
                ctrl.SetPresentationMode(RadialPresentationMode.PrecisionDial);
                ctrl.ShowLevelDial("Zoom", "TEST", 50, false, 5, _ => { }, null, null, "Zoom");
                ctrl.HideLevelDial(invokeExit: false);
            }
        }
        sw.Stop();
        long memAfter = GC.GetTotalMemory(true);
        double deltaMb = (memAfter - memBefore) / (1024.0 * 1024.0);
        output.WriteLine($"500 cycles completed in {sw.ElapsedMilliseconds} ms (avg {sw.ElapsedMilliseconds / 500.0:F2} ms/cycle), managed delta: {deltaMb:F2} MB");
        Assert.True(sw.ElapsedMilliseconds < 15000, $"500 cycles took too long: {sw.ElapsedMilliseconds} ms");
        Assert.True(deltaMb < 25.0, $"Unexpected managed memory growth: {deltaMb:F2} MB");
        return Task.CompletedTask;
    });
}
