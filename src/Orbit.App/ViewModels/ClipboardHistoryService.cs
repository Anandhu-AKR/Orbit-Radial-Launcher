using Orbit.Core.Interfaces;
using Orbit.Windows.Native;

namespace Orbit.App.ViewModels;

public sealed class ClipboardHistoryService(IClipboardService clipboard)
{
    private const int MaxItems = 20;
    private readonly List<string> _items = new();
    private uint _lastSequence;

    public IReadOnlyList<string> Items => _items;

    public async Task CaptureLatestAsync()
    {
        var seq = NativeMethods.GetClipboardSequenceNumber();
        if (seq != 0 && seq == _lastSequence) return;
        _lastSequence = seq;

        try
        {
            var text = await clipboard.GetTextAsync();
            if (string.IsNullOrWhiteSpace(text)) return;
            Record(text);
        }
        catch
        {
            // Clipboard may be temporarily locked by another process.
        }
    }

    public void Record(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _items.RemoveAll(existing => string.Equals(existing, text, StringComparison.Ordinal));
        _items.Insert(0, text);
        if (_items.Count > MaxItems)
            _items.RemoveRange(MaxItems, _items.Count - MaxItems);
    }

    public void Clear() => _items.Clear();
}
