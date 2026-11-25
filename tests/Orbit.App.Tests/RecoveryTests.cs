using Microsoft.Extensions.Logging.Abstractions;
using Orbit.App.Views;
using Orbit.Core.Models;
using Orbit.Windows.Hotkeys;
using Xunit;

namespace Orbit.App.Tests;

public sealed class RecoveryTests
{
    [Fact]
    public void OverlayChordsRejectDuplicatesAndUnmodifiedKeys()
    {
        var settings = new UserSettings { RadialActivationKey = "F9" };
        Assert.Contains("modifier", AppHotkeys.Validate(settings));
        settings.RadialActivationKey = settings.QuickTextPickerKey;
        Assert.Contains("different", AppHotkeys.Validate(settings));
        settings.RadialActivationKey = "Ctrl+Alt+Shift+F9";
        Assert.Null(AppHotkeys.Validate(settings));
    }

    [Fact]
    public void ProfileScopedShortcutsAreEligibleOnlyInTheMatchingProfile()
    {
        var binding = new HotkeyBinding { ProfileId = "work", Scope = "Global" };
        Assert.True(AppHotkeys.IsInScope(binding, "work"));
        Assert.False(AppHotkeys.IsInScope(binding, "personal"));
        binding.IsEnabled = false;
        Assert.False(AppHotkeys.IsInScope(binding, "work"));
    }

    [Fact]
    public Task UpdatingATargetWithAnUnchangedChordReplacesTheActiveBinding() =>
        RadialLifecycleTests.OnSta(() =>
        {
            using var service = new HotkeyService(NullLogger<HotkeyService>.Instance);
            service.Initialize();
            var first = new HotkeyBinding
            {
                Id = "fixture", Modifiers = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift,
                VirtualKeyCode = 0x87, ActionId = "old"
            };
            Assert.True(service.Register(first));
            var replacement = new HotkeyBinding
            {
                Id = first.Id, Modifiers = first.Modifiers, VirtualKeyCode = first.VirtualKeyCode, SnippetId = "new"
            };
            Assert.True(service.Register(replacement));
            var registered = Assert.Single(service.GetRegisteredHotkeys());
            Assert.Equal("new", registered.SnippetId);
            Assert.Null(registered.ActionId);
        });
}
