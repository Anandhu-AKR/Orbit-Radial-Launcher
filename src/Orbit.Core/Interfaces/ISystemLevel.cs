namespace Orbit.Core.Interfaces;

public sealed record LevelDevice(string Id, string Name);
public sealed record LevelReading(double Percent, bool? Muted = null);

public interface ISystemLevel
{
    Task<IReadOnlyList<LevelDevice>> DiscoverAsync(CancellationToken token);
    Task<LevelReading> ReadAsync(string device, CancellationToken token);
    Task SetAsync(string device, double percent, CancellationToken token);
    Task ToggleMuteAsync(string device, CancellationToken token);
}
