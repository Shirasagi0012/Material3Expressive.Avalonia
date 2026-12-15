using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>
/// A stacking panel that consumes or forwards minimum constraints during native and predicted layout.
/// Children share the same available constraints and content slot; desired size is the
/// per-axis maximum. Child Margin and Alignment are applied by the builder and placement helper.
/// Layout follows Avalonia Panel stacking, not Compose Box contentAlignment.
/// </summary>
public class ConstraintBox : Panel, ILookaheadLayoutNode, ILookaheadPlacementHost
{
    /// <summary>
    /// Pass the box's minimum or fixed size and any incoming minima to its children.
    /// By default only the box consumes minima. Children receiving a positive minimum
    /// must implement <see cref="IConstrainedLayout"/>.
    /// </summary>
    public static readonly StyledProperty<bool> PropagateMinConstraintsProperty =
        AvaloniaProperty.Register<ConstraintBox, bool>(nameof(PropagateMinConstraints));
    public bool PropagateMinConstraints
    {
        get => GetValue(PropagateMinConstraintsProperty);
        set => SetValue(PropagateMinConstraintsProperty, value);
    }
    static ConstraintBox() => AffectsMeasure<ConstraintBox>(PropagateMinConstraintsProperty);
    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => Children;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => [PropagateMinConstraintsProperty];

    protected override Size MeasureOverride(Size availableSize)
        => MeasureBox(LayoutConstraints.AtMost(availableSize).ApplyTo(this),
            static (child, range) => range.HasMinimum
                ? ConstrainedMeasure.MeasureChild(child, range)
                : ConstrainedMeasure.Measure(child, range.MaxSize));

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
        => MeasureBox(constraints, builder.MeasureChild);

    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
        => MeasureBox(constraints, ConstrainedMeasure.MeasureChild);

    protected override Size MeasureCore(Size availableSize)
        => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
        {
            Bounds = bounds;
        }
        else
        {
            base.ArrangeCore(finalRect);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ConstrainedMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    private Size MeasureBox(LayoutConstraints constraints, Func<Control, LayoutConstraints, Size> measure)
    {
        var available = PropagateMinConstraints ? constraints : constraints.Loosen();
        double width = 0, height = 0;
        foreach (var child in Children)
        {
            var size = measure(child, available);
            if (!child.IsVisible)
            {
                continue;
            }
            width = Math.Max(width, size.Width);
            height = Math.Max(height, size.Height);
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        PlaceBox(new Rect(finalSize), (child, rect) => LookaheadPlacement.ArrangeChild(this, child, rect));
        return finalSize;
    }

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
        => PlaceBox(bounds, builder.Place);

    private void PlaceBox(Rect slot, Action<Control, Rect> place)
    {
        foreach (var child in Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }
            place(child, slot);
        }
    }
}

/// <summary>
/// Compatibility name for existing markup. Like <see cref="ConstraintBox"/>, this
/// participates in prediction only under an explicit <see cref="LookaheadRoot"/>.
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public sealed class LookaheadBox : ConstraintBox
{
    // Precompiled callers resolve the static field against its declaring type.
    public new static readonly StyledProperty<bool> PropagateMinConstraintsProperty =
        ConstraintBox.PropagateMinConstraintsProperty;
}
