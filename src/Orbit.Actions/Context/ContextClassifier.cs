using System.Text.RegularExpressions;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Actions.Context;

public partial class ContextClassifier : IContextClassifier
{
    [GeneratedRegex(@"^https?://[^\s/$.?#].[^\s]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HttpUrlRegex();

    public ContextType Classify(string? text, IReadOnlyList<string>? filePaths, string? folderPath)
    {
        if (filePaths != null && filePaths.Count > 0)
        {
            return ContextType.FileSelection;
        }

        if (!string.IsNullOrEmpty(folderPath))
        {
            return ContextType.Folder;
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            string trimmed = text.Trim();

            // If starts with www. prepend https:// for evaluation
            if (trimmed.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = "https://" + trimmed;
            }

            if (IsValidUrl(trimmed, out _))
            {
                return ContextType.Url;
            }

            return ContextType.TextSelection;
        }

        return ContextType.None;
    }

    public bool IsValidUrl(string text, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string trimmed = text.Trim();
        if (trimmed.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "https://" + trimmed;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var parsedUri))
        {
            if (parsedUri.Scheme == Uri.UriSchemeHttp || parsedUri.Scheme == Uri.UriSchemeHttps)
            {
                // Must have a valid host containing at least a dot or localhost
                if (!string.IsNullOrEmpty(parsedUri.Host) &&
                    (parsedUri.Host.Contains('.') || parsedUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)))
                {
                    uri = parsedUri;
                    return true;
                }
            }
        }

        return false;
    }

    public string SanitizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return url;
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var query = uri.Query;
                if (string.IsNullOrEmpty(query)) return url;

                // Remove common tracking params
                var trackingParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content",
                    "fbclid", "gclid", "msclkid", "_ga", "mc_cid", "mc_eid", "ref"
                };

                var parts = query.TrimStart('?').Split('&');
                var cleanParts = parts.Where(p =>
                {
                    var key = p.Split('=')[0];
                    return !trackingParams.Contains(key);
                });

                var newQuery = string.Join('&', cleanParts);
                var builder = new UriBuilder(uri)
                {
                    Query = newQuery
                };
                return builder.Uri.ToString();
            }
        }
        catch { }

        return url;
    }
}
