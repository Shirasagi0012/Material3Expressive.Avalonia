// AndroidX InteractiveComponentSize.kt / MinimumInteractiveModifierNode. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Interaction;

/// <summary>Reserves the inherited minimum interactive size around a child and centers its visual.</summary>
public sealed class MinimumInteractiveComponent : Decorator, IMinimumInteractiveLayout
{
    public MinimumInteractiveComponent() => MaterialInteractiveSize.BindDefault(this);

    public static readonly DirectProperty<MinimumInteractiveComponent, Point?> AlignmentLineOffsetProperty =
        AvaloniaProperty.RegisterDirect<MinimumInteractiveComponent, Point?>(nameof(AlignmentLineOffset), x => x.AlignmentLineOffset);

    private Point? _lines;
    /// <summary>Left and top alignment lines in DIP. Null until the minimum has been enforced.</summary>
    /// <remarks>Disabling the minimum preserves the last published lines. Their reported offsets
    /// continue to account for the parent's current size constraints.</remarks>
    public Point? AlignmentLineOffset => _lines;
    Point? IMinimumInteractiveLayout.MinimumInteractivePadding => _lines;
    private PixelPoint? _cachedLines;
    private Size _measured;

    static MinimumInteractiveComponent() => AffectsMeasure<MinimumInteractiveComponent>(MaterialInteractiveSize.MinimumProperty, MaterialInteractiveSize.DefaultMinimumProperty);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var childSize = base.MeasureOverride(availableSize);
        var scale = LayoutHelper.GetLayoutScale(this);
        var width = MathUtils.DipToPx(childSize.Width, scale);
        var height = MathUtils.DipToPx(childSize.Height, scale);
        var minimum = MaterialInteractiveSize.Resolve(this);
        if (this.IsAttachedToVisualTree() && minimum > 0)
        {
            var pixels = MathUtils.DipToPx(minimum, scale);
            // The upstream node retains its last published lines when enforcement is disabled.
            _cachedLines = new PixelPoint(Math.Max(0, MathUtils.RoundToInt((pixels - width) / 2f)),
                Math.Max(0, MathUtils.RoundToInt((pixels - height) / 2f)));
            width = Math.Max(width, pixels);
            height = Math.Max(height, pixels);
        }
        _measured = new Size(width / scale, height / scale);
        if (_cachedLines is { } lines)
        {
            // Placeable.get(line) includes apparentToRealOffset when the reported size is
            // constrained. This correction is computed anew even if enforcement is now disabled.
            var apparent = _measured.Constrain(availableSize);
            var dx = (MathUtils.DipToPx(apparent.Width, scale) - width) / 2;
            var dy = (MathUtils.DipToPx(apparent.Height, scale) - height) / 2;
            SetAndRaise(AlignmentLineOffsetProperty, ref _lines, new Point((lines.X + dx) / scale, (lines.Y + dy) / scale));
        }
        return _measured;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is not { } child) return finalSize;
        var scale = LayoutHelper.GetLayoutScale(this);
        var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding;
        var size = child.DesiredSize.Inflate(padding);
        double Center(double actual, double measured, double inner) =>
            (MathUtils.RoundToInt((measured - inner) * scale / 2) + Math.Truncate((actual - measured) * scale / 2)) / scale;
        var left = Center(finalSize.Width, _measured.Width, size.Width);
        var x = FlowDirection == FlowDirection.RightToLeft ? finalSize.Width - size.Width - left : left;
        var top = Center(finalSize.Height, _measured.Height, size.Height);
        child.Arrange(new Rect(new Point(x, top), size).Deflate(padding));
        return finalSize;
    }
}
