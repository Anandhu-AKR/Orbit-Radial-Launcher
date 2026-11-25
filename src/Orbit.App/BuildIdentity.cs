using System.Reflection;

namespace Orbit.App;

internal static class BuildIdentity
{
    internal static string Version { get; } = typeof(BuildIdentity).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ??
        typeof(BuildIdentity).Assembly.GetName().Version?.ToString() ?? "unknown";

    internal static string Display => $"Orbit {Version} · {(ApplicationMode.IsSandbox ? "Sandbox" : "Normal profile")}";
}

internal static class ApplicationMode
{
    internal static bool IsSandbox { get; set; }
}
