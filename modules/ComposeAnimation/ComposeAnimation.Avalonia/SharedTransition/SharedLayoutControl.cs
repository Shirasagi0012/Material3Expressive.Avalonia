using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace ComposeAnimation;

// Transparent template layers participate only in actual layout. The predictive
// tree projects directly from a SharedBounds endpoint to its declared content.
internal abstract class SharedLayoutControl : Control, IConstrainedLayout, ILookaheadPlacementHost
{
    protected abstract Control? LayoutChild { get; }

    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints) =>
        LayoutChild is { } child ? ConstrainedMeasure.Measure(child, constraints) : constraints.MinSize;

    protected override Size MeasureOverride(Size availableSize) =>
        LayoutChild is { } child ? ConstrainedMeasure.Measure(child, availableSize) : default;

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (LayoutChild is { } child)
        {
            LookaheadPlacement.ArrangeChild(this, child, new Rect(finalSize));
        }
        return finalSize;
    }

    protected override Size MeasureCore(Size availableSize) =>
        ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);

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
}

internal sealed class SharedContentPresenter : ContentPresenter, IConstrainedLayout, ILookaheadPlacementHost
{
    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
    {
        UpdateChild();
        return Child is { } child ? ConstrainedMeasure.Measure(child, constraints) : constraints.MinSize;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is { } child)
        {
            ConstrainedMeasure.Forget(child);
        }
        return base.MeasureOverride(availableSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (ConstrainedMeasure.ActualConstraints(this) == null)
        {
            return base.ArrangeOverride(finalSize);
        }
        if (Child is { } child)
        {
            LookaheadPlacement.ArrangeChild(this, child, new Rect(finalSize));
        }
        return finalSize;
    }

    protected override Size MeasureCore(Size availableSize) =>
        ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);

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
}
