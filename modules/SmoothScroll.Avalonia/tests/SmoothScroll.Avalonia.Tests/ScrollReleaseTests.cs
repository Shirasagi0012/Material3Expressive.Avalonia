using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using SmoothScroll.Avalonia.Interaction;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollReleaseTests
{
    [AvaloniaTheory]
    [InlineData("boundary")]
    [InlineData("finish")]
    [InlineData("interrupt")]
    public void VerticalTrajectoryUsesRemainingVelocityAndOnlyAdvancesOnNewFrames(string end)
    {
        using var host = new Host();
        var clock = new FrameTime();
        var participant = new Participant { Clock = clock };
        if (end == "boundary") host.Tracker.MaxPosition = new Vector3D(0, 5.7, 0);
        (double Consumed, double Available)? post = null;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), null,
            (_, _) => Task.FromResult(100d), (consumed, available, _) =>
            {
                post = (consumed, available);
                return Task.FromResult(0d);
            });
        host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.Render();
        Assert.Equal(300, participant.ReleaseSpeed);
        Assert.Empty(participant.Results);
        clock.Now = 16;
        host.Render();
        host.Render();
        Assert.Equal(0, Assert.Single(participant.Results).Requested);
        Assert.Null(post);

        clock.Now += 20;
        host.Render();
        Assert.Equal(5.94, participant.Results[^1].Requested, 10);
        if (end == "boundary")
        {
            Assert.Equal(5.7, host.Tracker.Position.Y);
            Assert.Equal((6d, 294d), post);
            Assert.Equal(1, participant.IdleCount);
            return;
        }

        Assert.Null(post);
        if (end == "interrupt")
        {
            host.Tracker.ApplyWheelDelta(new Vector(0, 10), false);
            host.Render();
        }
        clock.Now += 1100;
        host.Render();
        if (end == "interrupt")
        {
            Assert.Null(post);
            Assert.Equal(15.94, host.Tracker.Position.Y, 10);
        }
        else
        {
            Assert.Equal((300d, 0d), post);
            Assert.Equal(150, host.Tracker.Position.Y);
            Assert.Equal(1, participant.IdleCount);
        }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ImmediateFlingRoundsOnlyTheBodyAfterNestedConsumption(int direction)
    {
        using var host = new Host();
        var clock = new FrameTime { Now = 100 };
        var participant = new Participant { Clock = clock, StartAtRelease = true, BodyPixelScale = 2, PreFraction = .5 };
        host.Tracker.ConfigureVerticalScroll(new Factory(participant));
        host.Tracker.ApplyVerticalScrollDelta(20);
        host.Render();
        var start = host.Tracker.Position.Y;
        participant.Results.Clear();
        host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        host.Tracker.StartInertia(new Point(0, direction * 40), false);
        host.Render();
        host.Render();
        Assert.Equal(0, Assert.Single(participant.Results).Requested);

        // A 20 ms sample would move .792 DIP. Only .396 reaches the body. Its
        // visible position moves by one pixel and the extra .104 carries over.
        clock.Now += 20;
        host.Render();
        host.Render();
        var first = participant.Results[1];
        Assert.Equal(direction * .792, first.Requested, 9);
        Assert.Equal(direction * .396, first.PreConsumed, 9);
        Assert.Equal(first.PreConsumed, first.SelfConsumed, 9);
        Assert.Equal(start + direction * .5, first.Position);
        Assert.Equal(0, first.Remaining);

        clock.Now += 10;
        host.Render();
        Assert.Equal(3, participant.Results.Count);
        Assert.Equal(direction * .591, participant.Results.Sum(result => result.SelfConsumed), 9);
        Assert.Equal(start + direction * .5, host.Tracker.Position.Y);
        clock.Now += 10;
        host.Render();
        Assert.Equal(start + direction, host.Tracker.Position.Y);
    }

    private sealed class FrameTime : TimeProvider
    {
        internal long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }

    [AvaloniaFact]
    public void PostFlingReceivesActualBoundaryRemainderAfterMovementAndBeforeIdle()
    {
        using var host = new Host();
        host.Tracker.MaxPosition = default;
        var calls = new List<string>();
        var participant = new Participant();
        participant.Publish = () => host.Tracker.DispatchToUI(() => calls.Add("movement"));
        var gate = new TaskCompletionSource<double>();
        (double Consumed, double Available)? post = null;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), null,
            (velocity, _) =>
            {
                calls.Add("pre");
                Assert.Equal(400, velocity);
                return Task.FromResult(100d);
            },
            (consumed, available, _) =>
            {
                Dispatcher.UIThread.VerifyAccess();
                calls.Add("post");
                post = (consumed, available);
                return gate.Task;
            });
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.RenderUntil(() => post is not null);
        Assert.Equal("pre", calls[0]);
        Assert.Equal("movement", calls[^2]);
        Assert.Equal("post", calls[^1]);
        Assert.Equal(0, participant.IdleCount);
        var result = participant.Results[^1];
        Assert.Equal(0, result.SelfConsumed);
        Assert.InRange(post!.Value.Available, 1, 300);
        Assert.Equal(result.Velocity * Math.Pow(.95, result.ElapsedSeconds * 60), post.Value.Available, 10);
        Assert.Equal(300, post.Value.Consumed + post.Value.Available, 10);
        gate.SetResult(post.Value.Available);
        host.Render();
        Assert.Equal(1, participant.IdleCount);
    }

    [AvaloniaFact]
    public void PostFlingReceivesLastDecayVelocityOnNaturalCompletion()
    {
        using var host = new Host();
        var participant = new Participant();
        (double Consumed, double Available)? post = null;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), null, null,
            (consumed, available, _) =>
            {
                post = (consumed, available);
                return Task.FromResult(0d);
            });
        host.Tracker.StartInertia(new Point(0, 4), false);
        host.RenderUntil(() => post is not null);
        Assert.InRange(post!.Value.Available, double.Epsilon, 4);
        Assert.Equal(4, post.Value.Consumed + post.Value.Available, 10);
        Assert.True(host.Tracker.Position.Y > 0);
        Assert.Equal(1, participant.IdleCount);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PostOnlyConnectionHandlesZeroVelocityRelease(bool explicitHost)
    {
        using var host = new Host();
        var participant = new Participant();
        var gate = new TaskCompletionSource<double>();
        var calls = 0;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant));
        host.Tracker.ConfigureVerticalScrollRelease(null, (consumed, available, _) =>
        {
            calls++;
            Assert.Equal(0, consumed);
            Assert.Equal(0, available);
            return gate.Task;
        });
        if (!explicitHost)
            host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        host.Tracker.ApplyVerticalScrollDelta(20);
        if (explicitHost) host.Tracker.CompleteVerticalScroll();
        else host.Tracker.CompleteUserManipulation();
        host.Render();
        Assert.Equal(1, calls);
        Assert.Equal(0, participant.IdleCount);
        gate.SetResult(0);
        host.Render();
        Assert.Equal(1, participant.IdleCount);
        Assert.Empty(host.Owner.InertiaVelocities);
    }

    [AvaloniaTheory]
    [InlineData("input")]
    [InlineData("wheel")]
    [InlineData("cancel")]
    [InlineData("configure")]
    [InlineData("absolute")]
    [InlineData("dispose")]
    public void InterruptedPostFlingCannotCompleteOldRelease(string interruption)
    {
        using var host = new Host();
        var participant = new Participant();
        var gate = new TaskCompletionSource<double>();
        var canceled = false;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), null, null, (_, _, token) =>
        {
            token.Register(() => { Dispatcher.UIThread.VerifyAccess(); canceled = true; });
            return gate.Task;
        });
        host.Tracker.CompleteVerticalScroll();
        host.Render();
        var idleCountBeforeInterruption = host.Owner.IdleCount;
        switch (interruption)
        {
            case "input": host.Tracker.ApplyVerticalScrollDelta(10); break;
            case "wheel": host.Tracker.ApplyWheelDelta(new Vector(0, 10), false); break;
            case "cancel": host.Tracker.CancelScroll(); break;
            case "configure": host.Tracker.ConfigureVerticalScrollRelease(null); break;
            case "absolute": host.Tracker.TryUpdatePosition(new Vector3D(0, 10, 0)); break;
            case "dispose": host.Tracker.Dispose(); break;
        }
        host.Render();
        Assert.True(canceled);
        gate.SetResult(0);
        host.Render();
        Assert.Equal(0, participant.IdleCount);
        // The tracker was already idle while the participant waited for post-fling.
        Assert.Equal(idleCountBeforeInterruption, host.Owner.IdleCount);
    }

    [AvaloniaFact]
    public void NewInputDuringBodyInertiaPreventsPostFlingForOldGesture()
    {
        using var host = new Host();
        var calls = 0;
        host.Tracker.ConfigureVerticalScroll(new Factory(new()), null, null, (_, _, _) =>
        {
            calls++;
            return Task.FromResult(0d);
        });
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.Render();
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Render();
        Assert.Equal(0, calls);
        host.Tracker.CompleteVerticalScroll();
        host.Render();
        Assert.Equal(1, calls);
    }

    [AvaloniaFact]
    public void PostFailureIsReportedWithoutParticipantIdle()
    {
        using var host = new Host();
        var participant = new Participant();
        var failure = new InvalidOperationException("test post-fling failure");
        Exception? reported = null;
        host.Tracker.ScrollReleaseFailed += (_, error) => reported = error;
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), null, null,
            (_, _, _) => Task.FromException<double>(failure));
        host.Tracker.CompleteVerticalScroll();
        host.Render();
        Assert.Same(failure, reported);
        Assert.Equal(0, participant.IdleCount);
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Render();
        Assert.Equal(10, host.Tracker.Position.Y);
    }

    [AvaloniaFact]
    public void UpdatingReleaseCallbackRetainsParticipantAndRemovingItCancelsPendingRelease()
    {
        using var host = new Host();
        var participant = new Participant();
        var factory = new Factory(participant);
        var gate = new TaskCompletionSource<double>();
        var canceled = false;
        host.Tracker.ConfigureVerticalScroll(factory);
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Tracker.ConfigureVerticalScrollRelease((_, token) =>
        {
            token.Register(() => canceled = true);
            return gate.Task;
        });
        host.Tracker.ApplyVerticalScrollDelta(20);
        host.Tracker.StartInertia(new Point(0, 300), false);
        host.Render();
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(0, participant.DetachCount);
        Assert.Equal(30, host.Tracker.Position.Y);
        Assert.Empty(host.Owner.InertiaVelocities);
        host.Tracker.ConfigureVerticalScrollRelease(null);
        host.Tracker.StartInertia(new Point(0, 500), false);
        host.Render();
        Assert.True(canceled);
        gate.SetResult(0);
        host.Render();
        Assert.Equal(new Vector3D(0, 500, 0), Assert.Single(host.Owner.InertiaVelocities));
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(0, participant.DetachCount);
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void RealPointerSourceUsesReleaseCallbackWithAndWithoutInertia(bool inertia, bool customEstimator)
    {
        using var host = new Host();
        using var source = new InputElementInteractionSource(host.Window, host.Tracker)
        {
            PositionXSourceMode = InteractionSourceMode.Disabled,
            PositionYSourceMode = inertia ? InteractionSourceMode.EnabledWithInertia : InteractionSourceMode.EnabledWithoutInertia,
            VerticalTouchSlop = customEstimator ? 18 : null
        };
        var gate = new TaskCompletionSource<double>();
        var offered = new List<double>();
        var factory = new Factory(new())
        {
            VerticalTouchVelocity = customEstimator ? (samples, release, scale) =>
            {
                Dispatcher.UIThread.VerifyAccess();
                Assert.Equal([(100UL, 120d), (116UL, 100d), (132UL, 70d), (148UL, 40d)], samples.ToArray());
                Assert.Equal(164UL, release);
                Assert.Equal(1, scale);
                return -27d;
            } : null
        };
        host.Tracker.ConfigureVerticalScroll(factory, canConsumeAtBoundary: null, preFling: (velocity, _) =>
        {
            offered.Add(velocity);
            return gate.Task;
        });
        host.Render();
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        try
        {
            var window = host.Window;
            pointer.Capture(window);
            window.RaiseEvent(new PointerPressedEventArgs(window, pointer, window, new Point(40, 120), 100,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            foreach (var (time, y) in new[] { (116UL, 100d), (132UL, 70d), (148UL, 40d) })
                window.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, window, pointer, window, new Point(40, y), time,
                    new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
            host.Render();
            var before = host.Tracker.Position.Y;
            Assert.True(before > 0);
            window.RaiseEvent(new PointerReleasedEventArgs(window, pointer, window, new Point(40, 40), 164,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
            host.Render();
            Assert.Equal(before, host.Tracker.Position.Y);
            Assert.Empty(host.Owner.InertiaVelocities);
            var velocity = Assert.Single(offered);
            Assert.Equal(inertia, velocity > 0);
            if (customEstimator) Assert.Equal(27d, velocity);
            gate.SetResult(velocity);
            host.Render();
            Assert.Equal(before, host.Tracker.Position.Y);
        }
        finally { pointer.Capture(null); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PinchReleaseKeepsItsScaleVelocityAcrossVerticalHandoff(bool withHandoff)
    {
        using var host = new Host();
        var participant = new Participant { SupportsZoom = true };
        var gate = new TaskCompletionSource<double>();
        var tracker = host.Tracker;
        tracker.MaxScale = 4;
        tracker.ConfigureVerticalScroll(new Factory(participant), null, withHandoff ? (_, _) => gate.Task : null);
        host.Render();
        tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        tracker.AddScaleVelocity(new Point(40, 60), 1.1, true);
        tracker.StartInertia(new Point(0, 100), includeScaleVelocity: true);
        host.Render();
        if (withHandoff)
        {
            Assert.Empty(host.Owner.InertiaVelocities);
            gate.SetResult(25);
            host.Render();
        }
        Assert.Equal(withHandoff ? 75 : 100, Assert.Single(host.Owner.InertiaVelocities).Y);
        Assert.True(host.Owner.ScaleVelocity > 0);
        Assert.Equal(0, participant.ReleaseSpeed);
    }

    [AvaloniaFact]
    public void ReleaseWaitsForPriorSnapshotsAndResumesOnlyRemainingVelocity()
    {
        using var host = new Host();
        var calls = new List<string>();
        var participant = new Participant();
        participant.Publish = () => host.Tracker.DispatchToUI(() => calls.Add("movement"));
        var gate = new TaskCompletionSource<double>();
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), canConsumeAtBoundary: null, preFling: async (velocity, token) =>
        {
            Dispatcher.UIThread.VerifyAccess();
            calls.Add("release");
            Assert.Equal(400, velocity);
            return await gate.Task.WaitAsync(token);
        });
        host.Tracker.ApplyVerticalScrollDelta(10);
        host.Tracker.StartInertia(new Point(30, 400), includeScaleVelocity: false);
        host.Render();
        Assert.Equal(new[] { "movement", "release" }, calls);
        Assert.Empty(host.Owner.InertiaVelocities);
        Assert.Equal(10, host.Tracker.Position.Y);
        host.Render();
        Assert.Equal(10, host.Tracker.Position.Y);

        gate.SetResult(125);
        host.Render();
        Assert.Equal(new Vector3D(30, 275, 0), Assert.Single(host.Owner.InertiaVelocities));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ZeroVelocityWaitsBeforeParticipantIdleForExplicitAndManipulationRelease(bool explicitHost)
    {
        using var host = new Host();
        var participant = new Participant();
        var gate = new TaskCompletionSource<double>();
        var offered = new List<double>();
        host.Tracker.ConfigureVerticalScroll(new Factory(participant), canConsumeAtBoundary: null, preFling: (velocity, _) =>
        {
            offered.Add(velocity);
            return gate.Task;
        });
        if (!explicitHost)
            host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
        host.Tracker.ApplyVerticalScrollDelta(20);
        if (explicitHost) host.Tracker.CompleteVerticalScroll();
        else host.Tracker.CompleteUserManipulation();
        host.Render();
        Assert.Equal(0, Assert.Single(offered));
        Assert.Equal(0, participant.IdleCount);
        gate.SetResult(0);
        host.Render();
        Assert.Equal(1, participant.IdleCount);
        Assert.Empty(host.Owner.InertiaVelocities);
    }

    [AvaloniaTheory]
    [InlineData("input")]
    [InlineData("wheel")]
    [InlineData("cancel")]
    [InlineData("configure")]
    [InlineData("absolute")]
    [InlineData("dispose")]
    public void InterruptedReleaseCancelsOnUiAndLateCompletionCannotStartOldInertia(string interruption)
    {
        using var host = new Host();
        var gate = new TaskCompletionSource<double>();
        var canceled = false;
        host.Tracker.ConfigureVerticalScroll(new Factory(new()), canConsumeAtBoundary: null, preFling: (_, token) =>
        {
            token.Register(() =>
            {
                Dispatcher.UIThread.VerifyAccess();
                canceled = true;
            });
            // Deliberately ignore cancellation to verify the stale-result barrier.
            return gate.Task;
        });
        host.Tracker.StartInertia(new Point(0, 400), includeScaleVelocity: false);
        host.Render();
        switch (interruption)
        {
            case "input":
                host.Tracker.BeginUserManipulation(default, new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true));
                host.Tracker.ApplyManipulationDelta(new Vector(0, 10));
                break;
            case "wheel": host.Tracker.ApplyWheelDelta(new Vector(0, 10), false); break;
            case "cancel": host.Tracker.CancelScroll(); break;
            case "configure": host.Tracker.ConfigureVerticalScroll(new Factory(new())); break;
            case "absolute": host.Tracker.TryUpdatePosition(new Vector3D(0, 10, 0)); break;
            case "dispose": host.Tracker.Dispose(); break;
        }
        host.Render();
        Assert.True(canceled);
        var position = host.Tracker.Position;
        gate.SetResult(0);
        host.Render();
        Assert.Empty(host.Owner.InertiaVelocities);
        Assert.Equal(position, host.Tracker.Position);
        // The interrupted pre-fling never started inertia or left the idle state.
        Assert.Equal(0, host.Owner.IdleCount);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ParticipantCancellationAbortsTheReleaseButAFaultStillSurfaces(bool cancel)
    {
        using var host = new Host();
        var completion = new TaskCompletionSource<double>();
        Exception? reported = null;
        host.Tracker.ScrollReleaseFailed += (_, error) => reported = error;
        host.Tracker.ConfigureVerticalScroll(new Factory(new()), canConsumeAtBoundary: null,
            preFling: (_, _) => completion.Task);
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.Render();

        // The participant can be superseded by its own state change while the
        // tracker is still active. A fault carrying the same exception is a failure.
        var failure = new OperationCanceledException("fault");
        if (cancel) completion.SetCanceled();
        else completion.SetException(failure);
        host.Render();
        if (cancel) Assert.Null(reported);
        else Assert.Same(failure, reported);
        Assert.Empty(host.Owner.InertiaVelocities);

        host.Tracker.ApplyWheelDelta(new Vector(0, 10), false);
        host.Render();
        Assert.Equal(10, host.Tracker.Position.Y);
    }

    [AvaloniaFact]
    public void CallbackFailureIsReportedAndDoesNotFallThroughToInertia()
    {
        using var host = new Host();
        var failure = new InvalidOperationException("test release failure");
        Exception? reported = null;
        host.Tracker.ScrollReleaseFailed += (_, error) => reported = error;
        host.Tracker.ConfigureVerticalScroll(new Factory(new()), canConsumeAtBoundary: null, preFling: (_, _) => Task.FromException<double>(failure));
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.Render();
        Assert.Same(failure, reported);
        Assert.Empty(host.Owner.InertiaVelocities);
        host.Tracker.ApplyWheelDelta(new Vector(0, 10), false);
        host.Render();
        Assert.Equal(10, host.Tracker.Position.Y);
    }

    [AvaloniaTheory]
    [InlineData(double.NaN)]
    [InlineData(-1)]
    [InlineData(401)]
    public void InvalidConsumptionIsReportedWithoutStartingInertia(double consumed)
    {
        using var host = new Host();
        Exception? reported = null;
        host.Tracker.ScrollReleaseFailed += (_, error) => reported = error;
        host.Tracker.ConfigureVerticalScroll(new Factory(new()), canConsumeAtBoundary: null, preFling: (_, _) => Task.FromResult(consumed));
        host.Tracker.StartInertia(new Point(0, 400), false);
        host.Render();
        Assert.IsType<InvalidOperationException>(reported);
        Assert.Empty(host.Owner.InertiaVelocities);
    }

    [AvaloniaFact]
    public void MissingCallbackRetainsImmediateOriginalReleasePath()
    {
        using var host = new Host();
        host.Tracker.ConfigureVerticalScroll(new Factory(new()));
        host.Tracker.StartInertia(new Point(30, 400), false);
        host.Render();
        Assert.Equal(new Vector3D(30, 400, 0), Assert.Single(host.Owner.InertiaVelocities));
    }

    private sealed class Factory(Participant participant) : IScrollMovementParticipantFactory
    {
        internal int CreateCount;
        public VerticalTouchVelocityEstimator? VerticalTouchVelocity { get; init; }
        public IScrollMovementParticipant Create() { CreateCount++; return participant; }
    }

    private sealed class Participant : IScrollMovementParticipant
    {
        internal List<ScrollMovementResult> Results { get; } = [];
        internal int IdleCount;
        internal int DetachCount;
        internal Action? Publish;
        internal TimeProvider? Clock;
        internal double ReleaseSpeed;
        internal bool StartAtRelease;
        internal float? BodyPixelScale;
        internal double PreFraction;
        public bool SupportsZoom { get; init; }
        public VerticalScrollFling? CreateVerticalFling(double velocity)
        {
            ReleaseSpeed = velocity;
            return Clock is null ? null : new(Clock, TimeSpan.FromSeconds(1), .125, elapsed =>
            {
                var seconds = elapsed.TotalSeconds;
                return (velocity * seconds * (1 - seconds / 2), velocity * (1 - seconds));
            }) { StartAtRelease = StartAtRelease, BodyPixelScale = BodyPixelScale };
        }
        public double PreScroll(in ScrollMovementContext context) => context.Delta * PreFraction;
        public double PostScroll(in ScrollMovementContext context, double selfConsumed) => 0;
        public void OnScrollCompleted(in ScrollMovementResult result) { Results.Add(result); Publish?.Invoke(); }
        public void OnIdle(ScrollMovementSource source) => IdleCount++;
        public void Detach() => DetachCount++;
    }

    private sealed class Owner : IInteractionTrackerOwner
    {
        internal readonly List<Vector3D> InertiaVelocities = [];
        internal int IdleCount { get; private set; }
        public void CustomAnimationStateEntered(InteractionTracker sender, InteractionTrackerCustomAnimationStateEnteredArgs args) { }
        public void IdleStateEntered(InteractionTracker sender, InteractionTrackerIdleStateEnteredArgs args) => IdleCount++;
        public void InteractingStateEntered(InteractionTracker sender, InteractionTrackerInteractingStateEnteredArgs args) { }
        public void RequestIgnored(InteractionTracker sender, InteractionTrackerRequestIgnoredArgs args) { }
        public void ValuesChanged(InteractionTracker sender, InteractionTrackerValuesChangedArgs args) { }
        internal float ScaleVelocity { get; private set; }
        public void InertiaStateEntered(InteractionTracker sender, InteractionTrackerInertiaStateEnteredArgs args)
        {
            ScaleVelocity = args.ScaleVelocityInPercentPerSecond;
            InertiaVelocities.Add(args.PositionVelocityInPixelsPerSecond);
        }
    }

    private sealed class Host : IDisposable
    {
        private readonly Window _window = new() { Width = 240, Height = 160, Content = new Border() };
        internal Owner Owner { get; } = new();
        internal Window Window => _window;
        internal InteractionTracker Tracker { get; }
        internal Host()
        {
            _window.Show();
            Tracker = ElementComposition.GetElementVisual(_window)!.Compositor.CreateInteractionTracker(Owner);
            Tracker.MaxPosition = new Vector3D(10000, 10000, 0);
        }
        internal void Render()
        {
            for (var i = 0; i < 5; i++)
            {
                Dispatcher.UIThread.RunJobs();
                using var frame = _window.CaptureRenderedFrame();
            }
            Dispatcher.UIThread.RunJobs();
        }
        internal void RenderUntil(Func<bool> completed)
        {
            for (var i = 0; i < 100 && !completed(); i++)
            {
                Thread.Sleep(1);
                Render();
            }
            Assert.True(completed());
        }
        public void Dispose()
        {
            Tracker.Dispose();
            Render();
            _window.Close();
        }
    }
}
