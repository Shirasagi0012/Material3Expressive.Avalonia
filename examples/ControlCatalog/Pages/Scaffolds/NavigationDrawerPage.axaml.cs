using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationDrawerPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public NavigationDrawerPage()
    {
        InitializeComponent();
    }

    public NavigationDrawerPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.navigation-drawer",
            () => new ComponentSandboxWindow(_context.Environment, "Mail folders", new NavigationDrawerSandboxContent()),
            800, 620);

    private void SelectFolder(object? sender, RoutedEventArgs e)
    {
        if (sender is not NavigationDrawerItem selected)
            return;

        foreach (var item in Folders.Children.OfType<NavigationDrawerItem>())
            item.IsSelected = item == selected;

        Folder.Text = selected.Content?.ToString();
    }

    private async void ToggleFolders(object? sender, RoutedEventArgs e)
    {
        var state = SlidingDrawer.State;
        var transition = state.TargetValue == DrawerValue.Closed ? state.OpenAsync() : state.CloseAsync();
        await transition.AllowInterruption();
    }
}
