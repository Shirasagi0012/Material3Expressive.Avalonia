using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class WindowSizeClassPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public WindowSizeClassPage()
    {
        InitializeComponent();
    }

    public WindowSizeClassPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.window-size-class",
            () => new ComponentSandboxWindow(_context.Environment, "Window size classes", new WindowSizeClassSandboxContent()),
            840, 640);

    private void ClassifyWidth(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (WidthClass is null || e.NewValue is not { } width)
            return;

        var size = WindowSizeClass.CalculateFromSize(new Size((double)width, 640));
        WidthClass.Text = $"{size.WidthSizeClass} width";
    }
}
