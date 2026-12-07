using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Orbit.App.ViewModels;

namespace Orbit.App.Views;

public partial class ActionPickerWindow : Window
{
    private readonly IReadOnlyList<ActionAssignment> _items;
    public ActionAssignment? Selection { get; private set; }

    public ActionPickerWindow(IReadOnlyList<ActionAssignment> items, bool allowDirectActions = false)
    {
        _items = items;
        InitializeComponent();
        DirectActions.Visibility = allowDirectActions ? Visibility.Visible : Visibility.Collapsed;
        Categories.ItemsSource = items.Select(item => item.Category).Distinct().Order().Prepend("All categories");
        Categories.SelectedIndex = 0;
        Loaded += (_, _) => SearchBox.Focus();
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (Choices == null || Categories == null || SearchBox == null || EmptyMessage == null) return;
        var query = SearchBox.Text.Trim();
        var matches = _items.Where(item =>
            (Categories.SelectedIndex <= 0 || item.Category == Categories.SelectedItem as string) &&
            (item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             item.Description.Contains(query, StringComparison.OrdinalIgnoreCase))).OrderBy(item => item.Name).ToArray();
        Choices.ItemsSource = matches;
        EmptyMessage.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal static ActionAssignment? ChooseFolder(Window owner)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder or drive for this sector" };
        if (dialog.ShowDialog(owner) != true) return null;
        var folder = ActionCatalog.CreateFolderAction(dialog.FolderName);
        var openAsDial = MessageBox.Show(owner,
            $"Open \"{folder.Name}\" as an interactive Folder Dial (browse subfolders inside the dial)?\n\nChoose Yes for Folder Dial, or No to open directly in File Explorer.",
            "Folder Dial Option", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        return new ActionAssignment(folder.Target, folder.Name, AssignmentKind.Folder,
            folder.CategoryName, folder.IconGlyph,
            openAsDial ? "Open as an interactive Folder Dial." : "Open in File Explorer.",
            openAsDial ? "dial" : "");
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (ChooseFolder(this) is not { } folder) return;
        Selection = folder;
        DialogResult = true;
    }

    private void Website_Click(object sender, RoutedEventArgs e)
    {
        if (WebsiteLinkWindow.Choose(this) is not { } website) return;
        Selection = website;
        DialogResult = true;
    }

    private void Assign_Click(object sender, RoutedEventArgs e) => Accept();

    private void Choices_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(Choices, source) is ListBoxItem)
            Accept();
    }

    private void Accept()
    {
        if (Choices.SelectedItem is not ActionAssignment selected) return;
        Selection = selected;
        DialogResult = true;
    }
}
