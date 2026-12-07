using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.Context;
using Orbit.Actions.Packs;
using Orbit.Actions.Tools;
using Orbit.Core.Models;
using Xunit;

namespace Orbit.App.Tests;

public class AppContextPackTests
{
    [Theory]
    [InlineData("explorer", AppPackId.FileExplorer)]
    [InlineData("code", AppPackId.Developer)]
    [InlineData("devenv", AppPackId.Developer)]
    [InlineData("rider64", AppPackId.Developer)]
    [InlineData("windowsterminal", AppPackId.Terminal)]
    [InlineData("powershell", AppPackId.Terminal)]
    [InlineData("winword", AppPackId.Documents)]
    [InlineData("notepad", AppPackId.Documents)]
    [InlineData("excel", AppPackId.Spreadsheets)]
    [InlineData("powerpnt", AppPackId.Presentations)]
    [InlineData("sumatrapdf", AppPackId.PdfReader)]
    [InlineData("vlc", AppPackId.MediaPlayer)]
    [InlineData("photoshop", AppPackId.Creative)]
    [InlineData("krita", AppPackId.Creative)]
    [InlineData("blender", AppPackId.Blender)]
    [InlineData("ms-teams", AppPackId.Communication)]
    [InlineData("discord", AppPackId.Communication)]
    public void Detect_ResolvesAllSupportedAppPacks(string process, AppPackId expected)
    {
        var pack = AppContextCatalog.Detect(process);
        Assert.NotNull(pack);
        Assert.Equal(expected, pack!.PackId);
        Assert.Equal(7, pack.PrimaryActions.Count);
    }

    [Fact]
    public void PlainTextEditor_DoesNotReceiveRichTextFormatting()
    {
        var notepad = AppContextCatalog.Detect("notepad")!;
        var word = AppContextCatalog.Detect("winword")!;

        Assert.DoesNotContain(notepad.PrimaryActions.Concat(notepad.SecondaryActions), a => a.Id == "doc.bold");
        Assert.Contains(word.PrimaryActions, a => a.Id == "doc.bold");
    }

    [Fact]
    public void DesktopPack_HasPrimarySecondaryAndRotaryControls()
    {
        var desk = AppContextCatalog.GetDesktopPack();
        Assert.Equal(AppPackId.Desktop, desk.PackId);
        Assert.Equal(7, desk.PrimaryActions.Count);
        Assert.NotEmpty(desk.SecondaryActions);
        Assert.NotEmpty(desk.RotaryControls);
    }

    [Fact]
    public void EngineeringToolkit_ComputesExpectedResults()
    {
        Assert.Equal(10.0, EngineeringToolkit.OhmsLawVoltage(2.0, 5.0));
        Assert.Equal(2.0, EngineeringToolkit.OhmsLawCurrent(10.0, 5.0));
        Assert.Equal(20.0, EngineeringToolkit.ElectricalPower(10.0, 2.0));
        Assert.Equal(50.0, EngineeringToolkit.ParallelResistance(100.0, 100.0));
        Assert.Equal(2.5, EngineeringToolkit.VoltageDivider(5.0, 1000.0, 1000.0));
        Assert.Equal(0.001, EngineeringToolkit.RcTimeConstantSeconds(1000.0, 1e-6), 6);
        Assert.Equal(0.001, EngineeringToolkit.FrequencyToPeriodSeconds(1000.0), 6);

        Assert.True(EngineeringToolkit.TryFormatNumberBases("42", out var decFmt));
        Assert.Contains("HEX: 0x2A", decFmt);
        Assert.Contains("BIN: 101010", decFmt);

        Assert.True(EngineeringToolkit.TryFormatNumberBases("0xFF", out var hexFmt));
        Assert.Contains("DEC: 255", hexFmt);

        Assert.True(EngineeringToolkit.TryFormatNumberBases("0b1010", out var binFmt));
        Assert.Contains("DEC: 10", binFmt);

        Assert.Equal(0xCBF43926u, EngineeringToolkit.ComputeCrc32("123456789"u8));
    }

    [Fact]
    public void ContextActionRegistry_ExposesSmartTextAndFileTools()
    {
        var registry = new ContextActionRegistry(NullLogger<ContextActionRegistry>.Instance);

        var hexSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "0x2A" };
        Assert.Contains(registry.GetCompatibleActions(hexSnap), a => a.Id == "ctx.text.base_convert");

        var urlSnap = new ContextSnapshot { PrimaryContextType = ContextType.TextSelection, SelectedText = "hello%20world" };
        Assert.Contains(registry.GetCompatibleActions(urlSnap), a => a.Id == "ctx.text.url_decode");

        var txtSnap = new ContextSnapshot { PrimaryContextType = ContextType.FileSelection, SelectedFilePaths = ["nonexistent.txt"] };
        Assert.DoesNotContain(registry.GetCompatibleActions(txtSnap), a => a.Id == "ctx.file.zip_extract");
    }
}
