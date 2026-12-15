using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class FrameCommittedBindingTest
{
    [Fact]
    public Task RemovingAnEffectPreservesRegistrationOrderAcrossScopes() => OnUi(() =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var root = window.AnimationRoot;
        using var child = root.CreateChild();
        var events = new List<int>();
        var cancelled = child.ScheduleFrameCommit(() => events.Add(0));
        root.ScheduleFrameCommit(() => events.Add(1));
        child.ScheduleFrameCommit(() => events.Add(2));
        cancelled.Dispose();
        root.ScheduleFrameCommit(() => events.Add(3));

        Send(clock);
        Assert.Equal([1, 2, 3], events);
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BatchCapturesBeforeEffectsRegardlessOfRegistrationOrder(bool effectFirst) => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var source = Animatable.Create(0f);
        var target = new Border { Opacity = .25 };
        using var binding = scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source, value => (double)value);
        void Effect() => _ = source.SnapToAsync(.75f);
        if (effectFirst) scope.ScheduleFrameCommit(Effect);
        await source.SnapToAsync(.5f);
        if (!effectFirst) scope.ScheduleFrameCommit(Effect);
        Assert.Equal(0, target.Opacity);
        Send(clock);
        Assert.Equal(.75f, source.Value);
        Assert.Equal(.5, target.Opacity);
        Send(clock);
        Assert.Equal(.75, target.Opacity);
        Assert.Equal(0, clock.PendingFrameCount);
        await scope.Diagnostics.EndAsync();
        Assert.Equal(.25, target.Opacity);
        window.Close();
    });

    [Fact]
    public Task TransitionKeepsPublicTargetAndCommitsOnlyTheLatestWrite() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var state = new MutableTransitionState<int>(0);
        using var transition = new Transition<int>(state);
        var run = transition.RunFrameCommittedAsync(scope);
        state.TargetState = 1;
        state.TargetState = 2;
        Assert.Equal(2, state.TargetState);
        Assert.Equal(0, transition.TargetState);
        Send(clock);
        Assert.Equal(2, transition.TargetState);
        Assert.Equal(0, transition.Segment.InitialState);
        state.TargetState = 3;
        state.TargetState = 2;
        Send(clock);
        Assert.Equal(2, transition.TargetState);
        transition.UpdateTarget(4);
        Assert.Equal(4, state.TargetState);
        Assert.Equal(4, transition.TargetState);
        state.TargetState = 5;
        await scope.Diagnostics.EndAsync();
        Assert.Equal(AnimationEndReason.ScopeEnded, await run);
        Assert.Equal(4, state.CurrentState);
        Assert.Equal(5, state.TargetState);
        Assert.Equal(5, transition.TargetState);
        Assert.Equal(0, clock.PendingFrameCount);
        state.TargetState = 6;
        Assert.Equal(6, transition.TargetState);
        using var next = window.AnimationRoot.CreateChild();
        var deferred = transition.RunFrameCommittedAsync(next);
        state.TargetState = 7;
        Assert.Equal(6, transition.TargetState);
        var immediate = transition.RunAsync(next);
        Assert.Equal(AnimationEndReason.Interrupted, await deferred);
        Assert.Equal(7, transition.TargetState);
        state.TargetState = 8;
        Assert.Equal(8, transition.TargetState);
        transition.Dispose();
        await immediate;
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Fact]
    public Task FrameCommittedPreviewCoalescesBothPresenceAndValueIncludingNull() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        using var scope = window.AnimationRoot.CreateChild();
        var state = new DeferredTransitionState<string?>("A");
        using var transition = new DeferredTransition<string?>(state);
        var run = transition.RunFrameCommittedAsync(scope);
        state.Defer("B");
        state.Defer(null);
        Assert.True(state.HasPendingTargetState);
        Assert.False(transition.HasPendingTargetState);
        Send(clock);
        Assert.True(transition.HasPendingTargetState);
        Assert.Null(transition.PendingTargetState);
        state.AnimateTo("A");
        state.Defer("C");
        Send(clock);
        Assert.Equal("C", transition.PendingTargetState);
        Assert.Equal("A", transition.TargetState);
        state.AnimateTo("C");
        Assert.True(transition.HasPendingTargetState);
        Assert.Equal("A", transition.TargetState);
        Send(clock);
        Assert.False(transition.HasPendingTargetState);
        Assert.Equal("C", transition.TargetState);
        state.Defer("D");
        await scope.Diagnostics.EndAsync();
        Assert.Equal(AnimationEndReason.ScopeEnded, await run);
        Assert.Equal("D", transition.PendingTargetState);
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Fact]
    public Task TransitionSamplesTheOldSegmentBeforeAnExternalRedirection() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var state = new MutableTransitionState<bool>(false);
        using var transition = new Transition<bool>(state);
        var channel = transition.AnimateValue(new FloatConverter(), on => on ? 100f : 0f,
            _ => new TweenSpec<float>(TimeSpan.FromMilliseconds(100), easing: ComposeEasings.Linear));
        var run = transition.RunFrameCommittedAsync(scope);
        state.TargetState = true;
        Send(clock);
        Assert.Equal(0, channel.Value);
        Send(clock);
        Assert.Equal(0, channel.Value);
        Send(clock);
        Assert.Equal(16, channel.Value, 4);
        state.TargetState = false;
        Send(clock);
        Assert.Equal(32, channel.Value, 4);
        Assert.False(transition.TargetState);
        transition.Dispose();
        await run;
        await scope.Diagnostics.EndAsync();
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Fact]
    public Task SamplingJoinsCurrentFrameAndReentrantEffectWaitsForNextBatch() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var source = Animatable.Create(0d);
        var target = new Border();
        scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source);
        var calls = 0;
        var run = scope.Launch(async ct =>
        {
            await scope.NextFrameAsync(ct);
            await source.SnapToAsync(.5);
            scope.ScheduleFrameCommit(() =>
            {
                calls++;
                scope.ScheduleFrameCommit(() => calls++);
            });
        });
        Send(clock); await run;
        Assert.Equal(.5, target.Opacity);
        Assert.Equal(1, calls);
        Send(clock);
        Assert.Equal(2, calls);
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Fact]
    public Task CancelAndScopeEndRestoreLiveBindingWithoutPendingWrites() => OnUi(async () =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var source = Animatable.Create(.5);
        var underlying = new Border { Opacity = .25 };
        var target = new Border();
        using var original = target.Bind(Visual.OpacityProperty, underlying.GetObservable(Visual.OpacityProperty));
        var binding = scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source);
        var calls = 0;
        var canceled = scope.ScheduleFrameCommit(() => calls++);
        canceled.Dispose();
        await source.SnapToAsync(.75);
        underlying.Opacity = .125;
        binding.Dispose();
        Assert.Equal(.125, target.Opacity);
        Assert.Equal(0, clock.PendingFrameCount);
        scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source);
        scope.ScheduleFrameCommit(() => calls++);
        await source.SnapToAsync(1);
        await scope.Diagnostics.EndAsync();
        Send(clock);
        Assert.Equal(0, calls);
        Assert.Equal(.125, target.Opacity);
        Assert.Equal(0, scope.Diagnostics.BindingCount);
        Assert.Equal(0, scope.Diagnostics.SubscriptionCount);
        Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    });

    [Fact]
    public Task ThrowingEffectIsReportedAndDoesNotLoseOtherCapturedValues() => OnUi(() =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var source = new Sample();
        var target = new Border();
        var error = new InvalidOperationException("commit");
        var failures = new List<AnimationFailureEventArgs>();
        window.AnimationRoot.AnimationFailed += (_, e) => failures.Add(e);
        scope.ScheduleFrameCommit(() => throw error);
        scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source);
        source.Set(.5);
        Send(clock);
        Assert.Equal(.5, target.Opacity);
        Assert.Same(error, Assert.Single(failures).Exception);
        source.Set(.75); Send(clock);
        Assert.Equal(.75, target.Opacity);
        window.Close();
    });

    private static void Send(ManualFrameSource clock)
    {
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task FailedProjectionRestoresItsPropertyWithoutRejectingOtherConsumers() => OnUi(() =>
    {
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock);
        var scope = window.AnimationRoot.CreateChild();
        var source = new Sample();
        var target = new Border { Opacity = .25 };
        var other = new Border();
        var error = new InvalidOperationException("projection");
        var failures = new List<AnimationFailureEventArgs>();
        window.AnimationRoot.AnimationFailed += (_, e) => failures.Add(e);
        scope.BindFrameCommittedValue(target, Visual.OpacityProperty, source,
            value => value > 0 ? throw error : value);
        scope.BindFrameCommittedValue(other, Visual.OpacityProperty, source);
        var calls = 0;
        scope.ScheduleFrameCommit(() => calls++);
        source.Set(.5); Send(clock);
        Assert.Equal(.25, target.Opacity);
        Assert.Equal(.5, other.Opacity);
        Assert.Equal(1, calls);
        Assert.Same(error, Assert.Single(failures).Exception);
        source.Set(.75); Send(clock);
        Assert.Equal(.75, other.Opacity);
        Assert.Single(failures);
        Assert.Equal(1, scope.Diagnostics.BindingCount);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    });

    private sealed class Sample : IAnimationValue<double>
    {
        public double Value { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Set(double value)
        {
            Value = value;
            PropertyChanged?.Invoke(this, new(nameof(Value)));
        }
    }
}
