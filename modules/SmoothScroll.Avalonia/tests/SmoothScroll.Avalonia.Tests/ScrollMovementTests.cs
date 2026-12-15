using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Rendering.Composition;
using SmoothScroll.Avalonia.Interaction;
using SmoothScroll.Avalonia.Composition;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollMovementTests
{
    [AvaloniaTheory]
    [InlineData(90, 30, 10, 10, 5, 5, 100)]
    [InlineData(30, -50, -10, -30, -5, -5, 0)]
    public void ConsumptionRunsBeforeClampAndConservesMovement(double position, double requested,
        double pre, double self, double post, double remaining, double final)
    {
        using var host = new Host();
        var consumer = new Participant(pre, post);
        host.Tracker.TryUpdatePosition(new Vector3D(0, position, 0));
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        host.Tracker.ApplyVerticalScrollDelta(requested);
        host.Render();

        var result = Assert.Single(consumer.Results);
        Assert.Equal(new[] { "create", "pre", "post", "complete" }, consumer.Calls);
        Assert.Equal(pre, result.PreConsumed);
        Assert.Equal(self, result.SelfConsumed);
        Assert.Equal(post, result.PostConsumed);
        Assert.Equal(remaining, result.Remaining);
        Assert.Equal(final, result.Position);
        Assert.Equal(requested, result.PreConsumed + result.SelfConsumed + result.PostConsumed + result.Remaining);
        Assert.Equal(final, host.Tracker.Position.Y);
    }

    [AvaloniaFact]
    public void AccumulatedFractionalConsumptionDoesNotLoseTransactionsToRounding()
    {
        using var host = new Host();
        var consumer = new Participant(0, 0) { AccumulatePre = true };
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        const double delta = 0.07740103858055514;
        const int count = 1000;
        for (var i = 0; i < count; i++)
            host.Tracker.ApplyVerticalScrollDelta(delta);
        host.Render();

        Assert.Equal(count, consumer.Results.Count);
        Assert.Equal(count * delta, consumer.Results.Sum(result => result.Requested), 9);
        Assert.Equal(count * delta, consumer.Results.Sum(result => result.PreConsumed), 9);
        Assert.Equal(count * delta, consumer.PrePosition, 9);
        Assert.Equal(0, host.Tracker.Position.Y, 9);
        Assert.All(consumer.Results, result =>
        {
            Assert.InRange(result.PreConsumed, 0, result.Requested);
            Assert.Equal(result.Requested, result.PreConsumed + result.SelfConsumed + result.PostConsumed + result.Remaining, 12);
        });
    }

    [AvaloniaFact]
    public void SameBatchDirectAndWheelInputDoNotInventSampleVelocity()
    {
        using var host = new Host();
        var consumer = new Participant(0, 0);
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Tracker.ApplyVerticalScrollDelta(15);
        host.Tracker.ApplyWheelDelta(new Vector(0, 20), false);
        host.Tracker.ApplyWheelDelta(new Vector(0, 25), false);
        host.Render();

        Assert.Equal(new[] { 10.0, 15, 20, 25 }, consumer.Results.Select(result => result.Requested));
        Assert.Equal(new[] { ScrollMovementSource.Direct, ScrollMovementSource.Direct,
            ScrollMovementSource.Wheel, ScrollMovementSource.Wheel },
            consumer.Results.Select(result => result.Source));
        Assert.All(consumer.Results, result =>
        {
            Assert.Equal(0, result.Velocity);
            Assert.Equal(0, result.ElapsedSeconds);
        });
        Assert.Equal(70, host.Tracker.Position.Y);
    }

    [AvaloniaFact]
    public void AbsoluteUpdatesBypassConsumptionAndDetachIsOrderedWithInput()
    {
        using var host = new Host();
        var first = new Participant(5, 0);
        var second = new Participant(0, 0);
        host.Tracker.ConfigureVerticalScroll(new Factory(first));
        host.Tracker.ApplyVerticalScrollDelta(20);
        host.Tracker.TryUpdatePosition(new Vector3D(0, 70, 0));
        host.Tracker.ConfigureVerticalScroll(new Factory(second));
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Tracker.ConfigureVerticalScroll(null);
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Render();

        Assert.Single(first.Results);
        Assert.Single(second.Results);
        Assert.Equal(15, first.Results[0].Position);
        Assert.Equal(80, second.Results[0].Position);
        Assert.Equal(new[] { "create", "pre", "post", "complete", "cancel", "cancel", "detach" }, first.Calls);
        Assert.Equal(new[] { "create", "pre", "post", "complete", "cancel", "detach" }, second.Calls);
        Assert.Equal(90, host.Tracker.Position.Y);
    }

    [AvaloniaFact]
    public void InertiaContinuesWhileExternalConsumerMovesAtStationaryBodyBoundary()
    {
        using var host = new Host();
        var consumer = new Participant(0, 0) { ConsumeAllPre = true };
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        host.Tracker.StartInertia(new Point(0, -600), includeScaleVelocity: false);
        host.Render();
        for (var i = 0; i < 3; i++)
        {
            Thread.Sleep(20);
            host.Render();
        }
        host.Tracker.CancelScroll();
        host.Render();
        var countAfterCancel = consumer.Results.Count;
        Thread.Sleep(30);
        host.Render();

        Assert.True(countAfterCancel >= 3);
        Assert.All(consumer.Results, result =>
        {
            Assert.Equal(0, result.Position);
            Assert.Equal(0, result.SelfConsumed);
            Assert.True(result.Requested < 0);
            Assert.Equal(result.Requested, result.PreConsumed);
            Assert.Equal(ScrollMovementSource.Inertia, result.Source);
            Assert.True(result.Velocity < 0);
            Assert.True(result.ElapsedSeconds > 0);
        });
        Assert.True(Math.Abs(consumer.Results[0].Velocity) > Math.Abs(consumer.Results[^1].Velocity));
        Assert.Equal(countAfterCancel, consumer.Results.Count);
        Assert.Equal(0, host.Tracker.Position.Y);
        Assert.Contains("cancel", consumer.Calls);
    }

    [AvaloniaFact]
    public void NoOpConsumerMatchesBaselineWheelPositions()
    {
        using var host = new Host();
        using var baseline = host.Compositor.CreateInteractionTracker(null);
        baseline.MaxPosition = new Vector3D(0, 100, 0);
        var consumer = new Participant(0, 0);
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        double[] deltas = [30, -10, 200, -300, 50];
        foreach (var delta in deltas)
        {
            host.Tracker.ApplyWheelDelta(new Vector(0, delta), false);
            baseline.ApplyWheelDelta(new Vector(0, delta), false);
            host.Render();
            Assert.Equal(baseline.Position, host.Tracker.Position);
        }
        Assert.Equal(deltas, consumer.Results.Select(result => result.Requested));
        Assert.All(consumer.Results, result => Assert.Equal(ScrollMovementSource.Wheel, result.Source));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void VerticalParticipantDecidesWhetherZoomMayMoveItsBody(bool supportsZoom)
    {
        using var host = new Host();
        var consumer = new Participant(0, 0) { SupportsZoom = supportsZoom };
        var tracker = host.Tracker;
        tracker.MaxScale = 4;
        tracker.ConfigureContentBounds(new InteractionTrackerContentBounds(new Size(500, 200), new Size(100, 100), default));
        tracker.ConfigureVerticalScroll(new Factory(consumer));
        tracker.TryUpdatePosition(new Vector3D(0, 40, 0));
        tracker.TryUpdateScale(2, new Vector3D(30, 20, 0));
        host.Render();

        Assert.Equal(supportsZoom ? 2 : 1, tracker.Scale);
        Assert.Equal(supportsZoom ? 30 : 0, tracker.Position.X);
        Assert.Equal(supportsZoom ? 100 : 40, tracker.Position.Y);
        Assert.Empty(consumer.Results);
        tracker.AddScaleVelocity(new Point(30, 20), .75, false);
        host.Render();
        Assert.Equal(supportsZoom ? 1.5 : 1, tracker.Scale);
        Assert.Equal(supportsZoom ? 70 : 40, tracker.Position.Y);
        Assert.Empty(consumer.Results);

        tracker.ApplyVerticalScrollDelta(500);
        host.Render();
        var result = Assert.Single(consumer.Results);
        Assert.Equal(supportsZoom ? 200 : 100, result.Position);
        Assert.Equal(supportsZoom ? 130 : 60, result.SelfConsumed);
        Assert.Equal(500 - result.SelfConsumed, result.Remaining);
    }

    [AvaloniaFact]
    public void ScaledContentAndParticipantViewportConstrainTheSameRequestBatch()
    {
        using var host = new Host();
        var consumer = new Participant(0, 0) { SupportsZoom = true, LiveViewport = 160 };
        var tracker = host.Tracker;
        tracker.MaxScale = 4;
        tracker.ConfigureContentBounds(new InteractionTrackerContentBounds(new Size(100, 150), new Size(100, 100), default));
        tracker.ConfigureVerticalScroll(new Factory(consumer));
        tracker.TryUpdateScale(2, default);
        tracker.ApplyVerticalScrollDelta(250);
        tracker.TryUpdateScale(1, default);
        tracker.ApplyVerticalScrollDelta(-10);
        host.Render();

        Assert.Equal(2, consumer.Results.Count);
        Assert.Equal(140, consumer.Results[0].SelfConsumed);
        Assert.Equal(110, consumer.Results[0].Remaining);
        Assert.Equal(0, consumer.Results[1].SelfConsumed);
        Assert.Equal(-10, consumer.Results[1].Remaining);
        Assert.Equal(0, tracker.Position.Y);
    }

    [AvaloniaFact]
    public void DirectTrackerUsesTheSamePositiveScaleAndClampedTargetsAsItsPresenter()
    {
        using var host = new Host();
        var tracker = host.Tracker;
        Assert.Equal(1, tracker.Scale);
        Assert.Equal(.1, tracker.MinScale);
        Assert.Equal(10, tracker.MaxScale);
        tracker.MaxScale = .5;
        tracker.MinScale = 2;
        tracker.TryUpdateScale(4, new Vector3D(0, 20, 0));
        host.Render();
        Assert.Equal(2, tracker.Scale);
        Assert.Equal(20, tracker.Position.Y);
        tracker.TryUpdateScale(double.NaN, default);
        host.Render();
        Assert.Equal(1, tracker.Scale);
        Assert.Equal(10, tracker.Position.Y);
        tracker.AddScaleVelocity(default, .25, false);
        host.Render();
        Assert.Equal(.5, tracker.Scale);
        Assert.Equal(5, tracker.Position.Y);
    }

    [AvaloniaFact]
    public void InvalidDirectScaleSettingsFailBeforeTheCompositorOrCenterIsChanged()
    {
        using var host = new Host();
        var tracker = host.Tracker;
        Assert.Equal(1, InteractionTracker.ClampScale(0, double.NaN, 2));
        Assert.Equal(1, InteractionTracker.ClampScale(4, .5, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.MinScale = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.MaxScale = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Scale = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.TryUpdateScale(2, new Vector3D(double.NaN, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            tracker.TryUpdateScaleWithAnimation(host.Compositor.CreateDoubleKeyFrameAnimation(),
                new Vector3D(0, double.PositiveInfinity, 0)));
        host.Render();
        Assert.Equal(1, tracker.Scale);
        Assert.Equal(default, tracker.Position);
    }

    [AvaloniaFact]
    public void CompositionObserversFollowBothAxesAndScaleWithoutTakingOverMovement()
    {
        using var host = new Host();
        host.Tracker.MaxPosition = new Vector3D(200, 200, 0);
        host.Tracker.MaxScale = 3;
        host.Tracker.TryUpdatePosition(new(30, 40, 0));
        host.Render();
        var first = new List<(Vector, double)>();
        var second = new List<(Vector, double)>();
        using var a = host.Tracker.ObserveComposition((p, z) => first.Add((p, z)));
        using var b = host.Tracker.ObserveComposition((p, z) => second.Add((p, z)));
        host.Render();
        Assert.Equal((new Vector(30, 40), 1d), Assert.Single(first));
        host.Tracker.TryUpdateScale(2, default);
        host.Render();
        Assert.Equal((new Vector(60, 80), 2d), first[^1]);
        Assert.Equal(first, second);
        a.Dispose();
        host.Render();
        var count = first.Count;
        host.Tracker.TryUpdatePosition(new(10, 20, 0));
        host.Render();
        Assert.Equal(count, first.Count);
        Assert.Equal((new Vector(10, 20), 2d), second[^1]);
        host.Tracker.Dispose();
        host.Render();
        Assert.Throws<ObjectDisposedException>(() => host.Tracker.ObserveComposition((_, _) => { }));
    }

    [AvaloniaFact]
    public void DisposeDuringInertiaDetachesBeforeOutputDisposalInSameBatch()
    {
        using var host = new Host();
        using var output = CompositionVector3Output.Create(host.Compositor);
        var consumer = new Participant(0, 0) { ConsumeAllPre = true, Writer = output.Writer };
        host.Tracker.ConfigureVerticalScroll(new Factory(consumer));
        host.Tracker.StartInertia(new Point(0, -600), includeScaleVelocity: false);
        host.Render();
        Thread.Sleep(20);
        host.Render();
        Assert.NotEmpty(consumer.Results);

        // Even opposite disposal-set insertion order must run queued detach before output disposal.
        output.Dispose();
        host.Tracker.Dispose();
        host.Tracker.Dispose();
        host.Render();
        var count = consumer.Results.Count;
        Thread.Sleep(30);
        host.Render();
        Assert.Equal(count, consumer.Results.Count);
        Assert.Equal("detach", consumer.Calls[^1]);
        Assert.Single(consumer.Calls, call => call == "detach");
        Assert.True(host.Tracker.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => host.Tracker.ApplyVerticalScrollDelta(1));
    }

    private sealed class Factory(Participant participant) : IScrollMovementParticipantFactory
    {
        public IScrollMovementParticipant Create()
        {
            participant.Calls.Add("create");
            return participant;
        }
    }

    private sealed class Participant(double pre, double post) : IScrollMovementParticipant
    {
        public readonly List<string> Calls = [];
        public readonly List<ScrollMovementResult> Results = [];
        public bool SupportsZoom { get; init; }
        public double? LiveViewport { get; init; }
        public ScrollBounds GetVerticalBounds(in ScrollMovementContext context) =>
            LiveViewport is { } viewport && context.ScaledExtent is { } height
                ? new(0, Math.Max(0, height - viewport))
                : new(context.Minimum, context.Maximum);
        public bool ConsumeAllPre { get; init; }
        public bool AccumulatePre { get; init; }
        public double PrePosition { get; private set; }
        public CompositionVector3OutputWriter? Writer { get; init; }
        public double PreScroll(in ScrollMovementContext context)
        {
            Calls.Add("pre");
            if (AccumulatePre)
            {
                var consumed = Math.Clamp(PrePosition + context.Delta, 0, 10000) - PrePosition;
                PrePosition += consumed;
                return consumed;
            }
            return ConsumeAllPre ? context.Delta : pre;
        }
        public double PostScroll(in ScrollMovementContext context, double selfConsumed)
        {
            Calls.Add("post");
            return post;
        }
        public void OnScrollCompleted(in ScrollMovementResult result)
        {
            Calls.Add("complete");
            Results.Add(result);
            Writer?.SetValue(new Vector3D(result.Requested, result.Position, 0));
        }
        public void OnCancelled()
        {
            Writer?.SetValue(default);
            Calls.Add("cancel");
        }
        public void Detach()
        {
            Writer?.SetValue(default);
            Calls.Add("detach");
        }
    }

    private sealed class Host : IDisposable
    {
        private readonly Window _window = new() { Width = 240, Height = 160, Content = new Border() };
        public Compositor Compositor { get; }
        public InteractionTracker Tracker { get; }
        public Host()
        {
            _window.Show();
            Compositor = ElementComposition.GetElementVisual(_window)!.Compositor;
            Tracker = Compositor.CreateInteractionTracker(null);
            Tracker.MaxPosition = new Vector3D(0, 100, 0);
        }
        public void Render()
        {
            for (var i = 0; i < 3; i++)
            {
                using var frame = _window.CaptureRenderedFrame();
            }
        }
        public void Dispose()
        {
            Tracker.Dispose();
            Render();
            _window.Close();
        }
    }
}
