using System.Collections.Generic;
using Orbit.Actions.Implementations;
using Orbit.Core.Models;
using Xunit;

namespace Orbit.Core.Tests;

public class RadialFeatureExpansionTests
{
    [Theory]
    [InlineData("Ctrl+C", new ushort[] { 0x11, 0x43 })]
    [InlineData("Ctrl+Alt+Space", new ushort[] { 0x11, 0x12, 0x20 })]
    [InlineData("Shift+Alt+F", new ushort[] { 0x10, 0x12, 0x46 })]
    [InlineData("Ctrl+Shift+P", new ushort[] { 0x11, 0x10, 0x50 })]
    [InlineData("F12", new ushort[] { 0x7B })]
    [InlineData("Win+G", new ushort[] { 0x5B, 0x47 })]
    public void SendKeyboardShortcut_ParseShortcut_MapsCorrectVirtualKeys(string shortcut, ushort[] expected)
    {
        var keys = SendKeyboardShortcutExecutor.ParseShortcut(shortcut);
        Assert.Equal(expected.Length, keys.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], keys[i]);
        }
    }

    [Fact]
    public void RadialMenu_SubMenu_Properties_CalculateCorrectly()
    {
        var rootMenu = new RadialMenu
        {
            Name = "Root Menu",
            ParentMenuId = null
        };
        Assert.False(rootMenu.IsSubMenu);

        var subMenu = new RadialMenu
        {
            Name = "Development SubMenu",
            ParentMenuId = rootMenu.Id
        };
        Assert.True(subMenu.IsSubMenu);
        Assert.Equal(rootMenu.Id, subMenu.ParentMenuId);
    }

    [Fact]
    public void Bookmark_DefaultValues_AreConsistent()
    {
        var bookmark = new Bookmark
        {
            Title = "GitHub",
            Url = "https://github.com"
        };

        Assert.False(string.IsNullOrEmpty(bookmark.Id));
        Assert.Equal("https://github.com", bookmark.Url);
        Assert.False(bookmark.IsFavorite);
        Assert.Equal(0, bookmark.ClickCount);
    }

    [Fact]
    public void FileFavorite_Exists_ValidatesFileSystemCorrectly()
    {
        var validFolder = new FileFavorite
        {
            Path = System.AppDomain.CurrentDomain.BaseDirectory,
            IsFolder = true
        };
        Assert.True(validFolder.Exists);

        var nonExistent = new FileFavorite
        {
            Path = @"C:\NonExistentDirectory_123456789_Orbit",
            IsFolder = true
        };
        Assert.False(nonExistent.Exists);
    }

    [Fact]
    public void ApplicationRule_Defaults_And_Priority_Set()
    {
        var rule = new ApplicationRule
        {
            ApplicationName = "VS Code",
            ProcessName = "Code",
            Priority = 200
        };

        Assert.True(rule.IsEnabled);
        Assert.Equal(200, rule.Priority);
        Assert.Equal("Code", rule.ProcessName);
    }
}
