using Orbit.Core.Models;
using Xunit;

namespace Orbit.Core.Tests;

public class ModelTests
{
    [Fact]
    public void HotkeyBinding_DisplayString_FormatsCorrectly()
    {
        var binding = new HotkeyBinding
        {
            Modifiers = ModifierKeys.Control | ModifierKeys.Alt,
            VirtualKeyCode = 0x20 // Space
        };

        Assert.Equal("Ctrl + Alt + Space", binding.DisplayString);
    }

    [Fact]
    public void HotkeyBinding_KeyName_TranslatesLetterKeys()
    {
        var binding = new HotkeyBinding
        {
            Modifiers = ModifierKeys.Control,
            VirtualKeyCode = 0x43 // 'C'
        };

        Assert.Equal("C", binding.KeyName);
        Assert.Equal("Ctrl + C", binding.DisplayString);
    }

    [Fact]
    public void Snippet_DefaultProperties_AreInitialized()
    {
        var snippet = new Snippet { Title = "Test" };
        Assert.False(string.IsNullOrEmpty(snippet.Id));
        Assert.Equal(InsertionMode.PasteToApplication, snippet.InsertionMode);
        Assert.False(snippet.IsProtected);
    }
}
