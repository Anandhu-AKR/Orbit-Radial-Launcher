using System.Windows;
using System.Windows.Controls;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class ClipboardView : UserControl
{
    public ClipboardView() => InitializeComponent();

    private async void ClearClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ClipboardViewModel vm) return;
        if (MessageBox.Show(Window.GetWindow(this), "Clear the current Windows clipboard?", "Clear clipboard",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await vm.ClearClipboardCommand.ExecuteAsync(null);
    }
}
