using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class SegmentedButtonSamples : StackPanel
{
    public SegmentedButtonSamples() => InitializeComponent();

    private void OnSingleSegmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is SegmentedButton segment && segment.FindAncestorOfType<SingleChoiceSegmentedButtonRow>() is { } row)
            foreach (var item in row.Items.OfType<SegmentedButton>()) item.IsSelected = ReferenceEquals(item, segment);
    }

    private void OnMultiSegmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is SegmentedButton segment) segment.SetCurrentValue(SegmentedButton.IsSelectedProperty, !segment.IsSelected);
    }
}
