using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Shared;

public partial class ScrollViewportPage : UserControl
{
    public ScrollViewportPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("scroll-viewer", "Native ScrollViewer");
        MaterialHeading.Tag = new CatalogSectionAnchor("scroll-view", "ScrollView");
    }

    private void ResetZoom(object? sender, RoutedEventArgs e) => FloorPlan.ZoomTo(1, centerPoint: null);
}
