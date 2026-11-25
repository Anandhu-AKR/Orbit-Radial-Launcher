using System.Windows;
using System.Windows.Controls;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class ShortcutsView : UserControl
{
    public ShortcutsView() => InitializeComponent();

    private void RecordKeys_Click(object sender, RoutedEventArgs e) =>
        ShortcutRecording.Record(TriggerKeys, (Button)sender, requireModifier: true);

    private async void BrowseActions_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ShortcutsViewModel vm) return;
        try
        {
            var picker = new ActionPickerWindow(await vm.GetPickerChoicesAsync()) { Owner = Window.GetWindow(this) };
            if (picker.ShowDialog() == true && picker.Selection is { } selected) vm.ChooseDestination(selected);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            vm.Status = "Orbit could not load the application choices.";
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ShortcutsViewModel { SelectedBinding: { } binding } model) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Delete the shortcut “{binding.Name}”?", "Delete shortcut",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await model.DeleteConfirmedAsync();
    }
}
