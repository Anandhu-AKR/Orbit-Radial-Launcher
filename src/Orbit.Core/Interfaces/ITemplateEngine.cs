namespace Orbit.Core.Interfaces;

public interface ITemplateEngine
{
    string Resolve(string template, string dateFormat = "yyyy-MM-dd", string timeFormat = "HH:mm:ss", string? clipboardText = null);
    IReadOnlyList<string> GetUnresolvedVariables(string template);
}
