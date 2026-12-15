using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public partial class AnimatedContentTest
{
    private static AnimatedContent Pages<T>(Transition<T> transition) => new()
    {
        Source = ContentSource.From(transition),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        ContentTemplate = new BuildTemplate(s => new Border { Width = ((Keyed)s!).Width, Height = 32 }),
        ContentKeySelector = s => ((Keyed)s!).Id,
        ContentTransform = new ContentTransform(
            new FadeIn { Spec = Tween<double>() }, new FadeOut { Spec = Tween<double>() }, 0, null)
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeferredPagePreparesWithoutResizingAndHandsOffTheSameSlot(bool commit) => OnUi(() =>
    {
        var first = new Keyed(1, 40);
        var second = new Keyed(2, 120);
        var state = new DeferredTransitionState<Keyed>(first);
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        var requests = new List<(object?, object?)>();
        host.TransitionSpec = scope =>
        {
            requests.Add((scope.InitialState, scope.TargetState));
            return host.ContentTransform!;
        };
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        f.Layout();
        var current = Assert.Single(Slots(host));
        requests.Clear();

        state.Defer(second);
        f.Layout();
        Assert.Equal(2, host.VisibleSlotCount);
        Assert.False(host.IsIdle);
        Assert.Same(first, host.TargetContent);
        Assert.Same(current.Scope, host.TargetScope);
        Assert.Equal(40, host.DesiredSize.Width);
        Assert.Equal(40, host.TargetContentSize.Width);
        var preview = host.SlotFor(second)!;
        Assert.Same(second, preview.State);
        Assert.Equal(120, preview.DesiredSize.Width);
        Assert.Equal(0, preview.Layer.Motion!.Opacity);
        Assert.Equal(1, current.Layer.Motion!.Opacity);
        Assert.Contains((first, second), requests);
        Assert.DoesNotContain((first, first), requests);
        Assert.Equal(new[] { current, preview }, Slots(host));

        var target = commit ? second : first;
        state.AnimateTo(target);
        f.Layout();
        var chosen = commit ? preview : current;
        Assert.Same(chosen.Scope, host.TargetScope);
        parent.OnFrame(TimeSpan.FromMilliseconds(16));
        parent.OnFrame(TimeSpan.FromMilliseconds(66));
        f.Layout();
        if (commit)
        {
            Assert.Equal(120, host.DesiredSize.Width);
            Assert.Equal(.5, preview.Layer.Motion!.Opacity, 5);
            Assert.Equal(.5, current.Layer.Motion!.Opacity, 5);
        }
        parent.OnFrame(TimeSpan.FromMilliseconds(1016));
        f.Layout();
        Assert.Same(chosen, Assert.Single(Slots(host)));
        Assert.Equal(target.Width, host.DesiredSize.Width);
        Assert.Equal(1, chosen.Layer.Motion!.Opacity);
        Assert.True(host.IsIdle);
    });

    [Fact]
    public Task DeferredReplacementRespectsContentKeysAndRetainsPreviousPreviewsUntilSettled() => OnUi(() =>
    {
        var first = new Keyed(1, 40);
        var second = new Keyed(2, 120);
        var third = new Keyed(3, 60);
        var state = new DeferredTransitionState<Keyed>(first);
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        state.Defer(new Keyed(1, 100));
        f.Layout();
        Assert.Same(first, Assert.Single(Slots(host)).State);
        Assert.False(host.IsIdle);
        state.Defer(second);
        f.Layout();
        var prepared = Assert.IsType<ContentSlot>(host.SlotFor(second));
        state.Defer(new Keyed(2, 70));
        f.Layout();
        Assert.Same(prepared, host.SlotFor(second));
        Assert.Equal(70, prepared.DesiredSize.Width);
        state.Defer(third);
        f.Layout();
        Assert.Equal(3, host.VisibleSlotCount);
        Assert.Same(prepared, host.SlotFor(second));
        Assert.Equal(40, host.DesiredSize.Width);
        state.AnimateTo(third);
        f.Layout();
        parent.OnFrame(TimeSpan.FromMilliseconds(16));
        parent.OnFrame(TimeSpan.FromMilliseconds(1016));
        f.Layout();
        Assert.Same(third, Assert.Single(Slots(host)).State);
        Assert.Null(prepared.Scope);
        Assert.True(host.IsIdle);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PageInterruptionKeepsTheCorrectExitForEachPage(bool preview) => OnUi(() =>
    {
        var a = new Keyed(1, 40);
        var b = new Keyed(2, 80);
        var c = new Keyed(3, 60);
        var state = new DeferredTransitionState<Keyed>(a);
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        var ab = new FadeOut { Spec = Tween<double>(100) };
        var ac = new FadeOut { Spec = Tween<double>(500) };
        var ba = new FadeOut { Spec = Tween<double>(800) };
        var bc = new FadeOut { Spec = Tween<double>(600) };
        host.TransitionSpec = scope =>
        {
            ExitTransition exit = scope.IsTransitioningTo(a, b) ? ab :
                scope.IsTransitioningTo(a, c) ? ac :
                scope.IsTransitioningTo(b, a) ? ba :
                scope.IsTransitioningTo(b, c) ? bc : ExitTransition.None;
            return new FadeIn { Spec = Tween<double>() }.TogetherWith(exit).Using(null);
        };
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        if (preview) state.Defer(b);
        else state.AnimateTo(b);
        f.Layout();
        parent.OnFrame(TimeSpan.FromMilliseconds(16));
        f.Layout();
        state.AnimateTo(c);
        f.Layout();
        Assert.Same(preview ? ac : ab, host.SlotFor(a)!.Exit);
        Assert.Same(preview ? ba : bc, host.SlotFor(b)!.Exit);
        parent.OnFrame(TimeSpan.FromMilliseconds(32));
        parent.OnFrame(TimeSpan.FromMilliseconds(2032));
        f.Layout();
        Assert.Same(c, Assert.Single(Slots(host)).State);
        Assert.True(host.IsIdle);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ContentGestureHandsOffSeparatePageValuesAndVelocities(bool commit) => OnUi(() =>
    {
        var first = new Keyed(1, 40);
        var second = new Keyed(2, 120);
        var state = new DeferredTransitionState<Keyed>(first);
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        host.ContentTransform!.Enter += new SlideIn { InitialOffsetRatio = new Vector(1, 0), Spec = Tween<Vector>() };
        host.ContentTransform.Exit += new SlideOut { TargetOffsetRatio = new Vector(-1, 0), Spec = Tween<Vector>() };
        var fraction = .25;
        var requestCount = 0;
        var gesture = new MutableContentTransform
        {
            Initial = new((effect, size) =>
            {
                effect.Alpha = 1 - fraction;
                effect.Offset = new Vector(-size.Width * fraction, 0);
            }) { OffsetVelocityProvider = () => new Vector(-200, 0) },
            Target = new((effect, size) =>
            {
                effect.Alpha = fraction;
                effect.Offset = new Vector(size.Width * (1 - fraction), 0);
            }) { OffsetVelocityProvider = () => new Vector(-600, 0) }
        };
        host.MutableTransformSpec = scope =>
        {
            requestCount++;
            Assert.True(scope.IsTransitioningTo(first, second));
            return gesture;
        };
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        state.Defer(first with { Width = 100 });
        f.Layout();
        Assert.Equal(0, requestCount);
        state.Defer(second);
        f.Layout();
        var a = host.SlotFor(first)!;
        var b = host.SlotFor(second)!;
        Assert.Equal(.75, a.Layer.Motion!.Opacity);
        Assert.Equal(.25, b.Layer.Motion!.Opacity);
        Assert.Equal(-10, a.Layer.Motion.SlideOffset.X);
        Assert.Equal(90, b.Layer.Motion.SlideOffset.X);
        fraction = .625;
        gesture.Invalidate();
        f.Layout();
        Assert.Equal(-25, a.Layer.Motion.SlideOffset.X);
        Assert.Equal(45, b.Layer.Motion.SlideOffset.X);

        state.AnimateTo(commit ? second : first);
        f.Layout();
        Assert.Equal(1, requestCount);
        Assert.Equal(.375, a.Layer.Motion.Opacity);
        Assert.Equal(.625, b.Layer.Motion.Opacity);
        static double Velocity(ContentSlot slot) => Assert.Single(slot.Scope!.Transition.Animations
            .OfType<Transition<EnterExitState>.TransitionAnimationState<Vector>>()).Animation.InitialVelocity.X;
        Assert.Equal(-200, Velocity(a));
        Assert.Equal(-600, Velocity(b));
        parent.OnFrame(TimeSpan.FromMilliseconds(16));
        parent.OnFrame(TimeSpan.FromMilliseconds(1016));
        f.Layout();
        Assert.Same(commit ? b : a, Assert.Single(Slots(host)));
        Assert.True(host.IsIdle);
    });

    [Fact]
    public Task DeferredReturnStartsAtTheDisposedPagesActualExitBoundary() => OnUi(() =>
    {
        var first = new Keyed(1, 48);
        var second = new Keyed(2, 88);
        var state = new DeferredTransitionState<Keyed>(first);
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        host.ContentTransform = new SlideIn { InitialOffsetRatio = new Vector(1, 0), Spec = Tween<Vector>(640) }
            .TogetherWith(new SlideOut { TargetOffsetRatio = new Vector(-1, 0), Spec = Tween<Vector>(96) })
            .Using(null);
        host.MutableTransformSpec = _ => new MutableContentTransform
        {
            Initial = new((_, _) => { }),
            Target = new((_, _) => { })
        };
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        var old = Assert.Single(Slots(host));
        var original = old.Scope!;
        state.AnimateTo(second);
        f.Layout();
        parent.OnFrame(TimeSpan.FromMilliseconds(48));
        parent.OnFrame(TimeSpan.FromMilliseconds(160));
        f.Layout();
        Assert.True(original.IsDisposed);
        Assert.Null(old.Presenter.Child);
        Assert.Null(host.SlotFor(first));
        Assert.Same(second, Assert.Single(Slots(host)).State);

        state.Defer(first);
        f.Layout();
        var restored = host.SlotFor(first)!;
        Assert.NotSame(old, restored);
        Assert.NotSame(original, restored.Scope);
        Assert.Equal(EnterExitState.PostExit, restored.Scope!.Transition.CurrentState);
        Assert.Equal(-48, restored.Layer.Motion!.SlideOffset.X);
        parent.OnFrame(TimeSpan.FromMilliseconds(224));
        f.Layout();
        Assert.InRange(restored.Layer.Motion.SlideOffset.X, -47, -1);

        state.AnimateTo(first);
        f.Layout();
        var incoming = host.SlotFor(first)!.Layer.Motion!.SlideOffset;
        parent.OnFrame(TimeSpan.FromMilliseconds(240));
        f.Layout();
        Assert.InRange(host.SlotFor(first)!.Layer.Motion!.SlideOffset.X, incoming.X - 1, incoming.X + 1);
        parent.OnFrame(TimeSpan.FromMilliseconds(2240));
        f.Layout();
        Assert.Same(first, Assert.Single(Slots(host)).State);
        Assert.True(host.IsIdle);
    });

    [Fact]
    public Task DeferredRapidChangesDropOlderSlotsAndReleaseRemainingContentAtRest() => OnUi(() =>
    {
        var state = new DeferredTransitionState<Keyed>(new Keyed(0, 48));
        using var parent = new DeferredTransition<Keyed>(state);
        var host = Pages(parent);
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        var first = Assert.Single(Slots(host));
        for (var id = 1; id <= 5; ++id)
        {
            state.AnimateTo(new Keyed(id, 48));
            f.Layout();
            parent.OnFrame(TimeSpan.FromMilliseconds(16 * id));
            f.Layout();
            Assert.InRange(host.VisibleSlotCount, 1, 3);
        }
        Assert.Null(first.Scope);
        Assert.Null(first.Presenter.Child);
        Assert.Equal(new[] { 3, 4, 5 }, Slots(host).Select(s => ((Keyed)s.State!).Id));
        parent.OnFrame(TimeSpan.FromMilliseconds(2080));
        f.Layout();
        Assert.Equal(5, ((Keyed)Assert.Single(Slots(host)).State!).Id);
        Assert.True(host.IsIdle);
    });

    [Fact]
    public Task DeferredNullPageStillHasAPendingSlotAndCanBecomeTheTarget() => OnUi(() =>
    {
        var first = new Border { Width = 40, Height = 22 };
        var state = new DeferredTransitionState<Border?>(first);
        using var parent = new DeferredTransition<Border?>(state);
        var host = new AnimatedContent { Source = ContentSource.From(parent) };
        using var f = new Fixture(host);
        parent.OnFrame(TimeSpan.Zero);
        state.Defer(null);
        f.Layout();
        var pending = Assert.IsType<ContentSlot>(host.SlotFor(null));
        Assert.Equal(2, host.VisibleSlotCount);
        state.AnimateTo(null);
        f.Layout();
        parent.OnFrame(TimeSpan.FromMilliseconds(16));
        parent.OnFrame(TimeSpan.FromMilliseconds(2016));
        f.Layout();
        Assert.Same(pending, Assert.Single(Slots(host)));
        Assert.Null(host.TargetContent);
        Assert.Null(first.Parent);
        Assert.True(host.IsIdle);
    });
}
