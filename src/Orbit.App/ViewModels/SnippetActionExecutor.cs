using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

internal sealed class SnippetActionExecutor(ISnippetRepository snippets, SnippetInsertionService insertion)
    : ITargetedActionExecutor
{
    public ActionType SupportedType => ActionType.InsertSnippet;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, WindowTarget target, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(action.Target))
            return ActionResult.Fail("Choose a saved snippet for this action.");

        var snippet = await snippets.GetByIdAsync(action.Target);
        if (snippet == null)
            return ActionResult.Fail("The snippet assigned to this action no longer exists.");

        return await insertion.UseAsync(snippet, snippet.InsertionMode == InsertionMode.PasteToApplication, target, ct);
    }
}
