// Fixed Core MouseWheelScrollingLogic.kt / TrackpadScrollingLogic.kt, Apache-2.0.
using Avalonia.Threading;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Foundation.Input;

// One stream. Prepare the first batch before starting a user mutation, so a
// subpixel batch cannot interrupt another scroll or start a fling.
internal sealed class NonTouchMotion(float density, DifferentialVelocityTracker velocityTracker, CancellationToken lifetime, int? panId)
{
    internal readonly record struct Sample(float Delta, ulong Time, bool Immediate = false, bool End = false);
    internal int? PanId { get; } = panId;
    internal bool IsPan => PanId.HasValue;
    internal bool NativeInertia { get; set; }
    private readonly Queue<Sample> _events = new();
    private TaskCompletionSource? _changed;
    private Sample _first;
    internal float Density => density;
    internal CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
    internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal void Enqueue(Sample sample)
    {
        _events.Enqueue(sample);
        // Keep queued input on the UI clock. A thread-pool continuation can
        // miss the next frame or even lose a race to the manual 50 ms timeout.
        if (_changed is not { } signal) return;
        _changed = null;
        Dispatcher.UIThread.Post(() => signal.TrySetResult(), DispatcherPriority.Normal);
    }

    internal bool TryBegin()
    {
        if (!_events.TryDequeue(out _first)) return false;
        velocityTracker.Add(_first.Time, _first.Delta);
        if (Sum() is { } pending)
        {
            _first = _first with { Delta = _first.Delta + pending.Delta, End = _first.End || pending.End };
            velocityTracker.Add(pending.Time, pending.Delta);
        }
        return IsPan || MathF.Abs(_first.Delta) >= .5f;
    }

    private Sample? Sum()
    {
        if (!_events.TryDequeue(out var sum)) return null;
        while (_events.TryDequeue(out var next))
            sum = sum with { Delta = sum.Delta + next.Delta, Time = Math.Max(sum.Time, next.Time), End = sum.End || next.End };
        return sum;
    }

    internal async Task<float> ScrollAsync(AnimationChildScope scope, Func<float, float> consume, CancellationToken token)
    {
        if (IsPan)
        {
            // Pan has explicit end events, no wheel threshold, smoothing or timeout.
            do
            {
                if (token.IsCancellationRequested) return 0;
                consume(_first.Delta);
                if (_first.End) break;
                if (_events.Count == 0)
                {
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
                    var frames = scope.RunFramesAsync(_ => true, wait.Token);
                    try
                    {
                        if (!await scope.WaitForSignalAsync((_changed = new()).Task, wait.Token)) return 0;
                    }
                    finally
                    {
                        _changed = null;
                        wait.Cancel();
                        await frames;
                    }
                }
            } while (TryBegin());
            return NativeInertia ? 0 : velocityTracker.Calculate();
        }

        var target = _first.Delta;
        var animation = new AnimationState<float>(new FloatConverter(), 0);
        var threshold = 6 * density;
        var speed = density;
        var required = true;
        while (required && !token.IsCancellationRequested)
        {
            required = false;
            var leftover = target - animation.Value;
            if (_first.Immediate || MathF.Abs(leftover) < threshold)
            {
                consume(leftover);
                required = await WaitNext(50);
            }
            else
            {
                var instant = Math.Sign(leftover) * threshold;
                consume(instant);
                var current = animation.Value + instant;
                animation = new(new FloatConverter(), current, AnimationVector.From(animation.VelocityVector),
                    animation.LastFrameTime, animation.FinishedTime, animation.IsRunning);
                var duration = Math.Min(MathUtils.RoundToInt(MathF.Abs(target - current) / speed), 100);
                var previous = current;
                await SuspendAnimation.AnimateToAsync(scope, animation, target,
                    new TweenSpec<float>(TimeSpan.FromMilliseconds(duration), easing: new Avalonia.Animation.Easings.LinearEasing()), sequentialAnimation: true,
                    block: frame =>
                    {
                        var delta = frame.Value - previous;
                        if (MathF.Abs(delta) >= .5f)
                        {
                            var consumed = consume(delta);
                            if (MathF.Abs(delta - consumed) >= .5f) { frame.CancelAnimation(); return; }
                            previous += delta;
                        }
                        if (Sum() is not { } next) return;
                        velocityTracker.Add(next.Time, next.Delta); target += next.Delta;
                        required = MathF.Abs(target - previous) >= .5f;
                        frame.CancelAnimation();
                    }, cancellationToken: token);
                if (token.IsCancellationRequested) return 0;
                if (!required) required = await WaitNext(50 - duration);
            }
        }
        var velocity = velocityTracker.Calculate();
        return velocity != 0 ? velocity : Math.Sign(target) * MathF.Min(MathF.Abs(target) / 100, speed) * 1000;

        async Task<bool> WaitNext(int milliseconds)
        {
            if (milliseconds <= 0) return false;
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
            if (token.IsCancellationRequested) return false;
            var read = _events.Count > 0 ? Task.FromResult(true)
                : scope.WaitForSignalAsync((_changed = new()).Task, wait.Token);
            var timeout = scope.DelayAsync(TimeSpan.FromMilliseconds(milliseconds), wait.Token);
            var frames = scope.RunFramesAsync(_ => true, wait.Token);
            try
            {
                if (await Task.WhenAny(read, timeout) != read) { await timeout; return false; }
                if (!await read || token.IsCancellationRequested || !_events.TryDequeue(out var next)) return false;
                target = next.Delta; animation = new(new FloatConverter(), 0);
                velocityTracker.Add(next.Time, next.Delta);
                return MathF.Abs(target) >= .5f;
            }
            finally
            {
                _changed = null;
                wait.Cancel();
                await frames;
            }
        }
    }
}
