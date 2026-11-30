using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Overview;

public partial class GettingStartedPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public GettingStartedPage()
    {
        InitializeComponent();
    }

    public GettingStartedPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OnOpenButtonSample(object? sender, RoutedEventArgs e) =>
        _context?.NavigateToEntry("native.button", null);

    private void OnOpenNativeTextBoxSample(object? sender, RoutedEventArgs e) =>
        _context?.NavigateToEntry("native.textbox", null);

    private void OnOpenStateTextFieldSample(object? sender, RoutedEventArgs e) =>
        _context?.NavigateToEntry("m3.state-textfield", null);

    private void OnOpenNavigationSuiteSample(object? sender, RoutedEventArgs e) =>
        _context?.NavigateToEntry("scaffold.navigation-suite", null);

    private void OnOpenThemeSample(object? sender, RoutedEventArgs e) =>
        _context?.NavigateToEntry("foundation.theme-color", null);

    private void OnTogglePreviewChip(object? sender, RoutedEventArgs e) =>
        PreviewFilterChip.IsSelected = !PreviewFilterChip.IsSelected;
}
