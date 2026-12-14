using System.ComponentModel;
using Avalonia;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>A complete rectangle target is committed at once, after target measure and placement.</summary>
internal sealed class BoundsAnimationState(Action changed, Action<Exception> failed)
{
    private Animatable<Rect>? _animation;
    private AnimationState<Rect>? _interrupted;
    private long _generation;

    public Rect? Value { get; private set; }
    public Rect? Target { get; private set; }

    // Includes a new request queued behind an old run in the mutation mutex.
    public bool IsRunning { get; private set; }

    public void SnapTo(Rect target)
    {
        Reset();
        Value = target;
        Target = target;
    }

    public void UpdateTarget(Rect target, FrameScope? runScope, BoundsTransform transform)
    {
        LayoutBounds.CheckTarget(target);
        if (runScope is null)
        {
            SnapTo(target);
            return;
        }
        if (Target == target)
        {
            return;
        }

        Target = target;
        Value ??= target;
        if (Value != target || IsRunning)
        {
            Start(runScope, target, transform);
        }
    }

    // Scope cleanup can unwind inline or after the replacement is already running.
    // Capture the frame time and velocity before cancellation and retire the old sender.
    public void Suspend()
    {
        if (IsRunning && _animation is { } animation)
        {
            ++_generation;
            _interrupted = animation.State;
            animation.PropertyChanged -= SampleChanged;
            _animation = null;
        }
    }

    public void Resume(FrameScope runScope, BoundsTransform transform)
    {
        if (_interrupted is not null && Target is { } target)
        {
            Start(runScope, target, transform);
        }
    }

    private void Start(FrameScope scope, Rect target, BoundsTransform transform)
    {
        if (_animation is null)
        {
            _animation = new Animatable<Rect>(new RectConverter(), Value!.Value,
                VisibilityThresholds.Rect, "Animated bounds");
            if (_interrupted is { } interrupted)
            {
                _animation.ResumeFrom(interrupted);
                _interrupted = null;
            }
            _animation.PropertyChanged += SampleChanged;
        }
        IsRunning = true;
        _ = Animate(scope, _animation, target, transform, ++_generation);
    }

    private async Task Animate(FrameScope scope, Animatable<Rect> animation, Rect target,
        BoundsTransform transform, long generation)
    {
        try
        {
            var spec = transform.Create(animation.Value, target)
                ?? throw new InvalidOperationException("BoundsTransform returned a null animation spec.");
            // A user policy may synchronously reset or detach its owner.
            if (generation != _generation)
            {
                return;
            }
            await animation.AnimateToAsync(scope, target, spec);
        }
        catch (Exception error)
        {
            if (generation != _generation)
            {
                return;
            }
            Fail(target, error);
            return;
        }
        if (generation == _generation)
        {
            IsRunning = false;
            Value = animation.Value;
            NotifyChanged();
        }
    }

    private void SampleChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(Animatable<Rect>.Value) or nameof(Animatable<Rect>.IsRunning)) ||
            _animation is not { } animation || !ReferenceEquals(sender, animation))
        {
            return;
        }
        try
        {
            LayoutBounds.CheckSample(animation.Value);
        }
        catch (InvalidOperationException error)
        {
            // Retire the invalid producer before it raises its final IsRunning notification.
            Fail(Target!.Value, error);
            return;
        }
        Value = animation.Value;
        NotifyChanged();
    }

    private void Fail(Rect target, Exception error)
    {
        SnapTo(target);
        NotifyChanged();
        failed(error);
    }

    private void NotifyChanged()
    {
        var generation = _generation;
        try
        {
            changed();
        }
        catch (Exception error)
        {
            // The callback can start a different run before it throws. Never stop that
            // run or call the failing client again to notify it of its own failure.
            if (generation == _generation && Target is { } target)
            {
                SnapTo(target);
            }
            failed(error);
        }
    }

    public void Reset()
    {
        ++_generation;
        IsRunning = false;
        Target = null;
        _interrupted = null;
        Value = null;
        if (_animation is { } animation)
        {
            _animation = null;
            animation.PropertyChanged -= SampleChanged;
            animation.Stop();
        }
    }
}
