using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public sealed class StarterMenuService(IDatabaseService database)
{
    public async Task<string> CreateAsync(string profileId, bool initial, bool glass = false)
    {
        var menu = new RadialMenu
        {
            Id = initial ? "orbit-starter-menu" : Guid.NewGuid().ToString(),
            Name = initial ? "Main Menu" : "Restored starter menu",
            ProfileId = profileId, SectorCount = 8, IsDefault = true
        };
        (string Key, string Name, ActionType Type, string Target, string Icon)[] definitions =
        [
            ("notepad", "Notepad", ActionType.LaunchApplication, "notepad.exe", "\uE70B"),
            ("explorer", "File Explorer", ActionType.OpenFileExplorer, "", "\uE838"),
            ("calculator", "Calculator", ActionType.LaunchApplication, "calc.exe", "\uE8EF"),
            ("settings", "Windows Settings", ActionType.OpenSettings, "", "\uE713"),
            ("desktop", "Show desktop", ActionType.ShowDesktop, "", "\uE8FC"),
            ("switcher", "App Switcher", ActionType.OpenAppSwitcher, "", "\uE8A7"),
            ("quicktext", "Quick Text", ActionType.OpenQuickTextPicker, "", "\uE8C8"),
            ("help", "Menu help", ActionType.ShowNotification,
                "Open Radial Menu in Orbit to change your starter actions.", "\uE897")
        ];

        await using var connection = new SqliteConnection(database.GetConnectionString());
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        if (initial)
        {
            await using var existing = new SqliteCommand("""
                SELECT Id FROM RadialMenus WHERE ProfileId = @Profile
                ORDER BY IsDefault DESC, ParentMenuId IS NULL DESC, Name, Id LIMIT 1
                """,
                connection, transaction);
            existing.Parameters.AddWithValue("@Profile", profileId);
            if (await existing.ExecuteScalarAsync() is string existingId) return existingId;
        }

        if (glass)
        {
            await AddMenuAsync("applications", "Applications", "\uE71D",
                [("All Apps", ActionType.OpenApplications, "", "\uE71D"),
                 ("Running windows", ActionType.OpenAppSwitcher, "", "\uE8A7"),
                 ("Notepad", ActionType.LaunchApplication, "notepad.exe", "\uE70B"),
                 ("Calculator", ActionType.LaunchApplication, "calc.exe", "\uE8EF"),
                 ("File Explorer", ActionType.OpenFileExplorer, "", "\uE838"),
                 ("Terminal", ActionType.LaunchTerminal, "", "\uE756")]);
            await AddActionAsync(menu, "Volume", ActionType.OpenVolume, "", "\uE767");
            await AddActionAsync(menu, "Brightness", ActionType.OpenBrightness, "", "\uE706");
            await AddActionAsync(menu, "Quick Text", ActionType.OpenQuickTextPicker, "", "\uE8C8");
            await AddMenuAsync("windows", "Windows", "\uE737",
                [("App Switcher", ActionType.OpenAppSwitcher, "", "\uE8A7"),
                 ("Minimize", ActionType.MinimizeWindow, "", "\uE921"),
                 ("Maximize", ActionType.MaximizeWindow, "", "\uE922"),
                 ("Restore", ActionType.RestoreWindow, "", "\uE923")]);
            await AddMenuAsync("media", "Media", "\uE768",
                [("Volume", ActionType.OpenVolume, "", "\uE767"),
                 ("Mute / unmute", ActionType.VolumeMute, "", "\uE74F"),
                 ("Volume up", ActionType.VolumeUp, "", "\uE710"),
                 ("Volume down", ActionType.VolumeDown, "", "\uE738"),
                 ("Microphone", ActionType.OpenMicrophone, "", "\uE720"),
                 ("Windows settings", ActionType.OpenSettings, "", "\uE713")]);
            await AddMenuAsync("tools", "Tools", "\uE90F",
                [("File Explorer", ActionType.OpenFileExplorer, "", "\uE838"),
                 ("Terminal", ActionType.LaunchTerminal, "", "\uE756"),
                 ("Task Manager", ActionType.OpenTaskManager, "", "\uE9D5"),
                 ("Show desktop", ActionType.ShowDesktop, "", "\uE8FC")]);
            await AddActionAsync(menu, "Settings", ActionType.OpenOrbitSettings, "", "\uE713");
        }
        else foreach (var definition in definitions)
        {
            var action = new OrbitAction
            {
                Id = initial ? $"orbit-starter-{definition.Key}" : Guid.NewGuid().ToString(),
                Name = definition.Name, Type = definition.Type, Target = definition.Target, IconGlyph = definition.Icon,
                ProfileId = profileId, CategoryName = ActionConfiguration.Category(definition.Type)
            };
            await ActionRepository.InsertAsync(connection, transaction, action);
            menu.Sectors.Add(new RadialSector
            {
                Id = initial ? $"orbit-starter-sector-{definition.Key}" : Guid.NewGuid().ToString(),
                MenuId = menu.Id, Index = menu.Sectors.Count, Label = action.Name,
                ActionId = action.Id, IconGlyph = action.IconGlyph
            });
        }
        await RadialMenuRepository.InsertAsync(connection, transaction, menu);
        await transaction.CommitAsync();
        return menu.Id;

        async Task AddMenuAsync(string key, string name, string icon,
            (string Name, ActionType Type, string Target, string Icon)[] entries)
        {
            var child = new RadialMenu
            {
                Id = initial ? $"orbit-glass-{key}" : Guid.NewGuid().ToString(), Name = name,
                ProfileId = profileId, ParentMenuId = menu.Id, IsDefault = false, SectorCount = entries.Length
            };
            foreach (var entry in entries) await AddActionAsync(child, entry.Name, entry.Type, entry.Target, entry.Icon);
            await RadialMenuRepository.InsertAsync(connection, transaction, child);
            menu.Sectors.Add(new()
            {
                Id = initial ? $"orbit-glass-sector-{key}" : Guid.NewGuid().ToString(),
                Index = menu.Sectors.Count, MenuId = menu.Id, SubMenuId = child.Id, Label = name, IconGlyph = icon
            });
        }

        async Task AddActionAsync(RadialMenu targetMenu, string name, ActionType type, string target, string glyph)
        {
            var key = $"{targetMenu.Id}-{targetMenu.Sectors.Count}";
            var action = new OrbitAction
            {
                Id = initial ? $"{key}-action" : Guid.NewGuid().ToString(), Name = name, Target = target, Type = type,
                IconGlyph = glyph, ProfileId = profileId, CategoryName = ActionConfiguration.Category(type)
            };
            await ActionRepository.InsertAsync(connection, transaction, action);
            targetMenu.Sectors.Add(new()
            {
                Id = initial ? $"{key}-sector" : Guid.NewGuid().ToString(), MenuId = targetMenu.Id,
                Index = targetMenu.Sectors.Count, ActionId = action.Id, Label = name, IconGlyph = glyph
            });
        }
    }
}
