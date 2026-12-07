namespace Orbit.Core.Models;

public enum RadialPresentationMode
{
    StandardActionRing = 0,
    NavigationPad,
    PrecisionDial,
    CarouselDial,
    DualLayerRing,
    ArcController,
    IntelligentContextRing
}

public sealed record RadialPresentationDescriptor(
    RadialPresentationMode Mode,
    string Title,
    string Badge,
    bool SupportsWheelNavigation = false,
    bool SupportsLivePreview = false,
    string? CenterActionHint = null);
