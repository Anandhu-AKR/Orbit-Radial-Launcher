using System.Windows;
using System.Windows.Controls;
using Orbit.App.ViewModels;
using Orbit.Core.Models;
using System.Data.Common;

namespace Orbit.App.Views;

public partial class ActionsView : UserControl
{
    public ActionsView() => InitializeComponent();

    private void RecordKeys_Click(object sender, RoutedEventArgs e) =>
        ShortcutRecording.Record(TargetBox, (Button)sender, requireModifier: false);

    private void BrowseTarget_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ActionsViewModel { SelectedType: { } choice } vm) return;
        var owner = Window.GetWindow(this);
        if (choice.Type is ActionType.OpenFolder or ActionType.LaunchTerminal)
        {
            var folders = new Microsoft.Win32.OpenFolderDialog();
            if (folders.ShowDialog(owner) == true) vm.Target = folders.FolderName;
        }
        else
        {
            var files = new Microsoft.Win32.OpenFileDialog
            {
                Filter = choice.Type is ActionType.LaunchApplication or ActionType.LaunchWithArguments ?
                    "Applications (*.exe)|*.exe" : "All files (*.*)|*.*"
            };
            if (files.ShowDialog(owner) == true) vm.Target = files.FileName;
        }
    }

    internal static async Task<OrbitAction?> CreateAsync(Window owner, ActionsViewModel vm)
    {
        try
        {
            await vm.LoadAsync();
        }
        catch (DbException)
        {
            MessageBox.Show(owner, "Orbit could not load the action editor.", "Create action",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
        vm.AssignmentEditor = true;
        vm.NewActionCommand.Execute(null);
        var view = new ActionsView();
        var content = (Grid)view.Content;
        Grid.SetColumn((UIElement)content.Children[1], 0);
        Grid.SetColumnSpan((UIElement)content.Children[1], 2);
        view.DataContext = vm;
        var dialog = new Window
        {
            Owner = owner, Title = "Create action", Width = 530, Height = 610,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, Content = view, Padding = new Thickness(12)
        };
        OrbitAction? result = null;
        void Saved(OrbitAction action)
        {
            result = action;
            dialog.DialogResult = true;
        }
        vm.ActionSaved += Saved;
        try { dialog.ShowDialog(); }
        finally
        {
            vm.ActionSaved -= Saved;
            vm.AssignmentEditor = false;
        }
        return result;
    }

    private async void DeleteAction_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ActionsViewModel vm || vm.SelectedAction is not { } action) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Delete “{action.Name}”?", "Delete action",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await vm.DeleteConfirmedActionAsync();
    }
}
