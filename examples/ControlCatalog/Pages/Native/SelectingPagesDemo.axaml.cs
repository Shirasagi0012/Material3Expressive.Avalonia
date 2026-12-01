using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class SelectingPagesDemo : UserControl
{
    public SelectingPagesDemo() => InitializeComponent();

    private void ShowFootbridge(object? sender, RoutedEventArgs e) => TrailCarousel.SelectedIndex = 1;

    private void ShowTrailhead(object? sender, RoutedEventArgs e) => TrailCarousel.SelectedIndex = 0;
}
