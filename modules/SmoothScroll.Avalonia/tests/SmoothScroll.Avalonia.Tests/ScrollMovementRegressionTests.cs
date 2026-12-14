using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Rendering.Composition;
using SmoothScroll.Avalonia.Interaction;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollMovementRegressionTests
{
    [AvaloniaTheory]
    [InlineData("Idle", false)]
    [InlineData("Interacting", false)]
    [InlineData("Inertia", false)]
    [InlineData("CustomAnimation", false)]
    [InlineData("Idle", true)]
    [InlineData("Interacting", true)]
    [InlineData("Inertia", true)]
    [InlineData("CustomAnimation", true)]
    public void DiagonalWheelCommitsOnePositionFromEveryState(string state, bool attachParticipant)
    {
        using var host = new Host();
        var participant = new Participant();
        if (attachParticipant)
            host.Tracker.ConfigureVerticalScroll(new Factory(participant));
        var requestId = host.Tracker.TryUpdatePosition(new Vector3D(10, 20, 0));
        host.Render();
        Assert.Equal(0, host.Owner.IdleCount);
        var update = Assert.Single(host.Owner.Values);
        Assert.Equal(requestId, update.RequestId);
        Assert.False(update.IsUserInitiated);
        host.Owner.Values.Clear();
        switch (state)
        {
            case "Interacting":
                host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
                break;
            case "Inertia":
                host.Tracker.StartInertia(new Point(100, 100), false);
                break;
            case "CustomAnimation":
                host.StartAnimation();
                break;
        }
        host.Tracker.ApplyWheelDelta(new Vector(5, 7), false);
        host.Render();

        Assert.Equal(new Vector3D(15, 27, 0), host.Tracker.Position);
        var wheel = Assert.Single(host.Owner.Values);
        Assert.True(wheel.IsUserInitiated);
        Assert.Equal(new Vector3D(15, 27, 0), wheel.Position);
        if (attachParticipant)
        {
            var result = Assert.Single(participant.Results);
            Assert.Equal(7, result.Requested);
            Assert.Equal(7, result.SelfConsumed);
            Assert.Equal(0, result.Remaining);
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WheelAndScaleImpulsesAccumulateOnTheSameInertia(bool interruptAnimation, bool scaleFirst)
    {
        using var host = new Host();
        host.Tracker.MaxScale = 4;
        if (interruptAnimation) host.StartAnimation();

        // Queue everything in one commit so no decay frame separates the requests.
        var origin = new Point(10, 20);
        var wheel = new Vector(5, 7);
        if (scaleFirst) host.Tracker.AddScaleVelocity(origin, 1.25, true);
        host.Tracker.ApplyWheelDelta(wheel, true);
        if (!scaleFirst) host.Tracker.AddScaleVelocity(origin, 1.25, true);
        host.Tracker.ApplyWheelDelta(wheel, true);
        host.Tracker.AddScaleVelocity(origin, 1.25, true);
        host.Render();

        var scaleVelocity = (float)(Math.Log(1.25) / 0.2);
        Assert.Equal(4, host.Owner.Inertias.Count);
        var first = host.Owner.Inertias[0];
        AssertVector(scaleFirst ? default : new Vector3D(20, 28, 0), first.PositionVelocityInPixelsPerSecond);
        Assert.Equal(scaleFirst ? scaleVelocity : 0f, first.ScaleVelocityInPercentPerSecond);
        var last = host.Owner.Inertias[^1];
        AssertVector(new Vector3D(40, 56, 0), last.PositionVelocityInPixelsPerSecond);
        Assert.Equal(2 * scaleVelocity, last.ScaleVelocityInPercentPerSecond);
    }

    [AvaloniaFact]
    public void InvalidScaleLeavesAnimationRunningUntilAValidDirectScaleInterruptsIt()
    {
        using var host = new Host();
        host.Tracker.MaxScale = 2;
        // The UI mirror gets its first scale from a values notification. Establish it
        // explicitly so this assertion does not depend on the first animation frame.
        host.Tracker.TryUpdateScale(1.25, default);
        host.Render();
        Assert.Equal(1.25, host.Tracker.Scale);
        host.StartAnimation();
        foreach (var factor in new[] { 0, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            host.Tracker.AddScaleVelocity(default, factor, false);
            host.Tracker.AddScaleVelocity(default, factor, true);
        }
        host.Render();
        Assert.Empty(host.Owner.Inertias);
        Assert.Equal(0, host.Owner.IdleCount);
        Assert.Equal(1.25, host.Tracker.Scale);

        host.Tracker.AddScaleVelocity(default, 3, false);
        host.Render();
        Assert.Equal(2d, host.Tracker.Scale);
        Assert.Equal(1, host.Owner.IdleCount);
    }

    [AvaloniaTheory]
    [InlineData(200, 150)]
    [InlineData(50, 45)]
    public void InertiaRestingPositionUsesLiveRangeInsteadOfStaleLayoutBounds(double maximum, double position)
    {
        using var host = new Host();
        host.Tracker.ConfigureVerticalScroll(new Factory(new Participant { Maximum = maximum }));
        host.Tracker.TryUpdatePosition(new Vector3D(0, position, 0));
        host.Render();
        host.Tracker.StartInertia(new Point(0, 600), false);
        host.Render();

        var inertia = Assert.Single(host.Owner.Inertias);
        Assert.Equal(maximum, inertia.ModifiedRestingPosition!.Value.Y);
        Assert.True(inertia.NaturalRestingPosition.Y > maximum);
        Assert.InRange(host.Tracker.Position.Y, position, maximum);
    }

    [AvaloniaFact]
    public async Task RawInertiaDefaultsDescribeTheFirstCompositorFrame()
    {
        using var host = new Host();
        var tracker = host.Tracker;
        var sample = new TaskCompletionSource<(Vector3D Velocity, double ScaleRate)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        tracker.RunOnServerThread(server =>
        {
            var handler = new CombinedInertiaHandler(server, new Vector3D(120, 120, 0), 0, default, 0, false);
            handler.StepPosition(1d / 60);
            sample.SetResult((handler.PositionVelocity, server.ScaleInertiaDecayRate));
        });
        await host.Compositor.RequestCommitAsync();
        var actual = await sample.Task;
        AssertVector(new Vector3D(114, 114, 0), actual.Velocity);
        Assert.Equal(.95, actual.ScaleRate);
        Assert.Equal(actual.Velocity.X / 120, tracker.PositionInertiaDecayRate.X, 12);
        Assert.Equal(actual.Velocity.Y / 120, tracker.PositionInertiaDecayRate.Y, 12);
        Assert.Equal(.95, tracker.PositionInertiaDecayRate.Z);
        Assert.Equal(actual.ScaleRate, tracker.ScaleInertiaDecayRate);
    }

    [AvaloniaFact]
    public void InvalidMotionInputsAreRejectedBeforeChangingTheTracker()
    {
        using var host = new Host();
        var tracker = host.Tracker;
        using var source = new InputElementInteractionSource(host.Window, tracker);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.ScaleInertiaDecayRate = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            tracker.PositionInertiaDecayRate = new Vector3D(.6, double.PositiveInfinity, .6));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.ConfigurePhysics(double.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.ConfigurePhysics(1, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.ScrollInputMultiplier = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.ZoomInputMultiplier = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.VerticalTouchSlop = -1);
        Assert.Equal(1, source.ScrollInputMultiplier);
        Assert.Equal(1, source.ZoomInputMultiplier);
        Assert.Null(source.VerticalTouchSlop);
        host.Render();
        Assert.Equal(.95, tracker.ScaleInertiaDecayRate);
        Assert.Equal(.95, tracker.PositionInertiaDecayRate.Y);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Touch, true, 1, true)]
    [InlineData(PointerType.Pen, true, -1, true)]
    [InlineData(PointerType.Mouse, true, 1, false)]
    [InlineData(PointerType.Touch, false, -1, false)]
    public void ElasticParticipantUsesOnlyTheUnconsumedPullAndUnwindsBeforeTheNextScroll(
        PointerType pointer, bool optIn, int direction, bool elastic)
    {
        using var host = new Host();
        var participant = new Participant { SupportsOverscroll = optIn, PreLimit = 5, PostLimit = 10 };
        var tracker = host.Tracker;
        tracker.ConfigurePhysics(.25, 1);
        tracker.ConfigureVerticalScroll(new Factory(participant));
        double boundary = direction == 1 ? 100 : 0;
        tracker.TryUpdatePosition(new Vector3D(0, boundary - direction * 10, 0));
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), pointer, true));
        tracker.ApplyManipulationDelta(new Vector(10, direction * 65));
        host.Render();

        var pull = Assert.Single(participant.Results);
        Assert.Equal(direction * 65, pull.Requested);
        Assert.Equal(direction * 5, pull.PreConsumed);
        Assert.Equal(direction * 10, pull.SelfConsumed);
        Assert.Equal(direction * 10, pull.PostConsumed);
        Assert.Equal(direction * 40, pull.Remaining);
        Assert.Equal(boundary, pull.Position);
        Assert.Equal(10, tracker.Position.X);
        Assert.Equal(boundary + (elastic ? direction * 40d / 2040 * 500 : 0), tracker.Position.Y, 9);

        tracker.ApplyManipulationDelta(new Vector(4, -direction * 25));
        host.Render();
        Assert.Equal(14, tracker.Position.X);
        if (elastic)
        {
            Assert.Equal(boundary + direction * 15d / 2015 * 500, tracker.Position.Y, 9);
            Assert.Single(participant.Results);
            tracker.ApplyManipulationDelta(new Vector(0, -direction * 40));
            host.Render();
        }
        Assert.Equal(2, participant.Results.Count);
        var reverse = participant.Results[1];
        Assert.Equal(-direction * 25, reverse.Requested);
        Assert.Equal(-direction * 5, reverse.PreConsumed);
        Assert.Equal(-direction * 20, reverse.SelfConsumed);
        Assert.Equal(0, reverse.PostConsumed);
        Assert.Equal(0, reverse.Remaining);
        Assert.Equal(boundary - direction * 20, tracker.Position.Y);
        Assert.Equal(tracker.Position.Y, reverse.Position);
    }

    [AvaloniaFact]
    public async Task FastInwardReleaseOffersOnlyDistanceAfterTheEdgeCrossing()
    {
        using var host = new Host();
        var participant = new Participant { SupportsOverscroll = true, PreLimit = 2 };
        var tracker = host.Tracker;
        tracker.ConfigureVerticalScroll(new Factory(participant));
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.ApplyManipulationDelta(new Vector(0, -22));
        host.Render();
        var initial = tracker.Position.Y;
        Assert.InRange(initial, -10, -9);
        var speed = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        tracker.RunOnServerThread(server =>
        {
            var inertia = new CombinedInertiaHandler(server, new Vector3D(0, 1800, 0), 0, default, 0, true);
            inertia.StepPosition(1d / 60);
            speed.SetResult(inertia.PositionVelocity.Y);
        });
        await host.Compositor.RequestCommitAsync();
        var expectedSpeed = 1800 + (-28 * 1800 - 196 * initial) / 60;
        Assert.Equal(expectedSpeed, await speed.Task, 9);
        host.Render();
        Assert.Equal(2, participant.Results.Count);
        var step = participant.Results[1];
        Assert.Equal(ScrollMovementSource.Inertia, step.Source);
        Assert.Equal(initial + expectedSpeed / 60, step.Requested, 9);
        Assert.Equal(2, step.PreConsumed);
        Assert.Equal(step.Requested - 2, step.SelfConsumed, 9);
        Assert.Equal(0, step.Remaining);
        Assert.Equal(step.SelfConsumed, tracker.Position.Y);
    }

    [AvaloniaTheory]
    [InlineData("release")]
    [InlineData("inertia")]
    [InlineData("cancel")]
    public async Task ParticipantSeesNoArtificialMotionWhileAStretchSettles(string ending)
    {
        using var host = new Host();
        var participant = new Participant { SupportsOverscroll = true };
        var tracker = host.Tracker;
        tracker.ConfigurePhysics(.5, 2);
        tracker.ConfigureVerticalScroll(new Factory(participant));
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.ApplyManipulationDelta(new Vector(0, -50));
        host.Render();
        Assert.InRange(tracker.Position.Y, -25, -24);
        switch (ending)
        {
            case "release": tracker.CompleteUserManipulation(); break;
            case "inertia": tracker.StartInertia(new Point(0, -150), false); break;
            case "cancel": tracker.CancelScroll(); break;
        }
        host.Render();
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (host.Owner.IdleCount == 0 && timeout.Elapsed < TimeSpan.FromSeconds(3))
        {
            await Task.Delay(10);
            host.Render();
        }
        Assert.Equal(1, host.Owner.IdleCount);
        Assert.Equal(ending == "cancel" ? 0 : 1, host.Owner.Inertias.Count);
        Assert.Equal(0, participant.FlingRequests);
        Assert.All(participant.BoundsQueries, position => Assert.InRange(position, 0, participant.Maximum));
        var result = Assert.Single(participant.Results);
        Assert.Equal(-50, result.Remaining);
        Assert.Equal(0, result.Position);
        Assert.Equal(0, tracker.Position.Y);

        // Non-contact input never starts a stretch even if the participant opted in.
        tracker.ApplyWheelDelta(new Vector(0, -20), false);
        tracker.ApplyVerticalScrollDelta(-20);
        host.Render();
        Assert.Equal(3, participant.Results.Count);
        Assert.Equal(0, tracker.Position.Y);
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("disable")]
    public void EndingElasticPullDoesNotStrandContentOutsideItsRange(string ending)
    {
        using var host = new Host();
        var tracker = host.Tracker;
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.ApplyManipulationDelta(new Vector(-80, 130));
        host.Render();
        Assert.True(tracker.Position.X < 0);
        Assert.True(tracker.Position.Y > 100);

        if (ending == "disable") tracker.ConfigurePhysics(0, 1);
        else tracker.CancelScroll();
        host.Render();
        AssertVector(new Vector3D(0, 100, 0), tracker.Position);

        if (ending == "cancel")
            tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.ApplyManipulationDelta(new Vector(2, -3));
        host.Render();
        AssertVector(new Vector3D(2, 97, 0), tracker.Position);
    }

    [AvaloniaTheory]
    [InlineData(.25)]
    [InlineData(1)]
    public void RecalculatingBoundsDuringAnElasticDragKeepsTheOriginalPointerDistance(double elasticity)
    {
        using var host = new Host();
        var tracker = host.Tracker;
        tracker.ConfigurePhysics(elasticity, 1);
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.ApplyManipulationDelta(new Vector(-80, -100));
        host.Render();
        var stretched = tracker.Position;
        Assert.True(stretched.X < 0 && stretched.Y < 0);

        tracker.MaxPosition = new Vector3D(101, 120, 0);
        host.Render();
        tracker.ApplyManipulationDelta(default);
        host.Render();
        AssertVector(stretched, tracker.Position);
        tracker.ApplyManipulationDelta(new Vector(85, 110));
        host.Render();
        AssertVector(new Vector3D(5, 10, 0), tracker.Position);
    }

    [AvaloniaTheory]
    [InlineData(1, 15)]
    [InlineData(4, 60)]
    [InlineData(10, 60)]
    [InlineData(double.MaxValue, 60)]
    public async Task StiffBoundaryReturnFromRestRemainsCriticallyDamped(double rate, int fps)
    {
        using var host = new Host();
        host.Tracker.ConfigurePhysics(1, rate);
        host.Render();
        var samples = new TaskCompletionSource<Vector3D[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Tracker.RunOnServerThread(server =>
        {
            server.SetPosition(new Vector3D(-10, 110, 0), 0);
            var handler = new CombinedInertiaHandler(server, default, 0, default, 0, true);
            var positions = new Vector3D[30];
            for (var index = 0; index < positions.Length; index++)
            {
                handler.StepPosition(1d / fps);
                positions[index] = server.Position;
            }
            samples.SetResult(positions);
        });
        await host.Compositor.RequestCommitAsync();
        var actual = await samples.Task;
        // Exact solution for a critically damped spring released from rest.
        var phase = 14 * rate / fps;
        var remaining = double.IsInfinity(phase) ? 0 : 10 * (1 + phase) * Math.Exp(-phase);
        AssertVector(new Vector3D(-remaining, 100 + remaining, 0), actual[0]);
        var previous = new Vector3D(-10, 110, 0);
        foreach (var position in actual)
        {
            Assert.InRange(position.X, previous.X, 0);
            Assert.InRange(position.Y, 100, previous.Y);
            previous = position;
        }
        Assert.InRange(Math.Abs(actual[^1].X), 0, .0001);
        Assert.InRange(Math.Abs(actual[^1].Y - 100), 0, .0001);
    }

    [AvaloniaFact]
    public async Task StiffBoundaryReturnPreservesTheIncomingVelocity()
    {
        using var host = new Host();
        host.Tracker.ConfigurePhysics(.5, 3);
        host.Render();
        var sample = new TaskCompletionSource<(Vector3D Position, Vector3D Velocity)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        host.Tracker.RunOnServerThread(server =>
        {
            server.SetPosition(new Vector3D(-10, 110, 0), 0);
            var handler = new CombinedInertiaHandler(server, new Vector3D(-120, 120, 0), 0, default, 0, true);
            handler.StepPosition(1d / 60);
            sample.SetResult((server.Position, handler.PositionVelocity));
        });
        await host.Compositor.RequestCommitAsync();
        var actual = await sample.Task;
        // f = 42, c = v(0) + f * x(0) = 540, x(t) = (10 + c*t) * exp(-f*t).
        var displacement = 19 * Math.Exp(-.7);
        var speed = (540 - 42 * 19) * Math.Exp(-.7);
        AssertVector(new Vector3D(-displacement, 100 + displacement, 0), actual.Position);
        AssertVector(new Vector3D(-speed, speed, 0), actual.Velocity);
    }

    // Fixed samples from the pre-refactor body physics, including Float pointer samples,
    // elastic displacement and reversal while the raw drag position remains past the edge.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PointerTrajectoryPreservesFractionalSamplesAndBoundaryReversal(bool elastic)
    {
        using var host = new Host();
        host.Tracker.TryUpdatePosition(new Vector3D(20, 30, 0));
        host.Render();
        var samples = new TaskCompletionSource<Vector3D[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Tracker.RunOnServerThread(server =>
        {
            var state = new InteractingState(server, elastic);
            server.ChangeState(state);
            var positions = new List<Vector3D>();
            foreach (var delta in new[] { new Vector(.2, -.1), new Vector(200, 180), new Vector(-30, -40),
                         new Vector(-220, -230), new Vector(35, 100), new Vector(-.2, .1) })
            {
                state.ApplyManipulationDelta(delta);
                positions.Add(server.Position);
            }
            samples.SetResult(positions.ToArray());
        });
        await host.Compositor.RequestCommitAsync();
        var actual = await samples.Task;
        var expected = elastic
            ? new[] { new Vector3D(20.200000002980232, 29.899999998509884, 0),
                new Vector3D(156.69276483483222, 152.08777667121072, 0),
                new Vector3D(143.15376519129825, 133.76974733009334, 0),
                new Vector3D(-14.681249382729098, -29.173341100648823, 0),
                new Vector3D(5.200000002980232, 39.899999998509884, 0), new Vector3D(5, 40, 0) }
            : new[] { new Vector3D(20.200000002980232, 29.899999998509884, 0), new Vector3D(100, 100, 0),
                new Vector3D(100, 100, 0), default, new Vector3D(5.200000002980232, 39.899999998509884, 0), new Vector3D(5, 40, 0) };
        for (var i = 0; i < expected.Length; i++)
            AssertVector(expected[i], actual[i]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InertiaTrajectoryPreservesDecayClampingAndBounce(bool elastic)
    {
        using var host = new Host();
        var samples = new TaskCompletionSource<(Vector3D Position, Vector3D Velocity)[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Tracker.RunOnServerThread(server =>
        {
            server.SetPosition(new Vector3D(95, -10, 0), 0);
            var handler = new CombinedInertiaHandler(server, new Vector3D(300, -90, 0),
                0, default, 0, elastic);
            var positions = new List<(Vector3D, Vector3D)>();
            foreach (var interval in new[] { 1d / 60, 1d / 120, 1d / 30, 1d / 60, 1d / 60, 1d / 60 })
            {
                handler.StepPosition(interval);
                positions.Add((server.Position, handler.PositionVelocity));
            }
            samples.SetResult(positions.ToArray());
        });
        await host.Compositor.RequestCommitAsync();
        var actual = await samples.Task;
        host.Render();
        Assert.Contains(host.Owner.Values, change => change.RequestId == 0 && !change.IsUserInitiated);
        if (elastic)
        {
            AssertVector(new Vector3D(99.87393143655592, -10.255555555555555, 0), actual[0].Position);
            AssertVector(new Vector3D(285, -15.333333333333329, 0), actual[0].Velocity);
            AssertVector(new Vector3D(101.88259127942587, -5.197443159507702, 0), actual[^1].Position);
            AssertVector(new Vector3D(-12.335595465105484, 49.35777969441416, 0), actual[^1].Velocity);
        }
        else
        {
            AssertVector(new Vector3D(99.87393143655592, 0, 0), actual[0].Position);
            AssertVector(new Vector3D(285, 0, 0), actual[0].Velocity);
            Assert.All(actual.Skip(1), sample =>
            {
                AssertVector(new Vector3D(100, 0, 0), sample.Position);
                AssertVector(default, sample.Velocity);
            });
        }
    }

    private static void AssertVector(Vector3D expected, Vector3D actual)
    {
        Assert.Equal(expected.X, actual.X, 9);
        Assert.Equal(expected.Y, actual.Y, 9);
        Assert.Equal(expected.Z, actual.Z, 9);
    }

    private sealed class Factory(Participant participant) : IScrollMovementParticipantFactory
    {
        public IScrollMovementParticipant Create() => participant;
    }

    private sealed class Participant : IScrollMovementParticipant
    {
        internal List<ScrollMovementResult> Results { get; } = [];
        internal double Maximum { get; init; } = 100;
        internal List<double> BoundsQueries { get; } = [];
        public bool SupportsOverscroll { get; init; }
        public int FlingRequests { get; private set; }
        public VerticalScrollFling? CreateVerticalFling(double velocity)
        {
            FlingRequests++;
            return null;
        }
        public double PreLimit { get; init; }
        public double PostLimit { get; init; }
        public double PreScroll(in ScrollMovementContext context) => Math.Clamp(context.Delta, -PreLimit, PreLimit);
        public double PostScroll(in ScrollMovementContext context, double selfConsumed) =>
            Math.Clamp(context.Delta, -PostLimit, PostLimit);
        public ScrollBounds GetVerticalBounds(in ScrollMovementContext context)
        {
            BoundsQueries.Add(context.Position);
            return new(0, Maximum);
        }
        public void OnScrollCompleted(in ScrollMovementResult result) => Results.Add(result);
    }

    private sealed class Owner : IInteractionTrackerOwner
    {
        internal List<InteractionTrackerValuesChangedArgs> Values { get; } = [];
        internal List<InteractionTrackerInertiaStateEnteredArgs> Inertias { get; } = [];
        internal int IdleCount { get; private set; }
        public void ValuesChanged(InteractionTracker sender, InteractionTrackerValuesChangedArgs args) => Values.Add(args);
        public void IdleStateEntered(InteractionTracker sender, InteractionTrackerIdleStateEnteredArgs args) => IdleCount++;
        public void InteractingStateEntered(InteractionTracker sender, InteractionTrackerInteractingStateEnteredArgs args) { }
        public void InertiaStateEntered(InteractionTracker sender, InteractionTrackerInertiaStateEnteredArgs args) => Inertias.Add(args);
        public void CustomAnimationStateEntered(InteractionTracker sender, InteractionTrackerCustomAnimationStateEnteredArgs args) { }
        public void RequestIgnored(InteractionTracker sender, InteractionTrackerRequestIgnoredArgs args) { }
    }

    private sealed class Host : IDisposable
    {
        private readonly Window _window = new() { Width = 240, Height = 160, Content = new Border() };
        internal Window Window => _window;
        internal Owner Owner { get; } = new();
        internal Compositor Compositor { get; }
        internal InteractionTracker Tracker { get; }
        internal Host()
        {
            _window.Show();
            Compositor = ElementComposition.GetElementVisual(_window)!.Compositor;
            Tracker = Compositor.CreateInteractionTracker(Owner);
            Tracker.MaxPosition = new Vector3D(100, 100, 0);
            Render();
        }
        internal void StartAnimation()
        {
            var animation = Compositor.CreateVector3DKeyFrameAnimation();
            animation.Duration = TimeSpan.FromSeconds(10);
            animation.InsertKeyFrame(1, new Vector3D(80, 90, 0));
            Tracker.TryUpdatePositionWithAnimation(animation);
        }
        internal void Render()
        {
            for (var i = 0; i < 3; i++)
                using (_window.CaptureRenderedFrame()) { }
        }
        public void Dispose()
        {
            Tracker.Dispose();
            Render();
            _window.Close();
        }
    }
}
