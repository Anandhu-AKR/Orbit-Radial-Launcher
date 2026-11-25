using System.Diagnostics;

namespace Orbit.App;

public sealed class AppDiagnostics
{
    private readonly object _gate = new();
    private string _lastError = "No error recorded in this session.";

    internal void Record(string component, string operation, Exception exception, Guid? session = null)
    {
        var frames = new StackTrace(exception, false).GetFrames()
            ?.Take(10).Select(frame => frame.GetMethod())
            .Where(method => method != null)
            .Select(method => $"{method!.DeclaringType?.FullName}.{method.Name}");
        var report = string.Join(Environment.NewLine,
            DateTimeOffset.UtcNow.ToString("O"),
            component, operation, $"Session {session?.ToString() ?? "none"}",
            $"{exception.GetType().Name} (0x{exception.HResult:X8})",
            string.Join(Environment.NewLine, frames ?? []));
        lock (_gate) _lastError = report;
    }

    public string GetReport()
    {
        lock (_gate)
            return $"{BuildIdentity.Display}{Environment.NewLine}{_lastError}";
    }
}
