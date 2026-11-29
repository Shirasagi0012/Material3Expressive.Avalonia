using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;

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

    /// <summary>Distance from the action's top to its horizontal alignment line, in DIP.</summary>
    public static readonly StyledProperty<double> AlignmentLineProperty =
        AvaloniaProperty.Register<AppBarActionBox, double>(nameof(AlignmentLine), double.NaN,
            validate: value => double.IsNaN(value) || double.IsFinite(value));
    public double AlignmentLine { get => GetValue(AlignmentLineProperty); set => SetValue(AlignmentLineProperty, value); }

    /// <summary>Determines the alignment line from the measured slot size. Null results align at the row top.</summary>
    public static readonly StyledProperty<Func<Size, double?>?> AlignByProperty =
        AvaloniaProperty.Register<AppBarActionBox, Func<Size, double?>?>(nameof(AlignBy));
    public Func<Size, double?>? AlignBy { get => GetValue(AlignByProperty); set => SetValue(AlignByProperty, value); }

    public static readonly StyledProperty<bool> AlignByBaselineProperty =
        AvaloniaProperty.Register<AppBarActionBox, bool>(nameof(AlignByBaseline));
    public bool AlignByBaseline { get => GetValue(AlignByBaselineProperty); set => SetValue(AlignByBaselineProperty, value); }

    internal bool TryReadLine(Size size, double scale, out int line)
    {
        line = int.MinValue;
        if (AlignBy is { } calculate)
        {
            if (calculate(size) is { } dip) line = MathUtils.DipToPx(dip, scale);
            return true;
        }
        if (!double.IsNaN(AlignmentLine))
        {
            line = MathUtils.DipToPx(AlignmentLine, scale);
            return true;
        }
        if (!AlignByBaseline) return false;
        line = MaterialTextBaseline.Read(this, scale).First;
        if (line == int.MinValue && Child is { } child)
        {
            line = MaterialTextBaseline.Read(child, scale).First;
            if (line != int.MinValue) line += MathUtils.DipToPx(Margin.Top + Padding.Top, scale);
        }
        return true;
    }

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
        if (change.Property == WeightProperty || change.Property == FillProperty || change.Property == VerticalAlignmentProperty ||
            change.Property == AlignmentLineProperty || change.Property == AlignByProperty || change.Property == AlignByBaselineProperty)
            this.FindAncestorOfType<AppBarActionsPanel>()?.InvalidateMeasure();
    }
}
