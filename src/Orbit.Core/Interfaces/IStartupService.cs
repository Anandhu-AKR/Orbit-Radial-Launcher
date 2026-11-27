namespace Orbit.Core.Interfaces;

public interface IStartupService
{
    bool IsStartupEnabled();
    void SetStartupEnabled(bool enabled);
    string GetExecutablePath();
}
