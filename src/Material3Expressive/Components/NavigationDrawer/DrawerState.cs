using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

public enum DrawerValue { Closed, Open }

/// <summary>Hoisted two-anchor drawer state. CurrentValue is the last settled value, including during an animation.</summary>
public sealed class DrawerState : AvaloniaObject
{
    public static readonly DirectProperty<DrawerState, DrawerValue> CurrentValueProperty = AvaloniaProperty.RegisterDirect<DrawerState, DrawerValue>(nameof(CurrentValue), s => s.CurrentValue);
    public static readonly DirectProperty<DrawerState, DrawerValue> TargetValueProperty = AvaloniaProperty.RegisterDirect<DrawerState, DrawerValue>(nameof(TargetValue), s => s.TargetValue);
    public static readonly DirectProperty<DrawerState, double> CurrentOffsetProperty = AvaloniaProperty.RegisterDirect<DrawerState, double>(nameof(CurrentOffset), s => s.CurrentOffset);
    public static readonly DirectProperty<DrawerState, bool> IsAnimationRunningProperty = AvaloniaProperty.RegisterDirect<DrawerState, bool>(nameof(IsAnimationRunning), s => s.IsAnimationRunning);
    public static readonly DirectProperty<DrawerState, bool> IsOpenProperty = AvaloniaProperty.RegisterDirect<DrawerState, bool>(nameof(IsOpen), s => s.IsOpen);
    public static readonly DirectProperty<DrawerState, bool> IsClosedProperty = AvaloniaProperty.RegisterDirect<DrawerState, bool>(nameof(IsClosed), s => s.IsClosed);

    private DrawerValue _current, _target, _anchorValue;
    private double _currentOffset = double.NaN;
    private bool _running, _dragging;
    private HorizontalDrag? _input;
    private readonly DragCoordinates<NavigationDrawer> _coordinates = new();
    private static readonly IDecayAnimationSpec<float> Decay = DecayAnimationSpec.ExponentialDecay<float>();
    private readonly Foundation.Motion.StateAnimationHost _host = new("Drawer state", allowWindowTransfer: true);
    private CancellationTokenSource? _mutation, _restart;
    private DrawerValue? _animationTarget;
    private float _offset = float.NaN, _velocity;
    private DragExtent _extent = new(float.NaN, 1);
    private DragExtent? _pendingAnchors;
    private readonly Func<DrawerValue, bool> _confirm;

    public DrawerState() : this(DrawerValue.Closed) { }
    public DrawerState(DrawerValue initialValue, Func<DrawerValue, bool>? confirmStateChange = null)
    {
        _current = _target = _anchorValue = initialValue;
        _confirm = confirmStateChange ?? (_ => true);
    }
    /// <summary>The last settled value, retained while the drawer animates toward its target.</summary>
    public DrawerValue CurrentValue => _current;
    /// <summary>The active animation target, or the anchor nearest the current offset. Before the first layout, this defaults to the current anchor.</summary>
    public DrawerValue TargetValue => _target;
    /// <summary>Logical start-axis offset in DIP; NaN before the first layout.</summary>
    public double CurrentOffset => _currentOffset;
    public bool IsAnimationRunning => _running;
    public bool IsOpen => CurrentValue == DrawerValue.Open;
    public bool IsClosed => !IsOpen;
    public Task OpenAsync(CancellationToken cancellationToken = default) => Animate(DrawerValue.Open, _velocity, cancellationToken);
    public Task CloseAsync(CancellationToken cancellationToken = default) => Animate(DrawerValue.Closed, _velocity, cancellationToken);

    /// <summary>Animates the mounted drawer to the requested anchor using a physical-pixel offset specification.</summary>
    /// <remarks>The animation starts with the current velocity. Replacing the operation or detaching its last owner cancels the returned task.</remarks>
    public Task AnimateToAsync(DrawerValue targetValue, IAnimationSpec<float> animationSpec,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(animationSpec);
        return Animate(targetValue, _velocity, cancellationToken, animationSpec);
    }

    /// <summary>Moves immediately to an anchor. May be used before mounting the drawer.</summary>
    /// <remarks>When anchors exist, the offset changes before confirmation. A veto preserves the last settled value.</remarks>
    public Task SnapToAsync(DrawerValue value, CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        CancelMutation();
        if (!float.IsNaN(ClosedPx)) UpdateOffset(Position(value));
        // anchoredDrag runs the body before confirmValueChange; veto does not undo its offset.
        if (Confirm(value)) SetSettled(value);
        Refresh();
        return Task.CompletedTask;
    }

    internal bool Confirm(DrawerValue value) => _confirm(value);
    internal float OffsetPx => _offset;
    internal float ClosedPx => -_extent.WidthPx;
    internal void Attach(NavigationDrawer owner) => _host.Attach(owner);

    internal void Detach(NavigationDrawer owner)
    {
        var moving = _mutation is not null;
        if (_host.Detach(owner))
        {
            _pendingAnchors = null;
            // A pointer captured in a surviving window does not belong to the old clock.
            if (moving && _host.Primary is not null)
            {
                // Do not turn a canceled operation into a new confirmation or dismissal.
                _velocity = 0;
                _anchorValue = CurrentValue;
                _offset = Position(CurrentValue);
            }
            if (!_dragging || _host.Primary is null) CancelMutation();
        }
        if (_coordinates.Remove(owner) is { } next) TakeOver(next);
    }

    internal float LayoutOffset(NavigationDrawer view, double width, double density)
    {
        if (!_coordinates.Measure(view, width, density, out var size))
            return ProjectOffset(size);
        UpdateAnchors(size);
        return _offset;
    }

    private float ProjectOffset(DragExtent size) =>
        _extent.WidthPx == 0 && IsClosed ? -size.WidthPx : size.Project(_offset, _extent);

    private void TakeOver(NavigationDrawer view)
    {
        if (!_coordinates.TakeOver(view, out var size)) return;
        _pendingAnchors = null;
        if (_extent == size) return;
        // Changing views must not run closestAnchor on an offset from a different coordinate system.
        _offset = ProjectOffset(size);
        _velocity = size.Project(_velocity, _extent);
        _extent = size;
        _restart?.Cancel();
        Refresh();
    }

    private void UpdateAnchors(DragExtent size)
    {
        if (_extent == size) { _pendingAnchors = null; return; }
        if (_mutation is null || _host.Scope is not { } scope)
        {
            _pendingAnchors = null;
            ApplyAnchors(size);
            return;
        }
        var queued = _pendingAnchors.HasValue;
        _pendingAnchors = size;
        if (queued) return;
        _ = scope.Launch(async ct =>
        {
            // The remeasure sees the position written by the next animation frame.
            if (!await scope.WaitForNextFrameAsync(ct) || _pendingAnchors is not { } next) return;
            _pendingAnchors = null;
            ApplyAnchors(next);
        }, "Drawer anchors update");
    }

    private void ApplyAnchors(DragExtent size)
    {
        _extent = size;
        var target = float.IsNaN(_offset) ? TargetValue : Closest(_offset);
        if (_mutation is not null || _dragging)
        {
            _animationTarget = target;
            _restart?.Cancel();
        }
        else { UpdateOffset(Position(target)); SetSettled(target); }
        Refresh();
    }
    internal void BeginDrag(HorizontalDrag? input = null, NavigationDrawer? view = null)
    {
        CancelMutation();
        if (view is not null) TakeOver(view);
        _dragging = true;
        _input = input;
    }

    internal void DragBy(float delta)
    {
        UpdateOffset(Math.Clamp(_offset + delta, ClosedPx, 0));
        Refresh();
    }

    internal void CancelDrag()
    {
        _input = null;
        _dragging = false;
        _animationTarget = null;
        Refresh();
    }

    internal Task EndDrag(float velocity)
    {
        CancelDrag();
        var closest = Closest(_offset);
        if (Math.Abs(_offset - Position(closest)) < .5f && Confirm(closest)) SetSettled(closest);
        var previous = _anchorValue;
        var target = ComputeTarget(velocity);
        return Animate(Confirm(target) ? target : previous, velocity, default, settle: true);
    }

    private DrawerValue ComputeTarget(float velocity)
    {
        if (velocity == 0) return Closest(_offset);
        if (_offset <= ClosedPx) return DrawerValue.Closed;
        if (_offset >= 0) return DrawerValue.Open;
        if (Math.Abs(velocity) >= 400 * _extent.Density) return velocity > 0 ? DrawerValue.Open : DrawerValue.Closed;
        // The half-distance tie is resolved in the direction of travel.
        return _offset > ClosedPx / 2 || (_offset == ClosedPx / 2 && velocity > 0) ? DrawerValue.Open : DrawerValue.Closed;
    }

    private static bool CanDecayTo(float initial, float velocity, float target)
    {
        if (velocity == 0 || velocity * (target - initial) < 0) return false;
        var projected = Decay.CalculateTargetValue(initial, velocity);
        return velocity > 0 ? projected >= target : projected <= target;
    }

    private float Position(DrawerValue value) => value == DrawerValue.Open ? 0 : ClosedPx;
    private DrawerValue Closest(float offset) => Math.Abs(offset - ClosedPx) < Math.Abs(offset) ? DrawerValue.Closed : DrawerValue.Open;
    private Task Animate(DrawerValue value, float velocity, CancellationToken cancellationToken,
        IAnimationSpec<float>? animationSpec = null, bool settle = false)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        if (_host.Scope is not { } scope || scope.Lifetime.IsCancellationRequested)
            throw new InvalidOperationException("Mount a drawer before animating. Use the constructor or SnapToAsync to seed its state.");
        CancelMutation();
        var mutation = CancellationTokenSource.CreateLinkedTokenSource(scope.Lifetime, cancellationToken);
        _mutation = mutation; _animationTarget = value; Refresh();
        var operationToken = mutation.Token;
        var operation = scope.Launch(async _ =>
        {
            try
            {
                if (float.IsNaN(ClosedPx)) { if (Confirm(value)) SetSettled(value); return; }
                while (true)
                {
                    using var restart = CancellationTokenSource.CreateLinkedTokenSource(mutation.Token);
                    _restart = restart;
                    var latest = _animationTarget!.Value;
                    var target = Position(latest);
                    var initial = float.IsNaN(_offset) ? 0 : _offset;
                    var animation = new AnimationState<float>(new FloatConverter(), initial, AnimationVector.From([velocity]));
                    try
                    {
                        if (settle && initial != target && CanDecayTo(initial, velocity, target))
                        {
                            var previous = initial;
                            await SuspendAnimation.AnimateDecayAsync(scope, animation, Decay, block: frame =>
                            {
                                var crossed = frame.Value < target && previous > target || frame.Value > target && previous < target;
                                UpdateOffset(crossed ? target : frame.Value, frame.Velocity);
                                previous = _offset; Refresh();
                                if (crossed) frame.CancelAnimation();
                            }, cancellationToken: restart.Token);
                        }
                        else if (!settle || initial != target)
                        {
                            // NavigationDrawer.kt captures this tween in the anchored state constructor.
                            IAnimationSpec<float> spec = settle ? new TweenSpec<float>(TimeSpan.FromMilliseconds(256)) : animationSpec ?? Spring(latest);
                            await SuspendAnimation.AnimateToAsync(scope, animation, target, spec, block: frame => { UpdateOffset(frame.Value, frame.Velocity); Refresh(); }, cancellationToken: restart.Token);
                        }
                        if (mutation.IsCancellationRequested || scope.Lifetime.IsCancellationRequested) return;
                        if (restart.IsCancellationRequested) { velocity = _velocity; continue; }
                        if (Confirm(value)) { UpdateOffset(Position(value), _velocity); SetSettled(value); }
                        break;
                    }
                    catch (OperationCanceledException) when (!mutation.IsCancellationRequested && restart.IsCancellationRequested)
                    { velocity = _velocity; }
                    finally { if (_restart == restart) _restart = null; }
                }
            }
            finally
            {
                if (_mutation == mutation) { _mutation = null; _animationTarget = null; Refresh(); }
                mutation.Dispose();
            }
        }, "Drawer anchored animation");
        // A custom animateTo exposes interruption to its awaiting caller. Existing open/close
        // retain their completion convention.
        return animationSpec is null ? operation : operation.WaitAsync(operationToken);

    }
    private IAnimationSpec<float> Spring(DrawerValue value)
    {
        var owner = (NavigationDrawer)_host.Primary!;
        var spec = value == DrawerValue.Open ? owner.OpenAnimation : owner.CloseAnimation;
        if (spec.Stiffness <= 0)
            throw new InvalidOperationException("NavigationDrawer motion configuration is not ready. Provide the requested open/close animation before changing its state.");
        return new SpringSpec<float>((float)spec.DampingRatio, (float)spec.Stiffness, .01f);
    }
    private void UpdateOffset(float offset, float velocity = 0)
    {
        var previous = _offset; _offset = offset; _velocity = velocity;
        if (float.IsNaN(previous)) return;
        var next = offset >= previous ? DrawerValue.Open : DrawerValue.Closed;
        if (Math.Abs(offset - Position(_anchorValue)) >= -ClosedPx / 2 && Confirm(next)) _anchorValue = next;
    }
    private void SetSettled(DrawerValue value)
    {
        var wasOpen = IsOpen;
        SetAndRaise(CurrentValueProperty, ref _current, value); _anchorValue = value;
        if (wasOpen != IsOpen) { RaisePropertyChanged(IsOpenProperty, wasOpen, IsOpen); RaisePropertyChanged(IsClosedProperty, !wasOpen, IsClosed); }
    }
    private void CancelMutation()
    {
        _input?.Release();
        _input = null;
        _dragging = false;
        _mutation?.Cancel(); _mutation = null; _animationTarget = null;
        Refresh();
    }
    private void Refresh()
    {
        SetAndRaise(TargetValueProperty, ref _target, _animationTarget ?? (float.IsNaN(_offset) ? _anchorValue : Closest(_offset)));
        SetAndRaise(CurrentOffsetProperty, ref _currentOffset, _offset / _extent.Density);
        SetAndRaise(IsAnimationRunningProperty, ref _running, _animationTarget is not null);
    }
}
