using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class IconButtonPage : UserControl
{
    private int _zoom = 100;

    public IconButtonPage()
    {
        InitializeComponent();
    }

    private void ZoomOut(object? sender, RoutedEventArgs e) => SetZoom(_zoom - 25);
    private void ZoomIn(object? sender, RoutedEventArgs e) => SetZoom(_zoom + 25);
    private void ResetZoom(object? sender, RoutedEventArgs e) => SetZoom(100);

    private void SetZoom(int percent)
    {
        _zoom = Math.Clamp(percent, 25, 400);
        ZoomLabel.Text = $"Zoom {_zoom}%";
    }

    private void ChangeFavorite(object? sender, IconCheckedChangeEventArgs e) =>
        Favorite.IsChecked = e.Value;
}
