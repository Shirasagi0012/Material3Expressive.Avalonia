using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationSuitePage : UserControl
{
    private const string SandboxId = "scaffold.navigation-suite";
    private readonly CatalogPageContext? _context;

    public NavigationSuitePage()
    {
        InitializeComponent();
    }

    public NavigationSuitePage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void Launch(double width, double height) =>
        _context?.SandboxWindows.OpenOrActivate(
            SandboxId,
            () => new NavigationSuiteSandboxWindow(_context.Environment),
            width,
            height);

    private void OnLaunchDefault(object? sender, RoutedEventArgs e) => Launch(920, 660);
    private void OnLaunchCompact(object? sender, RoutedEventArgs e) => Launch(412, 780);
    private void OnLaunchMedium(object? sender, RoutedEventArgs e) => Launch(720, 760);
    private void OnLaunchExpanded(object? sender, RoutedEventArgs e) => Launch(1240, 760);
}
