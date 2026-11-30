using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Expressive;

public partial class CarouselPage : UserControl
{
    public CarouselPage()
    {
        InitializeComponent();
    }

    private void PreviousDestination(object? sender, RoutedEventArgs e) =>
        Destinations.ScrollToItem(Math.Max(0, Destinations.CurrentItem - 1));

    private void NextDestination(object? sender, RoutedEventArgs e) =>
        Destinations.ScrollToItem(Math.Min(Destinations.Items.Count - 1, Destinations.CurrentItem + 1));
}
