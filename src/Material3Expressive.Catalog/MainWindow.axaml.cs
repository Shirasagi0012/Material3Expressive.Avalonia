using ComposeAnimation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Interaction;
using System.Linq;
using System;

namespace Material3Expressive.Catalog;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        InitializeScaffold();
        InitializeRailDiagnostics();
    }

    private void OnReadLink(object? sender, EventArgs e) => LinkAction.Text = "Collection is available from 9 am.";

    private void CaptionLayoutChanged(object? sender, MaterialTextLayoutEventArgs e) =>
        CaptionLayoutDetails.Text = $"Lines: {e.LineCount}   First baseline: {e.FirstBaseline:0.#} DIP   Last baseline: {e.LastBaseline:0.#} DIP";

    public static TextAutoSize CaptionPresetSizes { get; } = TextAutoSize.Custom(scope =>
    {
        foreach (var candidate in new[] { 28, 20 })
            if (!scope.PerformLayout(candidate).HasVisualOverflow) return candidate;
        return 14;
    });

    private MaterialInteractionEvent.HoverEnter? _selectionPreviewHover;

    private void OnSelectionHoverPreview(object? sender, RoutedEventArgs e) =>
        ToggleHover((MaterialInteractionSource)Resources["SelectionPreviewSource"]!, ref _selectionPreviewHover);

    private static void ToggleHover(MaterialInteractionSource source, ref MaterialInteractionEvent.HoverEnter? active)
    {
        if (active is { } hover)
        {
            source.Emit(new MaterialInteractionEvent.HoverExit(hover));
            active = null;
        }
        else source.Emit(active = new MaterialInteractionEvent.HoverEnter());
    }

    private void OnIconCheckedChange(object? sender, IconCheckedChangeEventArgs e) => ((IconToggleButton)sender!).IsChecked = e.Value;

    private void OnDisplaySelectionChanged(object? sender, SurfaceCheckedChangeEventArgs e)
    {
        if (sender is ToggleableSurface row) row.IsChecked = e.Value;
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

    private void OnChipClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not SelectableChip chip) return;
        chip.SetCurrentValue(SelectableChip.IsSelectedProperty, !chip.IsSelected);
        // Application-owned selection can add/remove the icon; the chip animates its visibility.
        chip.LeadingIcon = chip.IsSelected ? new Material3Expressive.Foundation.Rendering.MaterialSymbol
            { Symbol = MaterialSymbols.MaterialSymbolCodepoint.Check } : null;
    }

    private void OnCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Card card && ReferenceEquals(e.Source, card))
            DemoCardStatus.Text = $"{card.GetType().Name} clicked";
    }

    private void OnSingleSegmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is SegmentedButton segment && segment.FindAncestorOfType<SingleChoiceSegmentedButtonRow>() is { } row)
            foreach (var item in row.Items.OfType<SegmentedButton>()) item.IsSelected = ReferenceEquals(item, segment);
    }

    private void OnMultiSegmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is SegmentedButton segment) segment.SetCurrentValue(SegmentedButton.IsSelectedProperty, !segment.IsSelected);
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
