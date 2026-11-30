using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;

namespace ControlCatalog.Pages.Shared;

public partial class MenuPage : UserControl
{
    public MenuPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("native-menu", "Native Menu");
        MaterialHeading.Tag = new CatalogSectionAnchor("dropdown-menu", "DropdownMenuPopup");
    }

    private void OpenOptions(object? sender, RoutedEventArgs e) => OptionsMenu.IsOpen = true;

    private void DismissOptions(object? sender, DismissRequestedEventArgs e) => OptionsMenu.IsOpen = false;

    private void ChangeDetails(object? sender, MenuCheckedChangeEventArgs e)
    {
        ShowDetails.IsChecked = e.Value;
        OptionsMenu.IsOpen = false;
    }
}
