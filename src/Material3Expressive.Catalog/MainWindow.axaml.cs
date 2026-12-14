using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Catalog;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DemoLinks.Children.AddRange(DemoWindows.Buttons(this));
        InitializeScaffold();
        InitializeRailDiagnostics();
    }

    private SliderRange? _savedRange;

    private void OnSaveRange(object? sender, RoutedEventArgs e)
    {
        _savedRange = RestorableRange.ActualState.Save();
        RestoreRangeButton.IsEnabled = true;
    }

    private void OnRestoreRange(object? sender, RoutedEventArgs e)
    {
        if (_savedRange is not { } saved) return;
        var current = RestorableRange.ActualState;
        RestorableRange.State = RangeSliderState.Restore(saved, current.Steps,
            current.Minimum, current.Maximum, current.OnValueChangeFinished);
    }

    private void OnOpenDialog(object? sender, RoutedEventArgs e) => DemoDialog.IsOpen = true;
    private void OnCloseDialog(object? sender, RoutedEventArgs e) => DemoDialog.IsOpen = false;
    private void OnOpenNestedDialog(object? sender, RoutedEventArgs e) => DemoNestedDialog.IsOpen = true;
    private void OnCloseNestedDialog(object? sender, RoutedEventArgs e) => DemoNestedDialog.IsOpen = false;
    private void OnDialogDismissRequested(object? sender, DismissRequestedEventArgs e) => ((Dialog)sender!).IsOpen = false;

    private void OnChangeBadge(object? sender, RoutedEventArgs e)
    {
        DemoBadge.Content = DemoBadge.Content switch { null => "8", "8" => "999+", _ => null };
        Avalonia.Automation.AutomationProperties.SetName(DemoBadge,
            DemoBadge.Content is { } count ? $"{count} notifications" : "New notifications");
    }
}
