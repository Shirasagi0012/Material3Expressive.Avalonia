using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation.Test;

public sealed class ConstrainedMeasureTest
{
    private sealed class NativeContent : Control, IConstrainedLayout
    {
        public int MeasureCount { get; private set; }

        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            MeasureCount++;
            return constraints.Constrain(new Size(40, 16));
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            MeasureCount++;
            return new Size(40, 16).Constrain(availableSize);
        }

        protected override Size MeasureCore(Size availableSize) =>
            ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
                ? desired
                : base.MeasureCore(availableSize);

        protected override void ArrangeCore(Rect slot)
        {
            if (ConstrainedMeasure.TryArrangeCore(this, slot, ArrangeOverride, out var bounds))
            {
                Bounds = bounds;
            }
            else
            {
                base.ArrangeCore(slot);
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ConstrainedMeasure.Forget(this);
            base.OnDetachedFromVisualTree(e);
        }
    }

    [Fact]
    public Task NativeComponent_ReceivesMinimaFromConstraintBox_AndReturnsToNativeMeasure() => OnUi(() =>
    {
        var content = new NativeContent();
        var outer = new ConstraintBox
        {
            Children = { content },
            PropagateMinConstraints = true,
            MinHeight = 60
        };
        var available = new Size(200, 100);
        outer.Measure(available);
        Assert.Equal(new Size(40, 60), content.DesiredSize);

        var before = content.MeasureCount;
        Assert.Equal(new Size(40, 16), ConstrainedMeasure.Measure(content, available));
        Assert.Equal(before + 1, content.MeasureCount);
        Assert.Throws<NotSupportedException>(() =>
            ConstrainedMeasure.MeasureChild(new Border(), LayoutConstraints.Fixed(available)));
    });
}
