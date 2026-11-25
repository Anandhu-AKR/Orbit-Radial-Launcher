using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

public sealed class SnippetInsertionService(
    ISnippetRepository snippets, IProtectionService protection, ITemplateEngine templates,
    IClipboardService clipboard, ILogger<SnippetInsertionService> logger)
{
    public async Task<ActionResult> UseAsync(Snippet snippet, bool paste, WindowTarget target,
        CancellationToken ct = default)
    {
        if (paste && (!target.IsKnown || target.ProcessId == (uint)Environment.ProcessId))
            return ActionResult.Fail("Open Quick Text from the destination application, or use Copy.");

        ActionResult result;
        try
        {
            ct.ThrowIfCancellationRequested();
            var content = snippet.IsProtected ? protection.Unprotect(snippet.Content) : snippet.Content;
            var clipboardText = content.Contains("{{clipboard}}", StringComparison.OrdinalIgnoreCase)
                ? await clipboard.GetTextAsync() : null;
            var resolved = templates.Resolve(content, clipboardText: clipboardText);
            if (string.IsNullOrEmpty(resolved))
                return ActionResult.Fail("The snippet has no text.");

            ct.ThrowIfCancellationRequested();
            if (paste)
                result = await clipboard.PasteAsync(resolved, target, ct);
            else
            {
                await clipboard.SetTextAsync(resolved, ct);
                result = ActionResult.Ok();
            }
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            logger.LogWarning("Protected snippet could not be read. HResult={HResult}", ex.HResult);
            return ActionResult.Fail("Orbit could not read the protected snippet.");
        }
        catch (ExternalException ex)
        {
            logger.LogWarning("Snippet clipboard operation failed. HResult={HResult}", ex.ErrorCode);
            return ActionResult.Fail("Windows could not access the clipboard.");
        }

        if (result.Success && !ct.IsCancellationRequested)
        {
            try
            {
                await snippets.IncrementUsageAsync(snippet.Id);
            }
            catch (System.Data.Common.DbException ex)
            {
                logger.LogWarning("Could not record snippet usage. HResult={HResult}", ex.HResult);
            }
        }

        return result;
    }
}
