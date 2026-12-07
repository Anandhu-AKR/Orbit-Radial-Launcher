using System.Windows;
using Orbit.Actions.Packs;
using Orbit.Core.Models;
using Orbit.Radial.Controls;
using Xunit;

namespace Orbit.App.Tests;

public class OrbitMorphTests
{
    [Theory]
    [InlineData("chrome", RadialPresentationMode.DualLayerRing)]
    [InlineData("firefox", RadialPresentationMode.DualLayerRing)]
    [InlineData("explorer", RadialPresentationMode.IntelligentContextRing)]
    [InlineData("code", RadialPresentationMode.DualLayerRing)]
    [InlineData("windowsterminal", RadialPresentationMode.NavigationPad)]
    [InlineData("winword", RadialPresentationMode.DualLayerRing)]
    [InlineData("excel", RadialPresentationMode.NavigationPad)]
    [InlineData("sumatrapdf", RadialPresentationMode.NavigationPad)]
    [InlineData("vlc", RadialPresentationMode.ArcController)]
    [InlineData("photoshop", RadialPresentationMode.PrecisionDial)]
    [InlineData("unknown_app", RadialPresentationMode.StandardActionRing)]
    public void PresentationResolver_SelectsExpectedMode(string process, RadialPresentationMode expected)
    {
        var desc = PresentationResolver.ResolveForProcess(process);
        Assert.Equal(expected, desc.Mode);
    }

    [Fact]
    public void PresentationResolver_RespectsClassicAndOverrides()
    {
        var classic = new GlassPreferences { UseClassicRadial = true };
        Assert.Equal(RadialPresentationMode.StandardActionRing,
            PresentationResolver.ResolveForProcess("chrome", classic).Mode);

        var custom = new GlassPreferences
        {
            PresentationOverrides = new Dictionary<string, RadialPresentationMode>
            {
                ["chrome"] = RadialPresentationMode.NavigationPad
            }
        };
        Assert.Equal(RadialPresentationMode.NavigationPad,
            PresentationResolver.ResolveForProcess("chrome", custom).Mode);
    }

    [Fact]
    public Task NavigationPad_AlignsSectorZeroNorthAndHitsCardinally() => RadialLifecycleTests.OnStaAsync(() =>
    {
        var control = new RadialMenuControl();
        control.SetPresentationMode(RadialPresentationMode.NavigationPad);
        var menu = new RadialMenu { Name = "Nav", SectorCount = 4 };
        for (int i = 0; i < 4; i++)
            menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = $"S{i}", ActionId = $"a{i}", IsEnabled = true });

        control.SetMenu(menu);
        control.Measure(new Size(400, 400));
        control.Arrange(new Rect(0, 0, 400, 400));

        // North (200, 100) -> sector 0, East (300, 200) -> sector 1, South (200, 300) -> sector 2, West (100, 200) -> sector 3
        Assert.Equal(0, control.Hit(new Point(200, 100)));
        Assert.Equal(1, control.Hit(new Point(300, 200)));
        Assert.Equal(2, control.Hit(new Point(200, 300)));
        Assert.Equal(3, control.Hit(new Point(100, 200)));
        return Task.CompletedTask;
    });

    [Fact]
    public Task DualLayerRing_HasNeutralGapBetweenInnerAndOuterLayers() => RadialLifecycleTests.OnStaAsync(() =>
    {
        var control = new RadialMenuControl();
        control.SetPresentationMode(RadialPresentationMode.DualLayerRing);
        var menu = new RadialMenu { Name = "Dual", SectorCount = 6 };
        for (int i = 0; i < 6; i++)
            menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = $"I{i}", ActionId = $"i{i}", IsEnabled = true });

        var outer = Enumerable.Range(0, 8)
            .Select(i => new RadialSector { Index = i, Label = $"O{i}", ActionId = $"o{i}", IsEnabled = true })
            .ToList();

        control.SetMenu(menu, outerSectors: outer);
        control.Measure(new Size(400, 400));
        control.Arrange(new Rect(0, 0, 400, 400));

        // Inner boundary is 115, Outer start is 127 -> radius 121 (y = 200 - 121 = 79) must be neutral (-1)
        Assert.Equal(-1, control.Hit(new Point(200, 79)));
        // Radius 90 at 30 deg (center of sector 0) hits inner ring; radius 160 at 0 deg (center of outer sector 0) hits outer ring
        Assert.InRange(control.Hit(new Point(245, 122)), 0, 5);
        Assert.InRange(control.Hit(new Point(200, 40)), 6, 13);
        return Task.CompletedTask;
    });

    [Fact]
    public Task ArcController_RendersRelativeAndAbsoluteWithoutError() => RadialLifecycleTests.OnStaAsync(() =>
    {
        var control = new RadialMenuControl();
        control.SetPresentationMode(RadialPresentationMode.ArcController);
        var menu = new RadialMenu { Name = "Media", SectorCount = 6 };
        for (int i = 0; i < 6; i++)
            menu.Sectors.Add(new RadialSector { MenuId = menu.Id, Index = i, Label = $"M{i}", ActionId = $"m{i}", IsEnabled = true });

        control.SetMenu(menu);
        control.SetArcProgress(null);
        control.SetArcProgress(0.65);
        Assert.Equal(RadialPresentationMode.ArcController, control.PresentationMode);
        return Task.CompletedTask;
    });
}
