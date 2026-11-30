using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class PaneScaffoldPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public PaneScaffoldPage()
    {
        InitializeComponent();
    }

    public PaneScaffoldPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.pane-scaffold",
            () => new ComponentSandboxWindow(_context.Environment, "Mail panes", new PaneScaffoldSandboxContent()),
            920, 660);

    private void ShowHours(object? sender, RoutedEventArgs e) => SelectPane(ThreePaneScaffoldRole.Secondary);

    private void ShowVisit(object? sender, RoutedEventArgs e) => SelectPane(ThreePaneScaffoldRole.Primary);

    private void SelectPane(ThreePaneScaffoldRole role) =>
        Guide.Value = ThreePaneScaffoldValue.Calculate(Guide.Directive, ThreePaneAdaptStrategies.Supporting, role);
}
