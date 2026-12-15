using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Animates one rectangle computed by a native layout. Retain an instance per
/// moving item and arrange the item at the result of <see cref="Approach"/>.
/// Detaching the owner forgets the coordinate system.
/// </summary>
/// <remarks>
/// For a caller-driven timeline use <see cref="BoundsTracker"/>. For movement
/// between slots assigned by an existing panel use <see cref="MotionSlot"/>.
/// </remarks>
public sealed class BoundsMotion : IDisposable
{
    private readonly Control _owner;
    private readonly Action _invalidate;
    private readonly BoundsAnimationState _state;
    private readonly BoundsTransform _transform = new();
    private readonly IFiniteAnimationSpec<Rect> _defaultSpec;
    private readonly ScopeResumeBinding _binding;
    private bool _disposed;

    /// <param name="owner">The control owning the local layout and frame scope.</param>
    /// <param name="invalidate">Requests another layout sample. Defaults to InvalidateArrange.</param>
    public BoundsMotion(Control owner, Action? invalidate = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
        _defaultSpec = _transform.Spec;
        _invalidate = invalidate ?? owner.InvalidateArrange;
        _state = new BoundsAnimationState(OnChanged, OnFailure);
        _binding = new ScopeResumeBinding(owner, owner.IsAttachedToVisualTree, Reset, _state.Preserve);
        owner.DetachedFromVisualTree += OnDetached;
        owner.AddHandler(AnimationScope.ScopeChangedEvent, OnScopeChanged, handledEventsToo: true);
    }

    /// <summary>Displayed bounds with a non-negative size, or null before placement and after reset.</summary>
    public Rect? Value => _state.Value is { } sample ? LayoutBounds.Display(sample) : null;

    /// <summary>The requested destination, or null before placement and after reset.</summary>
    public Rect? Target => _state.Target;

    /// <summary>True until the current request settles, is replaced with a snap or is reset.</summary>
    public bool IsRunning => _state.IsRunning;

    /// <summary>
    /// The first rectangle is placed immediately. A changed destination picks
    /// up the last sample and velocity. The spec is chosen on a target change.
    /// </summary>
    public Rect Approach(Rect target, IFiniteAnimationSpec<Rect>? spec = null)
    {
        _owner.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        LayoutBounds.CheckTarget(target);
        if (!_owner.IsAttachedToVisualTree())
        {
            return target;
        }
        if (_state.Value is null)
        {
            _state.SnapTo(target);
        }
        else if (_state.Target != target)
        {
            var scope = AnimationScope.Get(_owner);
            // Get can synchronously replace a stale scope and run user handlers.
            if (_disposed || _state.Value is null)
            {
                return target;
            }
            _binding.Reset();
            _binding.Bind(scope);
            _transform.Spec = spec ?? _defaultSpec;
            _state.UpdateTarget(target, scope, _transform);
        }
        return Value ?? target;
    }

    /// <summary>
    /// Cancels motion and places the item at the given rectangle immediately.
    /// Use the returned value in this layout pass. It becomes the next origin.
    /// </summary>
    public Rect SnapTo(Rect target)
    {
        _owner.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        LayoutBounds.CheckTarget(target);
        if (_owner.IsAttachedToVisualTree())
        {
            ReleaseScope();
            _state.SnapTo(target);
        }
        return target;
    }

    /// <summary>Stops the current run and forgets its origin, for example when reusing a container.</summary>
    public void Reset()
    {
        _owner.VerifyAccess();
        ReleaseScope();
        _state.Reset();
    }

    private void ReleaseScope()
    {
        _binding.Reset();
        _transform.Spec = _defaultSpec;
    }

    private void OnChanged()
    {
        if (!IsRunning)
        {
            ReleaseScope();
        }
        _invalidate();
    }

    private void OnFailure(Exception error)
    {
        if (!IsRunning)
        {
            ReleaseScope();
        }
        AnimationScope.ReportError(_owner, error);
    }

    private void OnScopeChanged(object? sender, AnimationScopeChangedEventArgs e)
    {
        _binding.Handle(e, scope =>
        {
            _state.Resume(scope, _transform);
            return true;
        }, Reset);
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Reset();

    /// <summary>Releases a tracker whose lifetime is shorter than its owner's.</summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            Reset();
            _owner.DetachedFromVisualTree -= OnDetached;
            _owner.RemoveHandler(AnimationScope.ScopeChangedEvent, OnScopeChanged);
            _disposed = true;
        }
    }
}
