using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Animation.Easings;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class LookaheadOptInTest
{
    private sealed class Probe : Control, ILookaheadLayoutNode
    {
        public LayoutConstraints? Target { get; private set; }
        public LayoutConstraints Actual { get; private set; }
        public IEnumerable<Control> LookaheadChildren => [];
        public Size MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
        {
            Target = constraints;
            return new Size(20, 10);
        }
        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            Actual = constraints;
            return new Size(20, 10);
        }
        public void ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds) { }
        protected override Size MeasureCore(Size availableSize)
            => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);
        protected override Size ArrangeOverride(Size finalSize) => finalSize;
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
    }

    private sealed class Fixture : IDisposable
    {
        public Window Window { get; }
        public Fixture(Control content, IFrameSource? clock = null)
        {
            Window = new AnimationTestWindow(clock) { Width = 360, Height = 240, Content = content };
            Window.Show();
            Layout();
        }
        public void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }
        public void Dispose() => Window.Close();
    }

    [Fact]
    public Task FullConstraintMeasure_PropagatesMinimaWithoutOpeningAPlan() => OnUi(() =>
    {
        var probe = new Probe();
        var box = new ConstraintBox
        {
            PropagateMinConstraints = true,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false,
            Children = { probe }
        };
        var parent = new Grid { Children = { box } };
        var constraints = new LayoutConstraints(120, 180, 80, 120);

        Assert.Equal(constraints.MinSize, ConstrainedMeasure.Measure(box, constraints));
        box.Arrange(new Rect(10, 20, constraints.MaxSize.Width, constraints.MaxSize.Height));

        Assert.Null(Lookahead.GetSnapshot(box));
        Assert.Null(Lookahead.GetSnapshot(probe));
        Assert.Null(probe.Target);
        Assert.Equal(constraints, probe.Actual);
        Assert.Same(parent, box.Parent);
    });

    [Fact]
    public Task ExplicitRootPropagatesNestedInsetsAndTracksChangesAtConstantSize() => OnUi(() =>
    {
        var leaf = new Probe { UseLayoutRounding = false };
        var size = new LookaheadSize
        {
            TargetSize = new Size(90, 50), Padding = new Thickness(3, 4),
            Child = leaf, UseLayoutRounding = false
        };
        var position = new LookaheadPosition { Padding = new Thickness(5, 7), Child = size, UseLayoutRounding = false };
        var host = new LookaheadRoot
        {
            Width = 110, Height = 84, Padding = new Thickness(10, 20, 0, 0),
            Child = position, UseLayoutRounding = false
        };
        using var fixture = new Fixture(host);
        var original = Lookahead.GetSnapshot(position)!;
        Assert.Equal(LayoutConstraints.Fixed(new Size(84, 42)), leaf.Target);
        Assert.Equal(leaf.Target, leaf.Actual);
        Assert.Equal(new Rect(18, 31, 84, 42), original.Results[leaf].Bounds);
        Assert.Equal(new Rect(3, 4, 84, 42), leaf.Bounds);
        size.Padding = new Thickness(3, 12, 3, 1);
        Assert.Null(Lookahead.GetSnapshot(position));
        fixture.Layout();
        Assert.Equal(LayoutConstraints.Fixed(new Size(84, 37)), leaf.Target);
        Assert.Equal(leaf.Target, leaf.Actual);
        Assert.Equal(new Rect(18, 39, 84, 37), Lookahead.GetSnapshot(position)!.Results[leaf].Bounds);
        Assert.Equal(new Rect(18, 31, 84, 42), original.Results[leaf].Bounds);
        Assert.Same(host, position.Parent);
    });

    [Fact]
    public Task InvalidInsetsFailBeforeRoundingCanEraseTheSign() => OnUi(() =>
    {
        var size = new LookaheadSize { Padding = new Thickness(-.1), UseLayoutRounding = true };
        Assert.Throws<ArgumentOutOfRangeException>("padding",
            () => new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(size, LayoutConstraints.AtMost(new Size(10, 20))));
        Assert.Throws<ArgumentOutOfRangeException>("padding", () => BoundsLayout.Padding(size.Padding));
    });

    [Fact]
    public Task RootlessControls_UseOrdinaryLayoutWithNoPrediction() => OnUi(() =>
    {
        var leaf = new Probe();
        var size = new LookaheadSize { TargetSize = new Size(90, 50), Child = leaf, UseLayoutRounding = false };
        var position = new LookaheadPosition { Child = size, UseLayoutRounding = false };
        var scroll = new LookaheadScrollViewport
        {
            Width = 140,
            Height = 70,
            CanVerticallyScroll = true,
            Child = new ConstraintBox { Height = 180, Children = { position }, UseLayoutRounding = false },
            UseLayoutRounding = false
        };
        var stack = new LookaheadStackPanel
        {
            Width = 200,
            Height = 120,
            Children = { scroll },
            UseLayoutRounding = false
        };

        var clock = new ManualFrameSource();
        using var fixture = new Fixture(new Border { Child = stack }, clock);
        Assert.Equal(new Size(90, 50), size.DesiredSize);
        size.TargetSize = new Size(120, 60);
        fixture.Layout();
        Assert.Equal(new Size(120, 60), size.DesiredSize);
        Assert.Equal(0, clock.PendingFrameCount);

        foreach (var control in new Control[] { stack, scroll, position, size, leaf })
        {
            Assert.Null(Lookahead.GetSnapshot(control));
            Assert.Null(Lookahead.TargetFor(control));
        }
        Assert.Null(leaf.Target);
        Assert.Equal(new Size(140, 70), scroll.Viewport);
        Assert.True(scroll.Extent.Height >= 180);
    });

    [Fact]
    public Task MountAndUnmount_OnlyAnExplicitRootSuppliesTargets() => OnUi(() =>
    {
        var box = new ConstraintBox
        {
            Width = 120,
            Height = 80,
            Children = { new Probe() },
            UseLayoutRounding = false
        };
        using var fixture = new Fixture(box);
        Assert.Null(Lookahead.GetSnapshot(box));

        fixture.Window.Content = null;
        fixture.Layout();
        Assert.Null(Lookahead.GetSnapshot(box));

        var root = new LookaheadRoot { Width = 240, Height = 160, Child = box, UseLayoutRounding = false };
        fixture.Window.Content = root;
        fixture.Layout();

        Assert.Same(root.Snapshot, Lookahead.GetSnapshot(box));
        Assert.Contains(box, root.Snapshot!.Results.Keys);
        Assert.NotNull(Lookahead.TargetFor(box.Children[0]));

        root.Child = null;
        fixture.Window.Content = box;
        fixture.Layout();
        Assert.Null(Lookahead.GetSnapshot(box));
        Assert.Null(Lookahead.TargetFor(box.Children[0]));
    });

    [Fact]
    public Task Stack_SizeAndPositionShareOneExplicitSnapshot() => OnUi(() =>
    {
        var clock = new ManualFrameSource();
        var spacer = new Border { Width = 1, Height = 20 };
        var size = new LookaheadSize
        {
            TargetSize = new Size(40, 30),
            AnimationSpec = new TweenSpec<Size>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing()),
            Child = new Probe(),
            HorizontalAlignment = HorizontalAlignment.Left,
            UseLayoutRounding = false
        };
        var position = new LookaheadPosition
        {
            AnimationSpec = new TweenSpec<Point>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing()),
            Child = size,
            HorizontalAlignment = HorizontalAlignment.Left,
            UseLayoutRounding = false
        };

        var stack = new LookaheadStackPanel
        {
            Width = 200,
            Children = { spacer, position },
            UseLayoutRounding = false
        };
        using var fixture = new Fixture(new LookaheadRoot { Child = stack }, clock);
        var snapshot = Lookahead.GetSnapshot(stack);
        var startSize = size.Bounds.Size;
        var startY = position.Bounds.Y;

        spacer.Height = 80;
        size.TargetSize = new Size(120, 70);
        fixture.Layout();
        var target = Lookahead.GetSnapshot(stack)!;
        var targetSize = target.Results[size].Bounds.Size;
        var targetY = target.Results[position].Bounds.Y;
        Assert.NotEqual(startSize, targetSize);
        Assert.NotEqual(startY, targetY);

        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        fixture.Layout();
        clock.AdvanceBy(TimeSpan.FromMilliseconds(50));
        fixture.Layout();

        Assert.Same(target, Lookahead.GetSnapshot(stack));
        Assert.InRange(size.Bounds.Width, startSize.Width + .01, targetSize.Width - .01);
        Assert.InRange(position.Bounds.Y, startY + .01, targetY - .01);
        Assert.Same(target, Lookahead.GetSnapshot(size));
        Assert.NotSame(snapshot, target);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(50));
        fixture.Layout();
        Assert.Equal(targetSize, size.Bounds.Size);
        Assert.Equal(targetY, position.Bounds.Y);
        Assert.Equal(0, clock.PendingFrameCount);
    });
}
