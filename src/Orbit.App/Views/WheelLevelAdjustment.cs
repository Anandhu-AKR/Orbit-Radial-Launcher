namespace Orbit.App.Views;

internal sealed class WheelLevelAdjustment
{
    // Windows reports 120 units per wheel notch. Precision devices can send fractions of a notch.
    private const int DeltaPerNotch = 120;
    private long _remainder;

    internal int Add(int delta)
    {
        var total = _remainder + delta;
        _remainder = total % DeltaPerNotch;
        return (int)(total / DeltaPerNotch);
    }

    internal void Reset() => _remainder = 0;
}
