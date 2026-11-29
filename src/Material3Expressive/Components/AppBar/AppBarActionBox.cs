using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

/// <summary>A Box in the action row of a top or bottom app bar. The row may give it a
/// weighted width. Its content keeps its measured size at the logical top/start.</summary>
public sealed class AppBarActionBox : Decorator
{
    public static readonly StyledProperty<double> WeightProperty =
        AvaloniaProperty.Register<AppBarActionBox, double>(nameof(Weight), double.NaN,
            validate: value => double.IsNaN(value) || (float)value > 0);
    public static readonly StyledProperty<bool> FillProperty =
        AvaloniaProperty.Register<AppBarActionBox, bool>(nameof(Fill), true);

    /// <summary>Relative share of remaining action width. NaN uses the natural width.</summary>
    public double Weight { get => GetValue(WeightProperty); set => SetValue(WeightProperty, value); }
    /// <summary>Whether to occupy the whole allocation even when the content prefers less.</summary>
    public bool Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            var inner = new Rect(finalSize).Deflate(Padding);
            child.Arrange(new Rect(inner.Position, child.DesiredSize.Constrain(inner.Size)));
        }
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WeightProperty || change.Property == FillProperty || change.Property == VerticalAlignmentProperty)
            this.FindAncestorOfType<AppBarActionsPanel>()?.InvalidateMeasure();
    }
}
