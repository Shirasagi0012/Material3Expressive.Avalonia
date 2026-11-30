using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages;

public partial class PlannedPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public PlannedPage()
    {
        InitializeComponent();
    }

    public PlannedPage(CatalogPageContext context) : this()
    {
        _context = context;

        var details = $"{context.Entry.Label} — {context.Entry.Summary}.";
        if (context.Entry.IsSharedEntry)
            details += " Shared across Native and Material 3 chapters.";
        if (context.Entry.OpensSandboxWindow)
            details += " Planned for a dedicated sandbox window.";

        PlannedHintText.Text = details;
    }

    private void OnGoOverview(object? sender, RoutedEventArgs e) => _context?.NavigateToEntry("overview.getting-started", null);
    private void OnGoButton(object? sender, RoutedEventArgs e) => _context?.NavigateToEntry("native.button", null);
    private void OnGoTextField(object? sender, RoutedEventArgs e) => _context?.NavigateToEntry("m3.state-textfield", null);
    private void OnGoNavigationSuite(object? sender, RoutedEventArgs e) => _context?.NavigateToEntry("scaffold.navigation-suite", null);
    private void OnGoTheme(object? sender, RoutedEventArgs e) => _context?.NavigateToEntry("foundation.theme-color", null);
}
