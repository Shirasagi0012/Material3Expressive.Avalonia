using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Shared;

public partial class SliderPage : UserControl
{
    public SliderPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("native-slider", "Native Slider");
        MaterialHeading.Tag = new CatalogSectionAnchor("range-slider", "RangeSlider");
    }

    private SliderRange _savedRange;

    private void SaveRange(object? sender, RoutedEventArgs e)
    {
        _savedRange = SavedRange.ActualState.Save();
        RestoreButton.IsEnabled = true;
    }

    private void RestoreRange(object? sender, RoutedEventArgs e) =>
        SavedRange.State = RangeSliderState.Restore(_savedRange, steps: 0, minimum: 0, maximum: 1);
}
