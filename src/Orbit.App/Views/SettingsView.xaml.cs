using System.Windows;
using System.Windows.Controls;
namespace Orbit.App.Views;
public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void Record_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TextBox field } button) ShortcutRecording.Record(field, button, true);
    }

    private void AltSpace_Click(object sender, RoutedEventArgs e) =>
        RadialKey.SetCurrentValue(TextBox.TextProperty, "Alt+Space");

    private void ExitOrbit_Click(object sender, RoutedEventArgs e) =>
        (Application.Current as App)?.ExitApplication();
}
