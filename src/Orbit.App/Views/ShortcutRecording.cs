using System.Windows.Controls;
using System.Windows.Input;
using Orbit.Core.Models;
using WpfModifiers = System.Windows.Input.ModifierKeys;

namespace Orbit.App.Views;

internal static class ShortcutRecording
{
    internal static void Record(TextBox input, Button button, bool requireModifier)
    {
        if (!input.Focus()) return;
        var previous = button.Content;
        button.Content = "Press keys (Esc cancels)";
        button.IsEnabled = false;
        input.PreviewKeyDown += Capture;
        input.LostKeyboardFocus += Unfocused;

        void Finish()
        {
            input.PreviewKeyDown -= Capture;
            input.LostKeyboardFocus -= Unfocused;
            button.Content = previous;
            button.IsEnabled = true;
        }

        void Unfocused(object sender, KeyboardFocusChangedEventArgs e) => Finish();

        void Capture(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var modifiers = Keyboard.Modifiers;
            if (key == Key.Escape && modifiers == WpfModifiers.None)
            {
                Finish();
                return;
            }
            if (requireModifier && modifiers == WpfModifiers.None) return;
            var chord = new List<string>();
            if (modifiers.HasFlag(WpfModifiers.Control)) chord.Add("Ctrl");
            if (modifiers.HasFlag(WpfModifiers.Alt)) chord.Add("Alt");
            if (modifiers.HasFlag(WpfModifiers.Shift)) chord.Add("Shift");
            if (modifiers.HasFlag(WpfModifiers.Windows)) chord.Add("Win");
            chord.Add(ShortcutChord.KeyName(KeyInterop.VirtualKeyFromKey(key)));
            var value = string.Join("+", chord);
            if (!ShortcutChord.IsValid(ShortcutChord.Parse(value))) return;
            input.SetCurrentValue(TextBox.TextProperty, value);
            input.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            Finish();
        }
    }
}
