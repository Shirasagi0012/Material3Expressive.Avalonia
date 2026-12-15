using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Catalog;

public partial class SelectionSamples : StackPanel
{
    public SelectionSamples()
    {
        InitializeComponent();
        _selectionHover = new(this);
    }

    private readonly HoverPreview _selectionHover;

    private void OnStrokeSample(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window owner) new CheckBoxStrokeDemo().Show(owner);
    }

    private void OnSelectionHoverPreview(object? sender, RoutedEventArgs e) =>
        _selectionHover.Toggle((MaterialInteractionSource)Resources["SelectionPreviewSource"]!);

    private void OnDisplaySelectionChanged(object? sender, SurfaceCheckedChangeEventArgs e)
    {
        if (sender is ToggleableSurface row) row.IsChecked = e.Value;
    }

    private void OnGroupCheckBoxClick(object? sender, RoutedEventArgs e)
    {
        // Native CheckBox has already toggled. The application decides the group's meaning.
        var selected = GroupCheckBox.IsChecked != false;
        GroupFirst.SetCurrentValue(CheckBox.IsCheckedProperty, selected);
        GroupSecond.SetCurrentValue(CheckBox.IsCheckedProperty, selected);
        GroupCheckBox.SetCurrentValue(CheckBox.IsCheckedProperty, selected);
    }

    private void OnGroupChildClick(object? sender, RoutedEventArgs e)
    {
        GroupCheckBox.SetCurrentValue(CheckBox.IsCheckedProperty,
            GroupFirst.IsChecked == GroupSecond.IsChecked ? GroupFirst.IsChecked : null);
    }
}
