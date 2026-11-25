using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IContextClassifier
{
    ContextType Classify(string? text, IReadOnlyList<string>? filePaths, string? folderPath);
    bool IsValidUrl(string text, out Uri? uri);
    string SanitizeUrl(string url);
}
