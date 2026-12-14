using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class FloatingActionButtonSamples : StackPanel
{
    public FloatingActionButtonSamples()
    {
        InitializeComponent();
        _fabHover = new(DemoElevationFab);
    }

    private readonly HoverPreview _fabHover;

    private void OnFabElevationHover(object? sender, RoutedEventArgs e) =>
        _fabHover.Toggle(DemoElevationFab.InteractionSource!);

    private void OnFabElevationChange(object? sender, RoutedEventArgs e)
        => DemoElevationFab.Elevation = new(6, 6, 6, DemoElevationFab.Elevation?.Hovered == 16 ? 8 : 16);

    private void OnFabElevationSourceChange(object? sender, RoutedEventArgs e)
    {
        _fabHover.End();
        DemoElevationFab.InteractionSource = new();
    }

    private void OnToggleExtendedFab(object? sender, RoutedEventArgs e) => DemoExtendedFab.Expanded = !DemoExtendedFab.Expanded;
    private void OnFabEndpointsChanged(object? sender, RoutedEventArgs e)
    {
        if (DemoToggleFab?.Content is not ToggleFloatingActionButtonIcon icon) return;
        if (((CheckBox)sender!).IsChecked == true)
        {
            DemoToggleFab.ContainerSize = ToggleFloatingActionButtonDefaults.ContainerSize(76, 52);
            DemoToggleFab.ContainerCornerRadius = ToggleFloatingActionButtonDefaults.ContainerCornerRadius(4, 24);
            DemoToggleFab.ContainerColor = ToggleFloatingActionButtonDefaults.ContainerColor(Avalonia.Media.Colors.Navy, Avalonia.Media.Colors.Gold);
            icon.Size = ToggleFloatingActionButtonDefaults.IconSize(40, 18);
            icon.Color = ToggleFloatingActionButtonDefaults.IconColor(Avalonia.Media.Colors.White, Avalonia.Media.Colors.Navy);
        }
        else
        {
            DemoToggleFab.ClearValue(ToggleFloatingActionButton.ContainerSizeProperty);
            DemoToggleFab.ClearValue(ToggleFloatingActionButton.ContainerCornerRadiusProperty);
            DemoToggleFab.ClearValue(ToggleFloatingActionButton.ContainerColorProperty);
            icon.ClearValue(ToggleFloatingActionButtonIcon.SizeProperty);
            icon.ClearValue(ToggleFloatingActionButtonIcon.ColorProperty);
        }
    }

    private void OnToggleFabVisibility(object? sender, RoutedEventArgs e) => DemoExtendedFab.AnimatedVisible = !DemoExtendedFab.AnimatedVisible;
    private void OnFabCheckedChange(object? sender, FabCheckedChangeRequestedEventArgs e)
    {
        DemoToggleFab.IsChecked = DemoFabMenu.Expanded = e.IsChecked;
    }
    private void OnFabMenuItem(object? sender, RoutedEventArgs e) => DemoToggleFab.IsChecked = DemoFabMenu.Expanded = false;
}
