using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationBarPage : UserControl
{
    public NavigationBarPage()
    {
        InitializeComponent();
    }

    private void SelectMailbox(object? sender, RoutedEventArgs e)
    {
        foreach (var item in MailBar.Items.OfType<NavigationBarItem>())
            item.IsSelected = item == sender;
    }

    private void SelectShortcut(object? sender, RoutedEventArgs e)
    {
        foreach (var item in ShortBar.Items.OfType<ShortNavigationBarItem>())
            item.IsSelected = item == sender;
    }
}
