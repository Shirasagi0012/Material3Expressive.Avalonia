using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class SliderSamples : StackPanel
{
    public SliderSamples() => InitializeComponent();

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
}
