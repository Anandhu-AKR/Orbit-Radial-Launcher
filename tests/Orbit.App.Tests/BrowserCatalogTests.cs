using Orbit.Actions.Browser;
using Xunit;

namespace Orbit.App.Tests;

public class BrowserCatalogTests
{
    [Theory]
    [InlineData("chrome", BrowserFamily.Chromium, "Google Chrome")]
    [InlineData("msedge.exe", BrowserFamily.Chromium, "Microsoft Edge")]
    [InlineData("brave", BrowserFamily.Chromium, "Brave")]
    [InlineData("vivaldi", BrowserFamily.Chromium, "Vivaldi")]
    [InlineData("opera", BrowserFamily.Chromium, "Opera")]
    [InlineData("opera_gx", BrowserFamily.Chromium, "Opera GX")]
    [InlineData("chromium", BrowserFamily.Chromium, "Chromium")]
    [InlineData("firefox", BrowserFamily.Firefox, "Mozilla Firefox")]
    public void Detect_RecognizesSupportedBrowsers(string processName, BrowserFamily expectedFamily, string expectedName)
    {
        var profile = BrowserCatalog.Detect(processName);
        Assert.NotNull(profile);
        Assert.Equal(expectedFamily, profile!.Family);
        Assert.Equal(expectedName, profile.DisplayName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("notepad")]
    [InlineData("code")]
    [InlineData("explorer")]
    public void Detect_ReturnsNullForNonBrowsers(string? processName)
    {
        Assert.Null(BrowserCatalog.Detect(processName));
    }

    [Fact]
    public void ResolveShortcut_HandlesChromiumVsFirefoxDifferences()
    {
        var chrome = BrowserCatalog.Detect("chrome")!;
        var firefox = BrowserCatalog.Detect("firefox")!;

        // Private window: Ctrl+Shift+N (0x4E) on Chromium vs Ctrl+Shift+P (0x50) on Firefox
        var chromePrivate = BrowserCatalog.ResolveShortcut("browser.window.private", chrome);
        var firefoxPrivate = BrowserCatalog.ResolveShortcut("browser.window.private", firefox);
        Assert.Equal(new ushort[] { 0x11, 0x10, 0x4E }, chromePrivate);
        Assert.Equal(new ushort[] { 0x11, 0x10, 0x50 }, firefoxPrivate);

        // Tab search: supported on Chromium, unsupported on Firefox
        Assert.NotNull(BrowserCatalog.ResolveShortcut("browser.tab.search", chrome));
        Assert.Null(BrowserCatalog.ResolveShortcut("browser.tab.search", firefox));
    }

    [Fact]
    public void DefaultPrimaryRingAndCategories_AreComplete()
    {
        Assert.Equal(7, BrowserCatalog.DefaultPrimaryRingIds.Length);
        var chrome = BrowserCatalog.Detect("chrome")!;
        foreach (var id in BrowserCatalog.DefaultPrimaryRingIds)
        {
            Assert.NotNull(BrowserCatalog.FindById(id));
            Assert.NotNull(BrowserCatalog.ResolveShortcut(id, chrome));
        }

        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.TabManagement, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.Navigation, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.PageControls, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.Zoom, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.Utilities, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.Developer, chrome));
        Assert.NotEmpty(BrowserCatalog.GetByCategory(BrowserCategory.WindowPrivacy, chrome));
    }
}
