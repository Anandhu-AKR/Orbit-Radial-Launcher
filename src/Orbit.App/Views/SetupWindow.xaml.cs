using System.Windows;
using Orbit.Core.Models;

namespace Orbit.App.Views;

public partial class SetupWindow : Window
{
    internal ActionType Selection { get; private set; }
    public SetupWindow() => InitializeComponent();

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && Enum.TryParse<ActionType>(name, out var selection))
        {
            Selection = selection;
            DialogResult = true;
        }
    }
}
