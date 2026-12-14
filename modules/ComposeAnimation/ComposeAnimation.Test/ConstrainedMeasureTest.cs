using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation.Test;

public sealed class ConstrainedMeasureTest
{
    // A native component can honor full constraints without predicting any layout.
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
    public Task NativeComponent_ReceivesMinimaWithoutNeedingToPredictOrBuildASnapshot() => OnUi(() =>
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
        Assert.Null(Lookahead.GetSnapshot(outer));
        Assert.Null(Lookahead.GetSnapshot(content));

        var before = content.MeasureCount;
        var builder = new LookaheadLayoutBuilder(new LookaheadRoot().Context);
        var request = LayoutConstraints.AtMost(available);
        Assert.Throws<NotSupportedException>(() => builder.Measure(content, request));
        Assert.Throws<NotSupportedException>(() => builder.MeasureChild(content, request));
        Assert.Equal(before, content.MeasureCount);
        Assert.Equal(new Size(40, 60), content.DesiredSize);

        outer.Children.Clear();
        var boundary = new LookaheadBoundary { Child = content };
        var root = new LookaheadRoot { Child = boundary };
        root.Measure(available);
        root.Arrange(new Rect(available));
        Assert.Equal(new Size(40, 16), Lookahead.TargetFor(boundary)!.MeasuredSize);
        Assert.Null(Lookahead.GetSnapshot(content));
    });

    [Theory]
    [InlineData(true, 80, 32)]
    [InlineData(false, 110, 55)]
    public Task AnOversizedOpaqueLeaf_MatchesItsNativeSizingContract(
        bool honorsConstraints, double width, double height) => OnUi(() =>
    {
        Control child = honorsConstraints ? new NativeContent() : new Border();
        child.Width = 110;
        child.Height = 55;
        child.UseLayoutRounding = false;
        var root = new LookaheadRoot { Child = child, UseLayoutRounding = false };
        var viewport = new Size(80, 32);

        root.Measure(viewport);
        root.Arrange(new Rect(viewport));

        Assert.Equal(new Size(width, height), child.Bounds.Size);
        Assert.Equal(child.Bounds, Lookahead.TargetFor(child)!.Bounds);
    });

    [Fact]
    public Task AFixedNativeChild_CanBeOpaqueWithoutGainingPredictiveCapabilities() => OnUi(() =>
    {
        var content = new NativeContent { Width = 40, Height = 18 };
        var available = new Size(200, 100);
        var request = LayoutConstraints.AtMost(available);
        var builder = new LookaheadLayoutBuilder(new LookaheadRoot().Context);
        Assert.Throws<NotSupportedException>(() => builder.Measure(content, request));
        Assert.Throws<NotSupportedException>(() => builder.MeasureChild(content, LayoutConstraints.Fixed(available)));
        Assert.Equal(new Size(40, 18), builder.MeasureChild(content, request));
        builder.Place(content, new Rect(available));
        var snapshot = builder.Build(1, available);
        Assert.Equal(LayoutConstraints.Fixed(new Size(40, 18)), snapshot.Results[content].Constraints);
        Assert.Equal(0, content.MeasureCount);
        Assert.Null(Lookahead.GetSnapshot(content));
    });
}
