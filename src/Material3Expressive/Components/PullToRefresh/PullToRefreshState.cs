// PullToRefresh.kt / PullToRefreshStateImpl, pinned AndroidX baseline; Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

/// <summary>Hoisted pull distance, including overshoot beyond the refresh threshold.</summary>
/// <remarks>Animated operations require a mounted host or indicator. SnapToAsync also works before mounting.</remarks>
public class PullToRefreshState : AvaloniaObject, IPullToRefreshState
{
    public static readonly DirectProperty<PullToRefreshState, float> DistanceFractionProperty =
        AvaloniaProperty.RegisterDirect<PullToRefreshState, float>(nameof(DistanceFraction), state => state.DistanceFraction);
    public static readonly DirectProperty<PullToRefreshState, bool> IsAnimatingProperty =
        AvaloniaProperty.RegisterDirect<PullToRefreshState, bool>(nameof(IsAnimating), state => state.IsAnimating);

    private readonly Animatable<float> _animation;
    private readonly Foundation.Motion.StateAnimationHost _host = new("Pull-to-refresh state");
    private float _distanceFraction;
    private bool _isAnimating;

    public PullToRefreshState() : this(0) { }
    public PullToRefreshState(float initialDistanceFraction)
    {
        _distanceFraction = initialDistanceFraction;
        // The upstream constructor uses the generic Animatable factory, whose default
        // Float visibility threshold is .01. It does not clamp values or install bounds.
        _animation = new Animatable<float>(new FloatConverter(), initialDistanceFraction, .01f);
        _animation.PropertyChanged += AnimationChanged;
    }

    public float DistanceFraction => _distanceFraction;
    public new bool IsAnimating => _isAnimating;
    /// <summary>Saves only the current distance, including overshoot. Owners, velocity and running jobs are transient.</summary>
    public float Save() => DistanceFraction;
    public static PullToRefreshState Restore(float distanceFraction) => new(distanceFraction);

    public virtual Task AnimateToThresholdAsync(CancellationToken cancellationToken = default) => AnimateToAsync(1, cancellationToken: cancellationToken);
    public virtual Task AnimateToHiddenAsync(CancellationToken cancellationToken = default) => AnimateToAsync(0, cancellationToken: cancellationToken);
    public virtual async Task SnapToAsync(float distanceFraction, CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (!await _animation.SnapToAsync(distanceFraction, cancellationToken))
            throw new OperationCanceledException(cancellationToken);
    }

    /// <summary>Animates the shared distance using a custom specification, preserving velocity, notifications and mounted-consumer lifetime.</summary>
    /// <remarks>Derived states can override the threshold/hidden operations to select their own motion.
    /// A null specification uses the same default spring as the standard state.</remarks>
    protected async Task AnimateToAsync(float target, IFiniteAnimationSpec<float>? animationSpec = null,
        CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        var scope = _host.Scope is { } active && !active.Lifetime.IsCancellationRequested ? active
            : throw new InvalidOperationException("Mount a pull-to-refresh host or indicator before animating its state. Use SnapToAsync to set an initial distance.");
        // Animatable reports interruption as data. This suspend-style API returns
        // Task, so dropping the result would acknowledge a canceled pre-fling.
        var result = await _animation.AnimateToAsync(scope, target, animationSpec, cancellationToken: cancellationToken);
        if (result.EndReason is AnimationEndReason.Interrupted or AnimationEndReason.Canceled or AnimationEndReason.ScopeEnded)
            throw new OperationCanceledException(cancellationToken);
    }

    internal void Attach(Control owner) => _host.Attach(owner);
    internal void Detach(Control owner) => _host.Detach(owner);

    private void AnimationChanged(object? sender, PropertyChangedEventArgs e)
    {
        SetAndRaise(DistanceFractionProperty, ref _distanceFraction, _animation.Value);
        SetAndRaise(IsAnimatingProperty, ref _isAnimating, _animation.IsRunning);
    }
}
