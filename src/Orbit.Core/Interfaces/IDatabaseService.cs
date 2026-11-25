namespace Orbit.Core.Interfaces;

public interface IDatabaseService
{
    Task InitializeAsync();
    string GetConnectionString();
}
