using Orbit.Actions.Browser;
using Orbit.Core.Models;

namespace Orbit.Actions.Packs;

/// <summary>
/// Resolves the optimal Orbit Morph presentation mode for a given application,
/// context snapshot, and user preferences while preserving Classic mode fallback.
/// </summary>
public static class PresentationResolver
{
    public static RadialPresentationDescriptor ResolveForProcess(
        string? processName,
        GlassPreferences? preferences = null,
        ContextSnapshot? snapshot = null)
    {
        if (preferences?.UseClassicRadial == true)
        {
            return new RadialPresentationDescriptor(
                RadialPresentationMode.StandardActionRing,
                "Classic Ring",
                "CLASSIC");
        }

        var cleanProc = string.IsNullOrWhiteSpace(processName)
            ? string.Empty
            : Path.GetFileNameWithoutExtension(processName.Trim()).ToLowerInvariant();

        if (!string.IsNullOrEmpty(cleanProc) &&
            preferences?.PresentationOverrides?.TryGetValue(cleanProc, out var overrideMode) == true)
        {
            return new RadialPresentationDescriptor(overrideMode, cleanProc, "CUSTOM", SupportsWheelNavigation: true);
        }

        if (snapshot is { PrimaryContextType: not ContextType.None })
        {
            return snapshot.PrimaryContextType switch
            {
                ContextType.FileSelection or ContextType.Folder => new RadialPresentationDescriptor(
                    RadialPresentationMode.IntelligentContextRing, "File Context", "FILES", SupportsLivePreview: true),
                ContextType.TextSelection or ContextType.Url => new RadialPresentationDescriptor(
                    RadialPresentationMode.IntelligentContextRing, "Selection Context", "CONTEXT", SupportsLivePreview: true),
                _ => new RadialPresentationDescriptor(RadialPresentationMode.StandardActionRing, "Orbit", "RING")
            };
        }

        if (BrowserCatalog.Detect(cleanProc) is { } browser)
        {
            return new RadialPresentationDescriptor(
                RadialPresentationMode.DualLayerRing,
                browser.DisplayName,
                "BROWSER",
                SupportsWheelNavigation: true);
        }

        if (AppContextCatalog.Detect(cleanProc) is { } pack)
        {
            var mode = pack.PackId switch
            {
                AppPackId.FileExplorer => RadialPresentationMode.IntelligentContextRing,
                AppPackId.Developer or AppPackId.Documents or AppPackId.Blender => RadialPresentationMode.DualLayerRing,
                AppPackId.Terminal or AppPackId.Spreadsheets or AppPackId.PdfReader or AppPackId.Presentations => RadialPresentationMode.NavigationPad,
                AppPackId.MediaPlayer => RadialPresentationMode.ArcController,
                AppPackId.Creative => RadialPresentationMode.PrecisionDial,
                AppPackId.Desktop => RadialPresentationMode.NavigationPad,
                _ => RadialPresentationMode.StandardActionRing
            };
            return new RadialPresentationDescriptor(mode, pack.Name, pack.Badge, SupportsWheelNavigation: true);
        }

        return new RadialPresentationDescriptor(RadialPresentationMode.StandardActionRing, "Orbit", "LAUNCHER");
    }
}
