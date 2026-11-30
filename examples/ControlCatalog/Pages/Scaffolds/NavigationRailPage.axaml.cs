using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationRailPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public NavigationRailPage()
    {
        InitializeComponent();
    }

    public NavigationRailPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.navigation-rail",
            () => new ComponentSandboxWindow(_context.Environment, "Modal navigation rail", new NavigationRailSandboxContent()),
            800, 620);

    private void SelectDestination(object? sender, RoutedEventArgs e)
    {
        foreach (var item in CompactRail.Items.OfType<NavigationRailItem>())
            item.IsSelected = item == sender;
    }

    private void SelectWideDestination(object? sender, RoutedEventArgs e)
    {
        foreach (var item in WideRail.Items.OfType<WideNavigationRailItem>())
            item.IsSelected = item == sender;
    }

    private async void ToggleRail(object? sender, RoutedEventArgs e) =>
        await WideRail.State.ToggleAsync().AllowInterruption();
}
