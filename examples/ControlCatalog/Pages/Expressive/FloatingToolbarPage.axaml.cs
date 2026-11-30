using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class FloatingToolbarPage : UserControl
{
    private string? _savedCaption = "Field notes";
    private int _zoom = 100;

    public FloatingToolbarPage()
    {
        InitializeComponent();
        MessageTools.ScrollBehavior = FloatingToolbarDefaults.ExitAlwaysScrollBehavior(
            FloatingToolbarExitDirection.Bottom);
    }

    private void EditCaption(object? sender, RoutedEventArgs e)
    {
        Caption.IsReadOnly = false;
        Caption.Focus();
    }

    private void SaveCaption(object? sender, RoutedEventArgs e)
    {
        _savedCaption = Caption.Text;
        Caption.IsReadOnly = true;
    }

    private void UndoEdit(object? sender, RoutedEventArgs e) => Caption.Text = _savedCaption;

    private void ZoomIn(object? sender, RoutedEventArgs e) => SetZoom(_zoom + 25);
    private void ZoomOut(object? sender, RoutedEventArgs e) => SetZoom(_zoom - 25);
    private void ResetZoom(object? sender, RoutedEventArgs e) => SetZoom(100);

    private void SetZoom(int percent)
    {
        _zoom = Math.Clamp(percent, 25, 400);
        Zoom.Text = $"{_zoom}%";
    }

    private void ReturnToTop(object? sender, RoutedEventArgs e) => Messages.ScrollToHome();
}
