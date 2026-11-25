using System.Text.RegularExpressions;
using Orbit.Core.Interfaces;

namespace Orbit.Infrastructure.Serialization;

public partial class TemplateEngine : ITemplateEngine
{
    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex VariablePattern();

    public string Resolve(string template, string dateFormat = "yyyy-MM-dd", string timeFormat = "HH:mm:ss", string? clipboardText = null)
    {
        if (string.IsNullOrEmpty(template)) return template;
        var now = DateTime.Now;
        return VariablePattern().Replace(template, match =>
        {
            var name = match.Groups[1].Value.ToLowerInvariant();
            return name switch
            {
                "date" => now.ToString(dateFormat),
                "time" => now.ToString(timeFormat),
                "datetime" => now.ToString($"{dateFormat} {timeFormat}"),
                "newline" => Environment.NewLine,
                "clipboard" => clipboardText ?? match.Value,
                _ => match.Value
            };
        });
    }

    public IReadOnlyList<string> GetUnresolvedVariables(string template)
    {
        if (string.IsNullOrEmpty(template)) return [];
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "date", "time", "datetime", "newline", "clipboard" };
        return VariablePattern().Matches(template)
            .Select(m => m.Groups[1].Value)
            .Where(v => !known.Contains(v))
            .Distinct()
            .ToList();
    }


}
