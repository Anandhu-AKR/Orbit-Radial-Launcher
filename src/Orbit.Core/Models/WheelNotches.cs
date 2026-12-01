namespace Orbit.Core.Models;

public sealed class WheelNotches
{
    // Windows reports 120 units per wheel notch. Precision devices can send fractions of a notch.
    private const int DeltaPerNotch = 120;
    private long _remainder;

    public int Add(int delta)
    {
        var total = _remainder + delta;
        _remainder = total % DeltaPerNotch;
        return (int)(total / DeltaPerNotch);
    }

    public void Reset() => _remainder = 0;
}
