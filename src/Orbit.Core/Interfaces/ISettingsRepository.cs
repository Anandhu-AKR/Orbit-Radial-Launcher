using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface ISettingsRepository
{
    Task<UserSettings> GetAsync();
    Task SaveAsync(UserSettings settings);
}
