using System.Windows;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class WebsiteLinkWindow : Window
{
    private ActionAssignment? _selection;

    public WebsiteLinkWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Address.Focus();
    }

    internal static ActionAssignment? Choose(Window owner)
    {
        var dialog = new WebsiteLinkWindow { Owner = owner };
        return dialog.ShowDialog() == true ? dialog._selection : null;
    }

    private void Assign_Click(object sender, RoutedEventArgs e)
    {
        _selection = ActionCatalog.CreateWebsiteAssignment(Address.Text, LinkLabel.Text, out var error);
        if (_selection == null)
        {
            Validation.Text = error;
            return;
        }
        DialogResult = true;
    }
}
