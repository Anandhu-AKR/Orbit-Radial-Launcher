using System.Windows;
using System.Windows.Controls;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class WorkflowsView : UserControl
{
    public WorkflowsView() => InitializeComponent();

    private void ChooseAction_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not WorkflowsViewModel vm) return;
        var picker = new ActionPickerWindow(vm.SavedActions) { Owner = Window.GetWindow(this) };
        if (picker.ShowDialog() == true) vm.AssignSavedAction(picker.Selection);
    }

    private void ClearAction_Click(object sender, RoutedEventArgs e) =>
        (DataContext as WorkflowsViewModel)?.AssignSavedAction(null);

    private async void DeleteWorkflow_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not WorkflowsViewModel vm || vm.SelectedWorkflow is not { } workflow) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Delete “{workflow.Name}” and its steps?", "Delete workflow",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await vm.DeleteConfirmedWorkflowAsync();
    }
}
