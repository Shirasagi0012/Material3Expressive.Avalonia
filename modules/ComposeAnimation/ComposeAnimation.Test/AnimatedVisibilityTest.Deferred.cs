using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public partial class AnimatedVisibilityTest
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public Task DeferredGestureHandsOffExactlyOnce(bool initial, bool commit) => OnUi(() =>
    {
        var state = new DeferredTransitionState<bool>(initial);
        using var root = new DeferredTransition<bool>(state);
        var host = Host();
        host.Source = VisibilitySource.From(root, x => x);
        var progress = .25;
        var reads = 0;
        var manual = host.MutableTransform = new((effects, size) =>
        {
            effects.Alpha = progress;
            effects.Offset = new Vector(size.Width * (1 - progress), 0);
        }) { OffsetVelocityProvider = () => { reads++; return new Vector(-200, 0); } };
        host.Enter += new SlideIn { InitialOffsetRatio = new Vector(1, 0), Spec = Tween<Vector>() };
        host.Exit += new SlideOut { TargetOffsetRatio = new Vector(1, 0), Spec = Tween<Vector>() };
        using var f = new Fixture(host);
        root.OnFrame(TimeSpan.Zero);
        state.Defer(!initial);
        f.Layout();
        var scope = host.Scope!;
        var motion = Layer(host).Motion!;
        Assert.True(host.IsContentPresent);
        Assert.Equal(initial, host.TargetVisible);
        Assert.Equal(.25, motion.Opacity);
        Assert.Equal(75, motion.SlideOffset.X);
        progress = .6;
        manual.Invalidate();
        f.Layout();
        Assert.Equal(.6, motion.Opacity);
        Assert.Equal(40, motion.SlideOffset.X);
        Assert.Equal(0, reads);

        var final = commit ? !initial : initial;
        state.AnimateTo(final);
        f.Layout();
        Assert.Same(scope, host.Scope);
        var offset = Assert.Single(scope.Transition.Animations
            .OfType<Transition<EnterExitState>.TransitionAnimationState<Vector>>());
        Assert.Equal(40, offset.Animation.InitialValue.X);
        Assert.Equal(-200, offset.Animation.InitialVelocity.X);
        Assert.Equal(.6, motion.Opacity);
        root.OnFrame(TimeSpan.FromMilliseconds(16));
        root.OnFrame(TimeSpan.FromMilliseconds(66));
        f.Layout();
        if (commit)
        {
            Assert.Equal(final ? .8 : .3, motion.Opacity, 6);
            Assert.Equal(final ? 20 : 70, motion.SlideOffset.X);
        }
        var halfway = offset.Animation;
        Layer(host).InvalidateMeasure();
        f.Layout();
        Assert.Same(halfway, offset.Animation);
        Assert.Equal(1, reads);
        root.OnFrame(TimeSpan.FromMilliseconds(1016));
        f.Layout();
        Assert.Equal(final, host.IsContentPresent);
        Assert.Equal(final, root.CurrentState);
    });

    [Fact]
    public Task ManualTakeoverUsesDesktopPlacementAndReleasesTheDisplayedValue() => OnUi(() =>
    {
        var state = new DeferredTransitionState<bool>(true);
        using var root = new DeferredTransition<bool>(state);
        var host = Host();
        host.Source = VisibilitySource.From(root, x => x);
        var alpha = .25;
        var manual = host.MutableTransform = new((effects, _) => effects.Alpha = alpha);
        using var f = new Fixture(host);
        state.AnimateTo(false);
        f.Layout();
        root.OnFrame(TimeSpan.Zero);
        root.OnFrame(TimeSpan.FromMilliseconds(40));
        f.Layout();
        var motion = Layer(host).Motion!;
        Assert.Equal(.6, motion.Opacity, 5);

        // Desktop calls startCatchUp before combinedSlide evaluates the new block.
        // At frame 7 in visibility-transform.dynamic.interrupt the raw channel is
        // .6 yet the composited blue box already has the requested .25 alpha.
        state.Defer(true);
        f.Layout();
        Assert.Equal(.25, motion.Opacity);
        root.OnFrame(TimeSpan.FromMilliseconds(56));
        f.Layout();
        Assert.Equal(.25, motion.Opacity);
        alpha = .625;
        manual.Invalidate();
        f.Layout();
        state.AnimateTo(true);
        f.Layout();
        Assert.Equal(.625, motion.Opacity);
        root.OnFrame(TimeSpan.FromMilliseconds(72));
        f.Layout();
        Assert.InRange(motion.Opacity, .63, .99);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task InterruptedManualExitReversesFromTheDisplayedScale(bool repeatedPreview) => OnUi(() =>
    {
        var state = new DeferredTransitionState<bool>(true);
        using var root = new DeferredTransition<bool>(state);
        var host = Host();
        host.Source = VisibilitySource.From(root, x => x);
        if (!repeatedPreview)
            host.Exit += new ScaleOut { TargetScale = 0, Spec = Tween<double>() };
        var reads = 0;
        var manual = host.MutableTransform = new((effects, _) => effects.Scale = .8)
            { OffsetVelocityProvider = () => { reads++; return null; } };
        using var f = new Fixture(host);
        state.Defer(false);
        f.Layout();
        var motion = Layer(host).Motion!;
        Assert.Equal(.8, motion.Scale, 6);
        state.AnimateTo(false);
        f.Layout();
        root.OnFrame(TimeSpan.Zero);
        root.OnFrame(TimeSpan.FromMilliseconds(50));
        f.Layout();
        var interrupted = repeatedPreview ? .8 : .4;
        Assert.Equal(interrupted, motion.Scale, 6);
        if (repeatedPreview)
        {
            manual.Update((effects, _) => effects.Alpha = .5);
            state.Defer(true);
            f.Layout();
            Assert.Equal(.5, motion.Opacity);
            Assert.Equal(interrupted, motion.Scale, 6);
        }
        state.AnimateTo(true);
        f.Layout();
        Assert.Equal(interrupted, motion.Scale, 6);
        Assert.Equal(repeatedPreview ? 2 : 1, reads);
        root.OnFrame(TimeSpan.FromMilliseconds(100));
        f.Layout();
        Assert.InRange(motion.Scale, interrupted + .01, .9999);
        root.OnFrame(TimeSpan.FromSeconds(1));
        f.Layout();
        Assert.Equal(1, motion.Scale);
        Assert.True(host.IsIdle);
    });

    [Fact]
    public Task ManualOnlyEffectsKeepTheirValuesAndEstimateVelocityUntilCommit() => OnUi(() =>
    {
        var state = new DeferredTransitionState<bool>(false);
        using var root = new DeferredTransition<bool>(state);
        var host = Host();
        host.Enter = EnterTransition.None;
        host.Exit = ExitTransition.None;
        host.Source = VisibilitySource.From(root, x => x);
        var manual = host.MutableTransform = new((effects, _) =>
        {
            effects.Alpha = .5;
            effects.Offset = new Vector(20, 10);
            effects.Scale = .5;
            effects.Veil = Color.FromUInt32(0x80000000);
            effects.TransformOrigin = RelativePoint.TopLeft;
        }) { VeilMatchParentSize = true };
        using var f = new Fixture(host);
        manual.Invalidate(100);
        state.Defer(true);
        f.Layout();
        manual.Update((effects, _) =>
        {
            effects.Offset = new Vector(10, 5);
            effects.Scale = .6;
        }, 120);
        f.Layout();
        var motion = Layer(host).Motion!;
        Assert.Equal(.5, motion.Opacity);
        Assert.True(motion.VeilMatchesParent);
        Assert.Equal(128, motion.Veil.A);
        Assert.Equal(new Point(0, 0), motion.TransformOrigin);

        state.AnimateTo(true);
        f.Layout();
        var animations = host.Scope!.Transition.Animations;
        var offset = Assert.Single(animations.OfType<Transition<EnterExitState>.TransitionAnimationState<Vector>>());
        var scale = animations.OfType<Transition<EnterExitState>.TransitionAnimationState<double>>()
            .Single(a => a.Label.EndsWith(" scale", StringComparison.Ordinal));
        Assert.Equal(new Vector(-500, -250), offset.Animation.InitialVelocity);
        Assert.Equal(5, scale.Animation.InitialVelocity, 4);
        Assert.Equal(.6, motion.Scale);
        Assert.Equal(128, motion.Veil.A);
        root.OnFrame(TimeSpan.Zero);
        root.OnFrame(TimeSpan.FromSeconds(1));
        f.Layout();
        Assert.Equal(1, motion.Scale);
        Assert.Equal(0, motion.Veil.A);
        Assert.Equal(new Vector(), motion.SlideOffset);
        Assert.Equal(new Point(.5, .5), motion.TransformOrigin);
        Assert.True(host.IsIdle);
    });
}
