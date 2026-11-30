using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Scaffolds;

public partial class ScrimPage : UserControl
{
    public ScrimPage()
    {
        InitializeComponent();
    }

    private void OpenPreview(object? sender, RoutedEventArgs e)
    {
        ShowPreview.IsEnabled = false;
        PreviewLayer.IsVisible = true;
        ClosePreviewButton.Focus();
    }

    private void ClosePreview(object? sender, RoutedEventArgs e)
    {
        PreviewLayer.IsVisible = false;
        ShowPreview.IsEnabled = true;
        ShowPreview.Focus();
    }
}
