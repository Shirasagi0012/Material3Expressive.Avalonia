using Avalonia;
using Avalonia.Controls;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class BoundsMotionTest
{
    private static readonly Rect Start = new(4, 8, 60, 20);
    private static readonly Rect End = new(204, 40, 180, 80);
    private static readonly Rect Half = new(104, 24, 120, 50);

    private sealed class OwnerPanel : Panel
    {
        private readonly TweenSpec<Rect> spec = BoundsMotionFixture.Linear();

        internal BoundsMotion Motion { get; }
        internal Rect Target { get; set; } = Start;

        internal OwnerPanel()
        {
            Motion = new BoundsMotion(this);
            Children.Add(new Border());
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Children[0].Arrange(Motion.Approach(Target, spec));
            return finalSize;
        }
    }

    [Fact]
    public Task DefaultInvalidationMovesRealContentWithNoFurtherChangesToThePanel() => OnUi(() =>
    {
        var panel = new OwnerPanel();
        using var motion = panel.Motion;
        using var scene = new BoundsMotionFixture(panel);
        Assert.Equal(Start, panel.Children[0].Bounds);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();

        panel.Target = End;
        panel.InvalidateArrange();
        scene.Layout();
        Assert.Equal(Start, panel.Children[0].Bounds);
        scene.Step(16);
        scene.Step(100);
        Assert.True(motion.IsRunning);
        Assert.Equal(Half, motion.Value);
        Assert.Equal(Half, panel.Children[0].Bounds);
        scene.Step(100);
        Assert.Equal(End, panel.Children[0].Bounds);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();
    });

    [Fact]
    public Task RetargetingContinuesFromTheDisplayedValueAndOnlyTheNewDestinationWins() => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        var spec = BoundsMotionFixture.Linear();
        var redirected = new Rect(310, 52, 80, 60);

        Assert.Equal(Start, motion.Approach(Start, spec));
        Assert.Equal(Start, motion.Approach(End, spec));
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(Half, motion.Approach(redirected, spec));
        scene.Step(50);
        Assert.InRange(motion.Value!.Value.X, Half.X + 1, redirected.X - 1);
        scene.Step(300);
        Assert.Equal(redirected, motion.Value);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();
    });

    [Fact]
    public Task ResetAndDisposeCancelPendingInvalidations() => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        var invalidated = false;
        using var motion = new BoundsMotion(owner, () => invalidated = true);
        var spec = BoundsMotionFixture.Linear();

        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        scene.Step(16);
        invalidated = false;
        scene.Step(100);
        Assert.True(invalidated);
        motion.Reset();
        scene.Layout();
        Assert.Null(motion.Value);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();

        Assert.Equal(Half, motion.Approach(Half, spec));
        motion.Approach(End, spec);
        motion.Dispose();
        invalidated = false;
        scene.Step(480);
        Assert.False(invalidated);
        scene.AssertIdle();
    });

    [Fact]
    public Task SnapToTheInFlightTargetFinishesImmediatelyAndSeedsTheNextRun() => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        var spec = BoundsMotionFixture.Linear();
        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(Half, motion.Value);

        Assert.Equal(End, motion.SnapTo(End));
        Assert.Equal(End, motion.Value);
        Assert.False(motion.IsRunning);
        Assert.Equal(End, motion.Approach(End, spec));
        scene.AssertIdle();

        Assert.Equal(End, motion.Approach(Start, spec));
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(Half, motion.Value);
        scene.Step(100);
        Assert.Equal(Start, motion.Value);
        scene.AssertIdle();
    });

    [Fact]
    public Task SnappingToADifferentDestinationStopsTheOldTrajectory() => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        var spec = BoundsMotionFixture.Linear();
        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(50);

        var direct = new Rect(11, 20, 80, 12);
        Assert.Equal(direct, motion.SnapTo(direct));
        scene.AssertIdle();
        scene.Step(300);
        Assert.Equal(direct, motion.Value);
        Assert.Equal(direct, motion.Approach(End, spec));
        scene.Step(16);
        scene.Step(200);
        Assert.Equal(End, motion.Value);
        scene.AssertIdle();
    });

    [Fact]
    public Task DetachingAnOwnerForgetsItsLocalCoordinatesEvenOnImmediateRemount() => OnUi(() =>
    {
        var owner = new Border();
        var panel = new Grid { Children = { owner } };
        using var scene = new BoundsMotionFixture(panel);
        using var motion = new BoundsMotion(owner);
        var spec = BoundsMotionFixture.Linear();
        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(60);
        panel.Children.Remove(owner);
        Assert.Null(motion.Value);
        Assert.Equal(End, motion.SnapTo(End));
        Assert.Null(motion.Value);
        Assert.Equal(Half, motion.Approach(Half, spec));
        Assert.Null(motion.Value);

        panel.Children.Add(owner);
        var first = new Rect(0, 0, 10, 10);
        Assert.Equal(first, motion.Approach(first, spec));
        scene.Step(300);
        Assert.Equal(first, motion.Value);
        scene.AssertIdle();

        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(200);
        Assert.Equal(End, motion.Value);
        scene.AssertIdle();
    });

    [Fact]
    public Task ANewAncestorScopePreservesSpringVelocityWithoutChangingTheVisualParent() => OnUi(() =>
    {
        var owner = new Border();
        var sibling = new Border();
        var parent = new BoundsMotionFixture.LogicalHost { Children = { owner } };
        using var scene = new BoundsMotionFixture(new Grid { Children = { parent, sibling } });
        using var motion = new BoundsMotion(owner);
        using var uninterrupted = new BoundsMotion(sibling);
        var detached = false;
        owner.DetachedFromVisualTree += (_, _) => detached = true;
        var spec = new SpringSpec<Rect>(dampingRatio: 0.8, stiffness: 400);
        uninterrupted.Approach(Start, spec);
        uninterrupted.Approach(End, spec);
        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        var oldScope = AnimationScope.Get(owner);
        scene.Step(16);
        scene.Step(60);
        var before = motion.Value!.Value;

        // Rebind inheritance while keeping the same local coordinate system.
        AnimationScope.Get(parent);
        parent.RemoveLogical(owner);
        parent.AddLogical(owner);
        scene.Step(16);
        Assert.False(detached);
        Assert.NotSame(oldScope, AnimationScope.Get(owner));
        Assert.True(motion.Value!.Value.Left > before.Left);
        Assert.Equal(uninterrupted.Value!.Value.Left, motion.Value.Value.Left, 6);
        Assert.Equal(uninterrupted.Value.Value.Width, motion.Value.Value.Width, 6);

        scene.Step(2500);
        Assert.Equal(End, motion.Value);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();
    });

    [Fact]
    public Task LogicalOnlyRemovalCanSettleBeforeReattachmentWithoutAnotherScopeRequest() => OnUi(() =>
    {
        var owner = new Border();
        var parent = new BoundsMotionFixture.LogicalHost { Children = { owner } };
        using var scene = new BoundsMotionFixture(parent);
        AnimationScope.Get(parent);
        using var motion = new BoundsMotion(owner);
        var spec = BoundsMotionFixture.Linear();
        motion.Approach(Start, spec);
        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(60);

        parent.RemoveLogical(owner);
        scene.Layout();
        scene.Step(16);
        scene.Step(300);
        Assert.Equal(End, motion.Value);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();

        parent.AddLogical(owner);
        scene.Layout();
        scene.AssertIdle();
        Assert.Equal(End, motion.Approach(Start, spec));
        scene.Step(16);
        scene.Step(200);
        Assert.Equal(Start, motion.Value);
        scene.AssertIdle();
    });

    [Theory]
    [InlineData(double.NaN, 40)]
    [InlineData(double.PositiveInfinity, 40)]
    [InlineData(0, -1)]
    [InlineData(0, double.PositiveInfinity)]
    public Task InvalidTargetsLeaveTheLastValidPlacementIntact(double x, double width) => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        Assert.Equal(Start, motion.Approach(Start));
        var invalid = new Rect(x, 0, width, 20);
        Assert.ThrowsAny<ArgumentException>(() => motion.Approach(invalid));
        Assert.ThrowsAny<ArgumentException>(() => motion.SnapTo(invalid));
        Assert.Equal(Start, motion.Value);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();
    });
}
