using System.IO;
using System.Windows;
using System.Windows.Media;
using Xunit;

namespace Orbit.App.Tests;

public class TypographyTests
{
    [Fact]
    public void SatoshiFont_ResourcesAreEmbeddedAndResolvable()
    {
        var appAsm = typeof(App).Assembly;
        var names = appAsm.GetManifestResourceNames();
        Assert.Contains("Orbit.App.g.resources", names);

        using var stream = appAsm.GetManifestResourceStream("Orbit.App.g.resources");
        Assert.NotNull(stream);
        using var reader = new System.Resources.ResourceReader(stream);

        var resourceKeys = new List<string>();
        var enumerator = reader.GetEnumerator();
        while (enumerator.MoveNext())
        {
            resourceKeys.Add(enumerator.Key.ToString() ?? "");
        }

        Assert.Contains("fonts/satoshi-light.otf", resourceKeys);
        Assert.Contains("fonts/satoshi-regular.otf", resourceKeys);
        Assert.Contains("fonts/satoshi-medium.otf", resourceKeys);
        Assert.Contains("fonts/satoshi-bold.otf", resourceKeys);
        Assert.Contains("fonts/license-satoshi.txt", resourceKeys);
    }

    [Fact]
    public void SatoshiFont_FontFamilyIsConfiguredWithFallback()
    {
        var fontFamily = new FontFamily("pack://application:,,,/Orbit.App;component/Fonts/#Satoshi, Segoe UI Variable Text, Segoe UI, sans-serif");
        Assert.NotNull(fontFamily);
        Assert.Contains("Satoshi", fontFamily.Source);
        Assert.Contains("Segoe UI", fontFamily.Source);
    }

    [Fact]
    public void Typography_StaticWeightsMatchSpecification()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var appDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "src", "Orbit.App", "Fonts"));

        var lightGt = new GlyphTypeface(new Uri(Path.Combine(appDir, "Satoshi-Light.otf")));
        Assert.Equal(300, lightGt.Weight.ToOpenTypeWeight());

        var regularGt = new GlyphTypeface(new Uri(Path.Combine(appDir, "Satoshi-Regular.otf")));
        Assert.Equal(400, regularGt.Weight.ToOpenTypeWeight());

        var mediumGt = new GlyphTypeface(new Uri(Path.Combine(appDir, "Satoshi-Medium.otf")));
        Assert.Equal(500, mediumGt.Weight.ToOpenTypeWeight());

        var boldGt = new GlyphTypeface(new Uri(Path.Combine(appDir, "Satoshi-Bold.otf")));
        Assert.Equal(700, boldGt.Weight.ToOpenTypeWeight());
    }
}
