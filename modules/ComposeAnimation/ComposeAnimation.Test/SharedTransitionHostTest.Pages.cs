using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public partial class SharedTransitionHostTest
{
    private sealed class PageScene : IDisposable
    {
        internal ManualFrameSource Frames { get; } = new();
        internal DeferredTransitionState<bool> State { get; } = new(false);
        internal DeferredTransition<bool> Parent { get; }
        internal SharedTransitionHost Host { get; }
        internal AnimatedContent Pages { get; }
        internal SharedElement From { get; } = Element("photo", Brushes.Blue, 100, 80);
        internal SharedElement To { get; } = Element("photo", Brushes.Red, 200, 160);
        internal AnimationTestWindow Window { get; }

        internal PageScene(bool explicitParent = true, bool nested = false, bool childEffect = false)
        {
            Parent = new(State);
            From.BoundsTransform = To.BoundsTransform = new SharedBoundsTransform
                { Spec = new TweenSpec<Rect>(Ms(100), easing: new LinearEasing()) };
            Canvas Page(SharedElement photo, Rect bounds)
            {
                Control content = childEffect
                    ? new AnimateEnterExit { Child = photo, Enter = EnterTransition.None, Exit = ExitTransition.None }
                    : photo;
                Canvas.SetLeft(content, bounds.X);
                Canvas.SetTop(content, bounds.Y);
                return new Canvas { Width = 500, Height = 300, Children = { content } };
            }
            var a = Page(From, Start);
            var b = Page(To, End);
            Pages = new AnimatedContent
            {
                Source = ContentSource.From(Parent, page => page ? b : a),
                ContentTransform = new(EnterTransition.None, ExitTransition.None, 0, null)
            };
            Control content = Pages;
            if (nested)
            {
                var outer = Visibility(Pages);
                outer.Source = VisibilitySource.From(Parent, _ => true);
                content = outer;
            }
            Host = new SharedTransitionHost
            {
                Transition = explicitParent ? Parent : null,
                PreparationTimeout = Timeout.InfiniteTimeSpan,
                Content = content,
                Width = 500, Height = 300
            };
            Window = new AnimationTestWindow(Frames) { Width = 500, Height = 300, Content = Host };
            Window.Show();
            Layout();
            Parent.OnFrame(Ms(0));
            Layout();
        }

        internal void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            Window.Close();
            Parent.Dispose();
            Frames.Dispose();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeferredSharedPagePresentsTheSourceAndHandsOffAllFourEdgesOnce(bool childEffect) => OnUi(() =>
    {
        using var scene = new PageScene(childEffect: childEffect);
        var samples = 0;
        var scale = 0.75;
        var transform = new MutableTransform((effect, _) =>
        {
            effect.Scale = scale;
            effect.Alpha = 0.3;
            effect.TransformOrigin = new RelativePoint(.2, .4, RelativeUnit.Relative);
            effect.Offset = new Vector(10, -20);
        }) { OffsetVelocityProvider = () => { samples++; return new Vector(30, 40); } };
        scene.Pages.MutableTransformSpec = _ => new()
        {
            Initial = transform,
            Target = new((effect, _) => effect.Offset = new Vector(300, 50))
        };
        transform.Invalidate(0);
        scene.State.Defer(true);
        scene.Layout();
        Assert.Equal(0, scene.Host.ActiveSessionCount);
        var item = Assert.Single(scene.Host.Overlay!.Items);
        Assert.Same(scene.From.Capture, item.TargetBrush.Visual);
        Assert.True(scene.From.Suppress!.IsSuppressed);
        Assert.True(scene.To.Suppress!.IsSuppressed);
        Assert.Equal(new Rect(42.5, 25, 75, 60), item.Rect);

        scale = .625;
        transform.Invalidate(10);
        scene.Layout();
        scale = .5;
        transform.Invalidate(20);
        scene.Layout();
        var origin = new Rect(65, 50, 50, 40);
        Assert.Same(item, Assert.Single(scene.Host.Overlay.Items));
        Assert.Equal(origin, item.Rect);
        Assert.Equal(0, samples);

        scene.State.AnimateTo(true);
        scene.Layout();
        var motion = Assert.Single(scene.Host.Coordinator!.Motions);
        var flight = Assert.Single(scene.Host.Overlay.Items);
        Assert.Equal(origin, flight.Rect);
        Assert.Same(scene.To.Capture, flight.TargetBrush.Visual);
        Assert.Equal(origin, motion.Pair.SourceBounds);
        Assert.True(motion.TryGetRestingBounds(motion.Pair.Source, out var resting));
        Assert.Equal(Start, resting);
        Assert.Equal(End, motion.Pair.TargetBounds);
        Assert.Equal(1, samples);
        var velocity = motion.Bounds.Animation.InitialVelocity;
        Assert.Equal(1155, velocity.Left, 1);
        Assert.Equal(1290, velocity.Top, 1);
        Assert.Equal(-95, velocity.Right, 1);
        Assert.Equal(290, velocity.Bottom, 1);
        scene.Parent.OnFrame(Ms(16));
        scene.Parent.OnFrame(Ms(66));
        scene.Layout();
        Assert.Equal(157.5, motion.Bounds.Value.X);
        Assert.Equal(1, samples);
    });

    [Fact]
    public Task DeferredSharedPageHonorsTheFlagAndReleasesBothLayersOnKeyChangeOrDetach() => OnUi(() =>
    {
        using var scene = new PageScene(explicitParent: false);
        scene.From.PermitTransformDuringDeferredTransition = false;
        scene.Pages.MutableTransformSpec = _ => new()
        {
            Initial = new((effect, _) => effect.Offset = new Vector(32, 16))
        };
        scene.State.Defer(true);
        scene.Layout();
        Assert.Equal(Start, Assert.Single(scene.Host.Overlay!.Items).Rect);
        scene.From.PermitTransformDuringDeferredTransition = true;
        scene.Layout();
        Assert.Equal(new Rect(42, 36, 100, 80), Assert.Single(scene.Host.Overlay.Items).Rect);
        scene.To.Key = "different";
        Assert.False(scene.From.Suppress!.IsSuppressed);
        Assert.False(scene.To.Suppress!.IsSuppressed);
        Assert.False(scene.Host.IsOverlayActive);
        scene.To.Key = scene.From.Key;
        scene.Layout();
        Assert.True(scene.Host.IsOverlayActive);
        scene.Window.Content = null;
        scene.Layout();
        Assert.False(scene.From.Suppress.IsSuppressed);
        Assert.False(scene.To.Suppress.IsSuppressed);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Equal(0, scene.Host.RegisteredEndpointCount);
    });

    [Fact]
    public Task DeferredSharedPageReversalProjectsTheLiveFlightAndKeepsItsTimeline() => OnUi(() =>
    {
        using var scene = new PageScene();
        scene.Pages.MutableTransformSpec = _ => new()
        {
            Initial = new((effect, _) => effect.Offset = new Vector(20, 30))
                { OffsetVelocityProvider = () => new Vector(40, 50) }
        };
        scene.State.AnimateTo(true);
        scene.Layout();
        var motion = Assert.Single(scene.Host.Coordinator!.Motions);
        scene.Parent.OnFrame(Ms(16));
        scene.Parent.OnFrame(Ms(66));
        scene.Layout();
        var halfway = motion.Bounds.Value;
        scene.State.Defer(false);
        scene.Layout();
        var preview = Assert.Single(scene.Host.Overlay!.Items);
        Assert.Equal(halfway.Translate(new Vector(20, 30)), preview.Rect);
        var start = preview.Rect;
        scene.State.AnimateTo(false);
        scene.Layout();
        Assert.Same(motion, Assert.Single(scene.Host.Coordinator.Motions));
        Assert.Equal(start, motion.Bounds.Value);
        Assert.Equal(start, Assert.Single(scene.Host.Overlay.Items).Rect);
        Assert.Equal(Start, motion.Pair.TargetBounds);
        Assert.Equal(40, motion.Bounds.Animation.InitialVelocity.Left);
        Assert.Equal(50, motion.Bounds.Animation.InitialVelocity.Top);
        Assert.True(scene.From.Suppress!.IsSuppressed);
        Assert.True(scene.To.Suppress!.IsSuppressed);
    });

    [Fact]
    public Task DeferredSharedPageCancelNeverUsesIncomingParallax() => OnUi(() =>
    {
        using var scene = new PageScene();
        scene.Pages.MutableTransformSpec = _ => new()
        {
            Initial = new((effect, _) => effect.Offset = new Vector(10, 0)),
            Target = new((effect, _) => effect.Offset = new Vector(300, 0))
        };
        scene.State.Defer(true);
        scene.Layout();
        Assert.Equal(20, Assert.Single(scene.Host.Overlay!.Items).Rect.Left);
        scene.State.AnimateTo(false);
        scene.Layout();
        scene.Parent.OnFrame(Ms(16));
        scene.Layout();
        Assert.False(scene.Parent.TargetState);
        Assert.False(scene.Host.IsPreparing);
        var returning = Assert.Single(scene.Host.Coordinator!.Motions);
        Assert.Same(scene.From.Participant, returning.Pair.Target);
        Assert.Equal(20, returning.Pair.SourceBounds.Left);
        Assert.Equal(Start, returning.Pair.TargetBounds);
        Assert.Equal(20, Assert.Single(scene.Host.Overlay.Items).Rect.Left);
        Assert.True(SharedLayoutBounds.ReadDisplay(scene.From.Capture!, scene.Host)!.Value.Left < 100);
        scene.Parent.OnFrame(Ms(2000));
        scene.Layout();
        Assert.False(scene.Host.IsOverlayActive);
        Assert.False(scene.From.Suppress!.IsSuppressed);
        Assert.Equal(Start, SharedLayoutBounds.ReadDisplay(scene.From.Capture!, scene.Host));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task DeferredSharedPageWaitsForIncomingParallaxAfterTheBoundsArrive(bool reverse) => OnUi(() =>
    {
        using var scene = new PageScene();
        scene.Pages.MutableTransformSpec = _ => new()
        {
            Target = new((effect, _) => effect.Offset = new Vector(100, 0))
        };
        scene.State.Defer(true);
        scene.Layout();
        Assert.Equal(Start, Assert.Single(scene.Host.Overlay!.Items).Rect);
        scene.State.AnimateTo(true);
        scene.Layout();
        scene.Parent.OnFrame(Ms(16));
        scene.Parent.OnFrame(Ms(116));
        scene.Layout();
        var flight = Assert.Single(scene.Host.Overlay.Items);
        Assert.Equal(End, flight.Rect);
        Assert.True(scene.To.Suppress!.IsSuppressed);
        Assert.True(SharedLayoutBounds.ReadDisplay(scene.To.Capture!, scene.Host)!.Value.Left > End.Left);
        if (reverse)
        {
            scene.State.AnimateTo(false);
            scene.Layout();
            Assert.Same(flight, Assert.Single(scene.Host.Overlay.Items));
        }
        scene.Parent.OnFrame(Ms(2000));
        scene.Layout();
        scene.Parent.OnFrame(Ms(2016));
        scene.Layout();
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Equal(0, scene.Host.ActiveSessionCount);
        Assert.False((reverse ? scene.From : scene.To).Suppress!.IsSuppressed);
    });

    [Fact]
    public Task SharedHostReportsTheSameSeekErrorAsTheTypedFactory() => OnUi(() =>
    {
        using var parent = new Transition<int>(0);
        parent.SetPlaytimeAfterInitialAndTargetStateEstablished(0, 1, Ms(24));
        var expected = Assert.Throws<InvalidOperationException>(() => SharedTransitionScope.Create(parent));
        var host = new SharedTransitionHost();
        var actual = Assert.Throws<InvalidOperationException>(() => host.EnsureCoordinator(parent));
        Assert.Equal(expected.Message, actual.Message);
        Assert.Null(host.Scope);
    });

    [Fact]
    public Task InferredPageScopeCanBeReplacedAfterTheOwningConnectionEnds() => OnUi(() =>
    {
        using var scene = new PageScene(explicitParent: false);
        var old = scene.Host.Scope!;
        scene.Pages.IsVisible = false;
        scene.Layout();
        Assert.True(old.ParentTransition.IsDisposed);
        scene.Pages.IsVisible = true;
        scene.Layout();
        Assert.NotSame(old, scene.Host.Scope);
        Assert.Same(scene.Pages.Connection!.Transition, scene.Host.Scope!.ParentTransition);
        scene.State.AnimateTo(true);
        scene.Layout();
        Assert.Single(scene.Host.Coordinator!.Motions);
    });

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public Task PageEndpointsUseTheNearestSlotAndReleaseTheOutgoingRegistration(bool explicitParent, bool nested) => OnUi(() =>
    {
        using var scene = new PageScene(explicitParent, nested);
        var registration = Assert.IsType<SharedTransitionParticipant>(scene.From.Participant);
        Assert.Same(scene.Pages.TargetScope!.Transition, registration.Visibility);
        Assert.Null(scene.To.Participant);
        scene.State.AnimateTo(true);
        scene.Layout();
        var motion = Assert.Single(scene.Host.Coordinator!.Motions);
        Assert.Equal(Start, motion.Pair.SourceBounds);
        Assert.Equal(End, motion.Pair.TargetBounds);
        Assert.Same(scene.To.Participant, motion.Pair.Target);
        Assert.True(scene.From.Suppress!.IsSuppressed);
        Assert.True(scene.To.Suppress!.IsSuppressed);
        scene.Parent.OnFrame(Ms(16));
        scene.Parent.OnFrame(Ms(66));
        scene.Layout();
        Assert.Equal(130, motion.Bounds.Value.X);
        scene.Parent.OnFrame(Ms(116));
        scene.Layout();
        scene.Parent.OnFrame(Ms(132));
        scene.Layout();
        Assert.False(registration.IsActive);
        Assert.False(scene.To.Suppress.IsSuppressed);
        Assert.True(scene.Pages.IsIdle);
        Assert.False(scene.Host.IsOverlayActive);
    });
}
