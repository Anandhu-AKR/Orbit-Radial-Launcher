using Orbit.Actions.Context;
using Orbit.Core.Models;

namespace Orbit.App.Views;

internal sealed record ContextDialLayout(
    RadialMenu Menu,
    IReadOnlyList<ContextActionDescriptor?> Actions,
    IReadOnlyList<ContextActionDescriptor>? OuterActions = null)
{
    internal static ContextDialLayout? Create(ContextSnapshot snapshot, ContextActionRegistry registry, GlassPreferences glass)
    {
        var available = registry.GetCompatibleActions(snapshot).ToDictionary(action => action.Id, StringComparer.Ordinal);
        if (available.Count == 0) return null;

        var hidden = (glass.HiddenContextActions ?? []).ToHashSet(StringComparer.Ordinal);
        ContextActionDescriptor?[] actions;
        IReadOnlyList<ContextActionDescriptor>? outerActions = null;
        if (glass.ContextSectorLayouts?.TryGetValue(snapshot.PrimaryContextType, out var saved) == true &&
            saved is { Length: 4 or 6 or 8 or 10 or 12 })
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            actions = saved.Select(id => id != null && !hidden.Contains(id) && seen.Add(id)
                ? available.GetValueOrDefault(id) : null).ToArray();
        }
        else
        {
            var ordered = ContextActionRegistry.OrderActions(available.Values.Where(action => !hidden.Contains(action.Id)),
                glass.ContextActionOrder ?? []);
            if (ordered.Count > 6)
            {
                actions = new ContextActionDescriptor?[6];
                for (var i = 0; i < 6; i++) actions[i] = ordered[i];
                outerActions = ordered.Skip(6).Take(8).ToArray();
            }
            else
            {
                var count = Math.Clamp((ordered.Count + 1) / 2 * 2, 4, 12);
                actions = new ContextActionDescriptor?[count];
                for (var i = 0; i < Math.Min(ordered.Count, count); i++) actions[i] = ordered[i];
            }
        }

        if (glass.LockMenus && actions.All(action => action == null)) return null;
        var menu = new RadialMenu { Name = $"{snapshot.PrimaryContextType} Actions", SectorCount = actions.Length };
        for (var i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            menu.Sectors.Add(new RadialSector
            {
                MenuId = menu.Id,
                Index = i,
                ActionId = action?.Id,
                Label = action?.Name ?? (glass.LockMenus ? "" : "Add action"),
                IconGlyph = action?.IconGlyph ?? "\uE710",
                Color = action?.Color ?? "#475569",
                IsEnabled = action != null
            });
        }
        return new ContextDialLayout(menu, actions, outerActions);
    }

    internal static bool Assign(ContextSnapshot snapshot, ContextActionRegistry registry, GlassPreferences glass,
        IReadOnlyList<ContextActionDescriptor?> displayed, int index, string? actionId)
    {
        var category = snapshot.PrimaryContextType;
        if (index < 0 || index >= displayed.Count ||
            (actionId != null && !registry.GetCompatibleActions(snapshot).Any(action => action.Id == actionId)))
            return false;

        var categoryIds = registry.GetConfigurableActions().Where(action => action.SupportedContext == category)
            .Select(action => action.Id).ToArray();
        var validIds = categoryIds.ToHashSet(StringComparer.Ordinal);
        var slots = glass.ContextSectorLayouts?.TryGetValue(category, out var saved) == true &&
            saved?.Length == displayed.Count ? saved.Select(id => id != null && validIds.Contains(id) ? id : null).ToArray() :
            displayed.Select(action => action?.Id).ToArray();
        if (actionId != null)
        {
            var previous = Array.IndexOf(slots, actionId);
            if (previous >= 0 && previous != index) slots[previous] = slots[index];
        }
        slots[index] = actionId;
        var shown = slots.OfType<string>().ToHashSet(StringComparer.Ordinal);
        SaveCategory(glass, category, categoryIds, slots.OfType<string>().Concat(categoryIds).Distinct(), shown, slots);
        return true;
    }

    internal static void SaveCategory(GlassPreferences glass, ContextType category, string[] categoryIds,
        IEnumerable<string> order, IReadOnlySet<string> shown, string?[]? slots = null)
    {
        var ids = categoryIds.ToHashSet(StringComparer.Ordinal);
        glass.HiddenContextActions = (glass.HiddenContextActions ?? []).Where(id => !ids.Contains(id))
            .Concat(categoryIds.Where(id => !shown.Contains(id))).ToArray();
        glass.ContextActionOrder = (glass.ContextActionOrder ?? []).Where(id => !ids.Contains(id))
            .Concat(order).ToArray();
        glass.ContextSectorLayouts ??= [];
        if (slots == null)
            glass.ContextSectorLayouts.Remove(category);
        else
            glass.ContextSectorLayouts[category] = slots;
    }
}
