using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class LookaheadNestedBoundsTest
{
    private static AnimatedBounds Card(Control child, Size? size) => new()
    {
        Child = child, TargetSize = size, UseLayoutRounding = false,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        BoundsTransform = new BoundsTransform
        {
            Spec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing())
        }
    };

    private sealed class Fixture : IDisposable
    {
        public Window Window { get; }
        public ManualFrameSource Frames { get; } = new();

        public Fixture(Control content)
        {
            Window = new AnimationTestWindow(Frames) { Content = content, Width = 500, Height = 400 };
            Window.Show();
            Layout();
        }

        public void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Step(int ms)
        {
            Frames.AdvanceBy(TimeSpan.FromMilliseconds(ms));
            Layout();
        }

        public void Dispose() => Window.Close();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task PositionChanges_OnlyRebuildTheirOwnViewport(bool outerMoves, bool innerMoves) => OnUi(() =>
    {
        var inner = Card(new LookaheadBoundary { Child = new Border() }, new Size(60, 30));
        var innerBox = new ConstraintBox { Width = 200, Height = 100, Children = { inner }, UseLayoutRounding = false };
        var innerRoot = new LookaheadRoot { Child = innerBox };
        var native = new Grid { Width = 200, Height = 100, Children = { innerRoot } };
        var boundary = new LookaheadBoundary { Child = native, UseLayoutRounding = false };
        var outer = Card(boundary, new Size(200, 100));
        var outerBox = new ConstraintBox { Width = 400, Height = 300, Children = { outer }, UseLayoutRounding = false };
        var outerRoot = new LookaheadRoot { Child = outerBox, Width = 400, Height = 300 };
        using var f = new Fixture(outerRoot);
        var beforeOuter = Lookahead.GetSnapshot(outer)!;
        var beforeInner = Lookahead.GetSnapshot(inner)!;
        Assert.Same(outerRoot, beforeOuter.Root);
        Assert.Same(innerRoot, beforeInner.Root);
        Assert.False(beforeOuter.Results.ContainsKey(inner));
        Assert.False(beforeInner.Results.ContainsKey(outer));
        if (outerMoves)
        {
            outer.HorizontalAlignment = HorizontalAlignment.Right;
        }

        if (innerMoves)
        {
            inner.HorizontalAlignment = HorizontalAlignment.Right;
        }

        f.Layout();
        var outerTarget = Lookahead.GetSnapshot(outer)!;
        var innerTarget = Lookahead.GetSnapshot(inner)!;
        Assert.Equal(outerMoves, !ReferenceEquals(beforeOuter, outerTarget));
        Assert.Equal(innerMoves, !ReferenceEquals(beforeInner, innerTarget));
        f.Step(16);
        f.Step(50);
        Assert.Equal(outerMoves, outer.IsRunning);
        Assert.Equal(innerMoves, inner.IsRunning);
        Assert.Same(outerTarget, Lookahead.GetSnapshot(outer));
        Assert.Same(innerTarget, Lookahead.GetSnapshot(inner));
        Assert.Equal(new Size(200, 100), native.Bounds.Size);
        f.Step(50);
        Assert.False(outer.IsRunning);
        Assert.False(inner.IsRunning);
        Assert.Equal(0, f.Frames.PendingFrameCount);
    });

    [Fact]
    public Task OuterTargetConstraintChange_UpdatesInnerOnceBeforeOuterSamples() => OnUi(() =>
    {
        var inner = Card(new LookaheadTextBlock { Text = "inner" }, new Size(60, 30));
        inner.HorizontalAlignment = HorizontalAlignment.Right;
        var innerBox = new ConstraintBox { Children = { inner }, UseLayoutRounding = false };
        var native = new Grid { Children = { new LookaheadRoot { Child = innerBox } } };
        var outer = Card(new LookaheadBoundary { Child = native }, new Size(200, 100));
        using var f = new Fixture(new LookaheadRoot { Child = outer });
        var oldInner = Lookahead.GetSnapshot(inner)!;
        outer.TargetSize = new Size(300, 160);
        f.Layout();
        var outerTarget = Lookahead.GetSnapshot(outer)!;
        var innerTarget = Lookahead.GetSnapshot(inner)!;
        Assert.NotSame(oldInner, innerTarget);
        Assert.Equal(new Size(300, 160), native.Bounds.Size);
        Assert.Equal(240, innerTarget.Results[inner].Bounds.X);
        f.Step(16);
        f.Step(50);
        Assert.Same(innerTarget, Lookahead.GetSnapshot(inner));
        Assert.Same(outerTarget, Lookahead.GetSnapshot(outer));
        Assert.Equal(new Size(300, 160), native.Bounds.Size);
        Assert.True(inner.IsRunning);
        Assert.True(outer.IsRunning);
    });

    [Fact]
    public Task InnerContentAndItsViewport_AreSeparateInputsToTheOuterLayout() => OnUi(() =>
    {
        var inner = Card(new LookaheadTextBlock { Text = "inner" }, new Size(60, 30));
        var innerBox = new ConstraintBox { Children = { inner }, UseLayoutRounding = false };
        var viewport = new LookaheadRoot { Width = 180, Height = 100, Child = innerBox };
        var outer = Card(new LookaheadBoundary { Child = viewport }, null);
        using var f = new Fixture(new LookaheadRoot { Child = outer });
        var beforeOuter = Lookahead.GetSnapshot(outer)!;
        var beforeInner = viewport.Snapshot!;
        inner.TargetSize = new Size(120, 80);
        f.Layout();
        Assert.NotSame(beforeInner, viewport.Snapshot);
        Assert.Equal(new Size(120, 80), viewport.Snapshot!.Results[inner].MeasuredSize);
        Assert.Equal(new Size(180, 100), Lookahead.TargetFor(outer)!.MeasuredSize);
        f.Step(16);
        f.Step(50);
        Assert.True(inner.IsRunning);
        Assert.False(outer.IsRunning);
        Assert.Equal(beforeOuter.Results[outer].Bounds, outer.Bounds);

        viewport.Width = 220;
        f.Layout();
        var resized = Lookahead.GetSnapshot(outer)!;
        Assert.NotSame(beforeOuter, resized);
        Assert.Equal(new Size(220, 100), resized.Results[outer].MeasuredSize);
        f.Step(16);
        f.Step(50);
        Assert.True(outer.IsRunning);
        Assert.Same(resized, Lookahead.GetSnapshot(outer));
        f.Step(50);
        Assert.Equal(resized.Results[outer].Bounds, outer.Bounds);
        Assert.Equal(0, f.Frames.PendingFrameCount);
    });
}
