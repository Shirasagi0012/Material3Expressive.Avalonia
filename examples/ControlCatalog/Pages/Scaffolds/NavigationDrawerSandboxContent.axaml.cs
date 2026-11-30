using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationDrawerSandboxContent : UserControl
{
    public NavigationDrawerSandboxContent()
    {
        InitializeComponent();
    }

    private async void OpenDrawer(object? sender, RoutedEventArgs e) =>
        await Drawer.State.OpenAsync().AllowInterruption();

    private async void OpenFolder(object? sender, RoutedEventArgs e)
    {
        if (sender is not NavigationDrawerItem selected)
            return;

        foreach (var item in Mailboxes.Children.OfType<NavigationDrawerItem>())
            item.IsSelected = item == selected;

        Toolbar.Title = selected.Content;
        await Drawer.State.CloseAsync().AllowInterruption();
    }
}
