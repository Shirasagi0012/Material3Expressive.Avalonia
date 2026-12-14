// DateInputContent, DateRangeInputContent and RowColumnMeasurePolicy at the fixed Compose baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// The mode owns exactly one editor, or two equally weighted ones. Each editor
// stays mounted through width changes so its draft, caret and focus survive.
internal sealed class DateInputRow : Panel
{
    internal static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<DateInputRow, double>(nameof(Spacing));
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    static DateInputRow()
    {
        AffectsMeasure<DateInputRow>(SpacingProperty);
        AffectsParentMeasure<DateInputRow>(WidthProperty);
    }

    private (double First, double Spacing, double Last) Columns(double width)
    {
        if (Children.Count == 1) return (width, 0, 0);
        var scale = LayoutHelper.GetLayoutScale(this);
        var gap = MathUtils.DipToPx(Spacing, scale);
        if (!double.IsFinite(width)) return (width, gap / scale, width);
        // Row rounds both halves up, then subtracts the extra pixel from
        // the first child. Avalonia mirrors these logical positions in RTL.
        var available = Math.Max(0, MathUtils.DipToPx(width, scale) - gap);
        var first = available / 2;
        return (first / scale, gap / scale, (available - first) / scale);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (first, gap, last) = Columns(availableSize.Width);
        var size = MeasureEditor(Children[0], first);
        if (Children.Count == 2)
        {
            var second = MeasureEditor(Children[1], last);
            size = new Size(size.Width + gap + second.Width, Math.Max(size.Height, second.Height));
        }
        return size;

        Size MeasureEditor(Control editor, double width)
        {
            // fillMaxWidth and Row.weight constrain both bounds. Only stretching
            // during Arrange leaves the support slot wrapped at the default 280.
            var column = availableSize.WithWidth(width);
            var fill = double.IsFinite(width) && double.IsNaN(editor.Width);
            ChildConstraints.Apply(editor, column, new Size(fill ? width : 0, 0));
            editor.Measure(column);
            return editor.DesiredSize;
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (first, gap, last) = Columns(finalSize.Width);
        Children[0].Arrange(new Rect(0, 0, first, finalSize.Height));
        if (Children.Count == 2)
            Children[1].Arrange(new Rect(first + gap, 0, last, finalSize.Height));
        return finalSize;
    }
}
