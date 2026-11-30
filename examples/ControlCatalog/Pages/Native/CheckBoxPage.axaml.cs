using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class CheckBoxPage : UserControl
{
    public CheckBoxPage()
    {
        InitializeComponent();
    }

    private void ToggleAllFolders(object? sender, RoutedEventArgs e)
    {
        var selectAll = Photos.IsChecked != true || Documents.IsChecked != true;
        Photos.IsChecked = selectAll;
        Documents.IsChecked = selectAll;
        AllFolders.IsChecked = selectAll;
    }

    private void UpdateFolderSummary(object? sender, RoutedEventArgs e) =>
        AllFolders.IsChecked = Photos.IsChecked == Documents.IsChecked ? Photos.IsChecked : null;
}
