using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Windows;

namespace Orbit.Windows.Clipboard;

public interface IClipboardAccess
{
    uint SequenceNumber { get; }
    string? ReadText();
    void WriteText(string text);
    void Clear();
}

public sealed class WpfClipboardAccess : IClipboardAccess
{
    public uint SequenceNumber => Native.NativeMethods.GetClipboardSequenceNumber();

    public string? ReadText() => System.Windows.Clipboard.ContainsText()
        ? System.Windows.Clipboard.GetText()
        : null;

    public void WriteText(string text) => System.Windows.Clipboard.SetText(text);
    public void Clear() => System.Windows.Clipboard.Clear();
}

public sealed class ClipboardService(
    Dispatcher dispatcher, IClipboardAccess clipboard, WindowActivationService windows,
    KeyboardInputService keyboard, ILogger<ClipboardService> logger) : IClipboardService
{
    private const int ClipboardBusy = unchecked((int)0x800401D0);

    public Task<string?> GetTextAsync() => RetryAsync(clipboard.ReadText);

    public Task SetTextAsync(string text, CancellationToken ct = default) => RetryAsync(() =>
    {
        clipboard.WriteText(text);
        return true;
    }, ct);

    public Task ClearAsync() => RetryAsync(() =>
    {
        clipboard.Clear();
        return true;
    });

    public async Task<ActionResult> PasteAsync(string text, WindowTarget target, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(text))
            return ActionResult.Fail("The snippet has no text to paste.");

        try
        {
            // Retry the write only. Once it succeeds, never overwrite a newer clipboard.
            var preparation = await RetryAsync(() =>
            {
                var activation = windows.Activate(target);
                if (!activation.Success)
                    return (Result: activation, Sequence: 0u);

                ct.ThrowIfCancellationRequested();
                clipboard.WriteText(text);
                return (Result: ActionResult.Ok(), Sequence: clipboard.SequenceNumber);
            }, ct);
            if (!preparation.Result.Success)
                return preparation.Result;

            return dispatcher.CheckAccess() ? SendPaste() :
                await dispatcher.InvokeAsync(SendPaste, DispatcherPriority.Normal, ct);

            ActionResult SendPaste()
            {
                ct.ThrowIfCancellationRequested();
                if (clipboard.SequenceNumber != preparation.Sequence ||
                    !string.Equals(clipboard.ReadText(), text, StringComparison.Ordinal) ||
                    clipboard.SequenceNumber != preparation.Sequence)
                    return ActionResult.Fail("The clipboard changed before paste. Select the snippet again.");

                var result = keyboard.Send(target, [0x11, 0x56], ct);
                // There is no acknowledgement that the target consumed the text.
                return result.Success ? result : ActionResult.Fail(
                    $"{result.ErrorMessage} Use Copy if you want to paste manually.");
            }
        }
        catch (ExternalException ex)
        {
            logger.LogWarning("Clipboard paste failed. HResult={HResult}", ex.ErrorCode);
            return ActionResult.Fail("Windows could not access the clipboard.");
        }
    }

    private async Task<T> RetryAsync<T>(Func<T> action, CancellationToken ct = default)
    {
        const int attempts = 4;
        for (int attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return dispatcher.CheckAccess()
                    ? action()
                    : await dispatcher.InvokeAsync(action, DispatcherPriority.Normal, ct);
            }
            catch (ExternalException ex) when (ex.ErrorCode == ClipboardBusy && attempt < attempts)
            {
                await Task.Delay(25 * attempt, ct);
            }
        }
    }
}
