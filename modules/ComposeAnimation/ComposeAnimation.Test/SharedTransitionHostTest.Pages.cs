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

        internal PageScene(bool explicitParent = true, bool nested = false)
        {
            Parent = new(State);
            From.BoundsTransform = To.BoundsTransform = new SharedBoundsTransform
                { Spec = new TweenSpec<Rect>(Ms(100), easing: new LinearEasing()) };
            static Canvas Page(SharedElement photo, Rect bounds)
            {
                Canvas.SetLeft(photo, bounds.X);
                Canvas.SetTop(photo, bounds.Y);
                return new Canvas { Width = 500, Height = 300, Children = { photo } };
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
