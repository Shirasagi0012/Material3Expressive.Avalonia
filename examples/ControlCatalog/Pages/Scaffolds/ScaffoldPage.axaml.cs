using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Scaffolds;

public partial class ScaffoldPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public ScaffoldPage()
    {
        InitializeComponent();
    }

    public ScaffoldPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.scaffold",
            () => new ComponentSandboxWindow(_context.Environment, "Journal", new ScaffoldSandboxContent()),
            780, 640);
}
