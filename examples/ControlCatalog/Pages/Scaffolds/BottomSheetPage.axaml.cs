using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Scaffolds;

public partial class BottomSheetPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public BottomSheetPage()
    {
        InitializeComponent();
    }

    public BottomSheetPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.bottom-sheet",
            () => new ComponentSandboxWindow(_context.Environment, "Saved places", new BottomSheetSandboxContent()),
            760, 620);

    private async void ShowReservation(object? sender, RoutedEventArgs e) =>
        await Reservation.State.ShowAsync().AllowInterruption();

    private async void HideReservation(object? sender, RoutedEventArgs e) =>
        await Reservation.State.HideAsync().AllowInterruption();
}
