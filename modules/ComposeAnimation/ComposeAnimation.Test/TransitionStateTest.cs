using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

using Avalonia = global::Avalonia;

public class TransitionStateTest
{
    private static TimeSpan Ms(double value) => TimeSpan.FromMilliseconds(value);

    [Fact]
    public void MutableTarget_UsesSharedStorageAndNotifiesIdle()
    {
        var state = new MutableTransitionState<string>("A");
        TransitionState<string> baseState = state;
        var notifications = new List<string?>();
        state.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);

        Assert.True(state.IsIdle);
        state.TargetState = "B";

        Assert.Equal("A", state.CurrentState);
        Assert.Equal("B", baseState.TargetState);
        Assert.False(state.IsIdle);
        Assert.Equal(new[] { "TargetState", "IsIdle" }, notifications);

        notifications.Clear();
        baseState.TargetState = "C";
        Assert.Equal("C", state.TargetState);
        Assert.Equal(new[] { "TargetState", "IsIdle" }, notifications);
    }

    [Fact]
    public void EqualAssignments_DoNotNotify()
    {
        var state = new MutableTransitionState<string>("A");
        var notifications = new List<string?>();
        state.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);

        state.TargetState = new string('A', 1);
        state.CurrentState = new string('A', 1);
        state.IsRunning = false;

        Assert.Empty(notifications);
        Assert.True(state.IsIdle);
    }

    [Fact]
    public void Idle_RequiresEqualStatesAndStoppedRuntime()
    {
        var state = new MutableTransitionState<int>(0);
        var idleValues = new List<bool>();
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(state.IsIdle)) idleValues.Add(state.IsIdle);
        };

        state.TargetState = 1;
        state.IsRunning = true;
        state.CurrentState = 1;
        Assert.False(state.IsIdle);

        state.IsRunning = false;
        Assert.True(state.IsIdle);
        Assert.Equal(new[] { false, false, false, true }, idleValues);
    }

    [Fact]
    public void Defer_LeavesCurrentRunUnchanged_AndCanReplaceOrClearPendingTarget()
    {
        var state = new DeferredTransitionState<string>("A");
        state.AnimateTo("B");
        state.IsRunning = true;

        state.Defer("C");
        Assert.Equal("A", state.CurrentState);
        Assert.Equal("B", state.TargetState);
        Assert.True(state.IsRunning);
        Assert.True(state.HasPendingTargetState);
        Assert.Equal("C", state.PendingTargetState);

        state.Defer("D");
        Assert.Equal("D", state.PendingTargetState);

        state.Defer("B");
        Assert.False(state.HasPendingTargetState);
        Assert.Null(state.PendingTargetState);
        Assert.Equal("B", state.TargetState);
        Assert.True(state.IsRunning);
    }

    [Fact]
    public void AnimateTo_ClearsDeferredTargetBeforeRequestingDifferentTarget()
    {
        var state = new DeferredTransitionState<string>("A");
        state.Defer("B");
        var notifications = new List<string?>();
        state.PropertyChanged += (_, e) =>
        {
            notifications.Add(e.PropertyName);
            Assert.False(state.HasPendingTargetState);
            Assert.Null(state.PendingTargetState);
        };

        state.AnimateTo("C");

        Assert.Equal("A", state.CurrentState);
        Assert.Equal("C", state.TargetState);
        Assert.False(state.IsRunning);
        Assert.Equal(new[] { "PendingTargetState", "HasPendingTargetState", "TargetState" }, notifications);
    }

    [Fact]
    public void DeferredDefaultValue_IsDistinctFromNoPendingTarget()
    {
        var state = new DeferredTransitionState<int>(1);
        var observed = new List<(bool HasValue, int Value)>();
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(state.PendingTargetState))
                observed.Add((state.HasPendingTargetState, state.PendingTargetState));
        };

        Assert.False(state.HasPendingTargetState);
        state.Defer(0);
        Assert.True(state.HasPendingTargetState);
        Assert.Equal(0, state.PendingTargetState);
        state.Defer(0);
        state.AnimateTo(0);

        Assert.False(state.HasPendingTargetState);
        Assert.Equal(0, state.TargetState);
        Assert.Equal(new[] { (true, 0), (false, 0) }, observed);
    }

    [Fact]
    public void NullableStates_SupportNullAsARealTarget()
    {
        var mutable = new MutableTransitionState<string?>(null);
        Assert.True(mutable.IsIdle);
        mutable.TargetState = "A";
        Assert.False(mutable.IsIdle);
        mutable.TargetState = null;
        Assert.True(mutable.IsIdle);

        var deferred = new DeferredTransitionState<string?>("A");
        deferred.Defer(null);
        Assert.True(deferred.HasPendingTargetState);
        Assert.Null(deferred.PendingTargetState);
        deferred.AnimateTo(null);
        Assert.False(deferred.HasPendingTargetState);
        Assert.Null(deferred.TargetState);
    }

    [Fact]
    public async Task SeekableSeek_SamplesTheWholeTransitionTree()
    {
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var value = transition.AnimateDouble(s => s ? 100 : 0, _ =>
            new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));

        await state.SeekToAsync(true, 0.25);

        Assert.Equal(0.25, state.Fraction);
        Assert.Equal(25, value.Value, 8);
        Assert.True(transition.IsSeeking);
        Assert.False(transition.IsRunning);
    }

    [Fact]
    public async Task SeekableSeek_UpdatesChildTransitionTimeline()
    {
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var child = transition.CreateChildTransition(s => s);
        var value = child.AnimateDouble(s => s ? 200 : 0, _ =>
            new TweenSpec<double>(Ms(200), easing: new Avalonia.Animation.Easings.LinearEasing()));

        await state.SeekToAsync(true, 0.25);

        Assert.Equal(50, value.Value, 8);
        Assert.Equal(transition.PlayTime, child.PlayTime);
        Assert.True(child.IsSeeking);
    }

    [Fact]
    public Task SeekableCompletionCommitsTheEntireTree() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var root = new Transition<int>(state);
            var child = root.CreateChildTransition(value => value == 0);
            var leaf = child.CreateChildTransition(value => value ? "open" : "closed");
            leaf.AnimateDouble(value => value == "open" ? 1 : 0, _ => new TweenSpec<double>(Ms(100)));
            await state.SeekToAsync(window.AnimationRoot, 1, .25);
            Assert.True(child.CurrentState);
            Assert.False(child.TargetState);
            var playback = state.AnimateToAsync(window.AnimationRoot);
            clock.Pump(Ms(0));
            clock.Pump(Ms(120));
            Assert.True(playback.IsCompletedSuccessfully);
            Assert.True(await playback);
            Assert.Equal(1, state.CurrentState);
            Assert.False(child.CurrentState);
            Assert.Equal("closed", leaf.CurrentState);
            Assert.False(leaf.IsSeeking);
            Assert.False(leaf.IsRunning);
            Assert.Equal(TimeSpan.Zero, leaf.PlayTime);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task SeekableAnimate_UsesClockAndReturnsToIdle() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var value = transition.AnimateDouble(s => s ? 100 : 0, _ =>
            new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));

        var running = state.AnimateToAsync(window.AnimationRoot, true);
        Assert.Equal(1, clock.PendingFrameCount);
        clock.Pump(Ms(0));
        Assert.False(transition.IsRunning);
        clock.Pump(Ms(50));
        Assert.Equal(50, value.Value, 8);
        Assert.True(state.Fraction > 0 && state.Fraction < 1);
        Assert.True(transition.IsRunning);
        clock.Pump(Ms(25));
        Assert.Equal(75, value.Value, 8);
        Assert.True(transition.IsRunning);
        clock.Pump(Ms(100));
        await running;

        Assert.Equal(100, value.Value, 8);
        Assert.Equal(0, state.Fraction);
        Assert.True(state.CurrentState);
        Assert.True(state.TargetState);
        Assert.False(transition.IsSeeking);
        Assert.False(transition.IsRunning);
        window.Close();
    });

    private sealed class InvalidProgressEasing : Avalonia.Animation.Easings.Easing
    {
        public override double Ease(double progress) => double.NaN;
    }

    [Fact]
    public Task SeekableAnimate_InvalidProgressFinishesAtTarget() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<bool>(false);
            using var transition = new Transition<bool>(state);
            var value = transition.AnimateDouble(s => s ? 100 : 0, _ => new TweenSpec<double>(Ms(100)));
            var run = state.AnimateToAsync(window.AnimationRoot, true,
                new TweenSpec<double>(Ms(100), easing: new InvalidProgressEasing()));
            clock.Pump(Ms(0));
            clock.Pump(Ms(16));
            Assert.True(run.IsCompleted);
            Assert.True(await run);
            Assert.True(state.CurrentState);
            Assert.Equal(100, value.Value);
            Assert.Equal(0, state.Fraction);
            Assert.False(transition.IsSeeking);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ScopedSeek_InvalidInitialProgressReleasesInterruptedChannel() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var transition = new Transition<int>(state);
            var value = transition.AnimateDouble(s => s * 100, _ =>
                new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));
            var first = state.AnimateToAsync(window.AnimationRoot, 1,
                new TweenSpec<double>(Ms(100), easing: new InvalidProgressEasing()));
            clock.Pump(Ms(0));
            var second = state.SeekToAsync(window.AnimationRoot, 2, .5);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(await first);
            Assert.Equal(.5, state.Fraction);
            clock.Pump(Ms(16));
            Assert.True(second.IsCompleted);
            Assert.True(await second);
            Assert.Equal(.5, state.Fraction);
            Assert.Equal(150, value.Value, 6);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ScopedSeek_DrivesInterruptedChildrenWhileHoldingTheRequestedFraction() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var transition = new Transition<int>(state);
            var child = transition.CreateChildTransition(s => s);
            var linear = new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing());
            var moving = child.AnimateDouble(s => s == 1 ? 100 : 0, _ => linear);
            var unchangedTarget = child.AnimateDouble(s => s > 0 ? 100 : 0, _ => linear);
            await state.SeekToAsync(window.AnimationRoot, 1, .25);
            var interrupted = state.SeekToAsync(window.AnimationRoot, 2, .5);
            Assert.False(interrupted.IsCompleted);
            Assert.Equal(12.5, moving.Value, 6);
            Assert.Equal(25, unchangedTarget.Value, 6);
            transition.RefreshAnimations();
            clock.Pump(Ms(0));
            clock.Pump(Ms(25));
            Assert.Equal(.5, state.Fraction);
            Assert.Equal(25, moving.Value, 6);
            Assert.Equal(50, unchangedTarget.Value, 6);
            clock.Pump(Ms(50));
            Assert.True(await interrupted);
            Assert.Equal(50, moving.Value, 6);
            Assert.Equal(100, unchangedTarget.Value, 6);
            Assert.False(transition.IsRunning);
            Assert.True(transition.IsSeeking);
            Assert.Equal(2, state.TargetState);
            Assert.Equal(1, state.CurrentState);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task UpdatingGestureProgressKeepsThePreviousChannelsFrameTime() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var transition = new Transition<int>(state);
            var channel = transition.AnimateDouble(s => s > 0 ? 100 : 0, _ =>
                new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));
            await state.SeekToAsync(window.AnimationRoot, 1, .25);
            var first = state.SeekToAsync(window.AnimationRoot, 2, .5);
            clock.Pump(Ms(0));
            clock.Pump(Ms(25));
            Assert.Equal(50, channel.Value, 6);
            var second = state.SeekToAsync(window.AnimationRoot, 2, .75);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(.75, state.Fraction);
            clock.Pump(Ms(25));
            Assert.Equal(75, channel.Value, 6);
            Assert.Equal(.75, state.Fraction);
            clock.Pump(Ms(25));
            Assert.False(await first);
            Assert.True(await second);
            Assert.Equal(100, channel.Value, 6);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ImmediateSeekOrSnapReplacesMovingInitialValues(bool snap) => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var transition = new Transition<int>(state);
            var linear = new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing());
            var value = transition.AnimateDouble(s => s * 100, _ => linear);
            await state.SeekToAsync(window.AnimationRoot, 1, .25);
            var running = state.SeekToAsync(window.AnimationRoot, 2, .5);
            clock.Pump(Ms(0));
            clock.Pump(Ms(25));
            if (snap) await state.SnapToAsync(2);
            else await state.SeekToAsync(2, .75);
            Assert.False(await running);
            clock.Pump(Ms(200));
            Assert.Equal(snap ? 200 : 175, value.Value, 6);
            Assert.False(transition.IsRunning);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task SeekablePlayback_SamplesJustBelowMillisecondBoundary() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<bool>(false);
            using var transition = new Transition<bool>(state);
            transition.AnimateDouble(s => s ? 1 : 0, _ => new TweenSpec<double>(Ms(400)));
            var run = state.AnimateToAsync(window.AnimationRoot, true);
            clock.Pump(Ms(0));
            clock.Pump(Ms(48));
            // 48 / 400 as a Float seeks to 47,999,999 ns, which belongs to millisecond 47.
            Assert.Equal(479999, transition.PlayTime.Ticks);
            clock.Pump(Ms(400));
            Assert.True(await run);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task SeekableAnimate_TraversesOnlyTheRemainingDurationAfterSeek() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var value = transition.AnimateDouble(s => s ? 100 : 0, _ =>
            new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));
        await state.SeekToAsync(true, .72);
        var run = state.AnimateToAsync(window.AnimationRoot, true);
        clock.Pump(Ms(0));
        clock.Pump(Ms(16));
        Assert.Equal(88, value.Value, 8);
        clock.Pump(Ms(12));
        Assert.True(run.IsCompleted);
        Assert.True(await run);
        Assert.Equal(100, value.Value);
        window.Close();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SeekablePlayback_PreservesRunningUntilManualSeekOrCancellation(bool cancel) => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var child = transition.CreateChildTransition(s => s);
        child.AnimateDouble(s => s ? 100 : 0, _ => new TweenSpec<double>(Ms(100)));
        using var cancellation = new CancellationTokenSource();
        var playback = state.AnimateToAsync(window.AnimationRoot, true, cancellationToken: cancellation.Token);
        clock.Pump(Ms(0));
        clock.Pump(Ms(25));
        var stopped = new List<string>();
        transition.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(transition.IsRunning) && !transition.IsRunning) stopped.Add("parent");
        };
        child.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(child.IsRunning) && !child.IsRunning) stopped.Add("child");
        };
        clock.Pump(Ms(50));
        transition.RefreshAnimations();
        Assert.True(transition.IsRunning);
        Assert.True(child.IsRunning);
        Assert.Empty(stopped);

        if (cancel) cancellation.Cancel();
        else await state.SeekToAsync(0.4);
        Assert.False(await playback);
        Assert.False(transition.IsRunning);
        Assert.False(child.IsRunning);
        Assert.True(transition.IsSeeking);
        Assert.True(child.IsSeeking);
        window.Close();
    });

    [Fact]
    public async Task SeekableSnap_StopsAndSnapsAnimations()
    {
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var value = transition.AnimateDouble(s => s ? 100 : 0, _ =>
            new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));

        await state.SeekToAsync(true, 0.5);
        await state.SnapToAsync(false);

        Assert.Equal(0, value.Value, 8);
        Assert.False(state.CurrentState);
        Assert.False(state.TargetState);
        Assert.False(transition.IsSeeking);
        Assert.False(transition.IsRunning);
    }

    [Fact]
    public Task RetargetingPlaybackAdvancesOnlyPreviousChannelsOnTheCompositionFrame() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        try
        {
            var state = new SeekableTransitionState<int>(0);
            using var transition = new Transition<int>(state);
            var linear = new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing());
            var moving = transition.AnimateDouble(s => s == 1 ? 100 : 0, _ => linear);
            var sameTarget = transition.AnimateDouble(s => s > 0 ? 100 : 0, _ => linear);
            var first = state.AnimateToAsync(window.AnimationRoot, 1);
            clock.Pump(Ms(0));
            clock.Pump(Ms(25));
            Assert.Equal(.25, state.Fraction);

            // Transition.kt calls doOneFrame before creating the new currentAnimation.
            var second = state.AnimateToAsync(window.AnimationRoot, 2);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(await first);
            clock.Pump(Ms(25));
            Assert.Equal(0, state.Fraction);
            Assert.Equal(50, sameTarget.Value, 6);
            Assert.Equal(50, moving.Value, 6);
            clock.Pump(Ms(25));
            Assert.Equal(.25, state.Fraction);
            Assert.Equal(75, sameTarget.Value, 6);
            Assert.Equal(56.25, moving.Value, 6);
            clock.Pump(Ms(100));
            Assert.True(await second);
            Assert.Equal(0, moving.Value);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task SeekableOperations_CancelThePreviousOperation() => OnUi(async () =>
    {
        var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var state = new SeekableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var value = transition.AnimateDouble(s => s ? 100 : 0, _ =>
            new TweenSpec<double>(Ms(100), easing: new Avalonia.Animation.Easings.LinearEasing()));

        var first = state.AnimateToAsync(window.AnimationRoot, true);
        clock.Pump(Ms(0));
        clock.Pump(Ms(25));
        var second = state.AnimateToAsync(window.AnimationRoot, false);
        clock.Pump(Ms(25));
        clock.Pump(Ms(50));
        clock.Pump(Ms(150));

        Assert.False(await first);
        await second;
        Assert.Equal(0, value.Value, 8);
        Assert.False(transition.IsSeeking);
        window.Close();
    });
}
