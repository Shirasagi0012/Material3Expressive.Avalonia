/* SwipeToDismissBox.kt / AnchoredDraggable.kt: anchored state and settling.
 * Copyright 2023-2026 The Android Open Source Project; Apache-2.0. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

public enum SwipeToDismissBoxValue { StartToEnd, EndToStart, Settled }

/// <summary>Application-owned state for <see cref="SwipeToDismissBox"/>. Distances are in DIP.</summary>
public sealed class SwipeToDismissBoxState : AvaloniaObject
{
    public static readonly DirectProperty<SwipeToDismissBoxState, SwipeToDismissBoxValue> CurrentValueProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, SwipeToDismissBoxValue>(nameof(CurrentValue), s => s.CurrentValue);
    public static readonly DirectProperty<SwipeToDismissBoxState, SwipeToDismissBoxValue> TargetValueProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, SwipeToDismissBoxValue>(nameof(TargetValue), s => s.TargetValue);
    public static readonly DirectProperty<SwipeToDismissBoxState, SwipeToDismissBoxValue> SettledValueProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, SwipeToDismissBoxValue>(nameof(SettledValue), s => s.SettledValue);
    public static readonly DirectProperty<SwipeToDismissBoxState, SwipeToDismissBoxValue> DismissDirectionProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, SwipeToDismissBoxValue>(nameof(DismissDirection), s => s.DismissDirection);
    public static readonly DirectProperty<SwipeToDismissBoxState, double> CurrentOffsetProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, double>(nameof(CurrentOffset), s => s.CurrentOffset);
    public static readonly DirectProperty<SwipeToDismissBoxState, double> ProgressProperty = AvaloniaProperty.RegisterDirect<SwipeToDismissBoxState, double>(nameof(Progress), s => s.Progress);

    private SwipeToDismissBoxValue _current, _settled, _target, _direction;
    private double _currentOffset = double.NaN, _progress = 1;
    private float _offset = float.NaN, _velocity;
    private readonly Func<double, double> _positionalThreshold;
    private readonly Func<SwipeToDismissBoxValue, bool>? _confirm;
    private readonly float _legacyVelocityThreshold;
    // Insertion order is significant for ties in DraggableAnchors.closestAnchor.
    private (SwipeToDismissBoxValue Value, float Position)[] _anchors = [];
    private readonly Foundation.Motion.StateAnimationHost _host = new("Swipe to dismiss state", allowWindowTransfer: true);
    private CancellationTokenSource? _mutation, _restart;
    private SwipeToDismissBoxValue? _dragTarget;
    private bool _dragging;
    private HorizontalDrag? _input;
    private readonly DragCoordinates<SwipeToDismissBox> _coordinates = new();
    private readonly record struct AnchorLayout(DragExtent Size, bool Start, bool End);
    private AnchorLayout _layout = new(new(float.NaN, 1), false, false);
    private AnchorLayout? _pendingAnchors;

    public SwipeToDismissBoxState() : this(SwipeToDismissBoxValue.Settled) { }
    public SwipeToDismissBoxState(SwipeToDismissBoxValue initialValue, Func<double, double>? positionalThreshold = null)
    {
        _current = _settled = _target = initialValue;
        _direction = SwipeToDismissBoxValue.Settled;
        _positionalThreshold = positionalThreshold ?? (_ => 56);
    }

    /// <summary>Creates the confirmation-based state using the original release/decay behavior.</summary>
    /// <param name="initialValue">The initial settled, current, and target value.</param>
    /// <param name="renderScaling">Device pixels per DIP captured for the release velocity threshold.</param>
    /// <param name="confirmValueChange">Returns whether a proposed state change is allowed.</param>
    /// <param name="positionalThreshold">Maps the distance between anchors in DIP to the low-velocity release threshold in DIP. The default is 56 DIP.</param>
    public SwipeToDismissBoxState(SwipeToDismissBoxValue initialValue, double renderScaling,
        Func<SwipeToDismissBoxValue, bool> confirmValueChange, Func<double, double>? positionalThreshold = null)
        : this(initialValue, positionalThreshold)
    {
        if (!double.IsFinite(renderScaling) || renderScaling <= 0) throw new ArgumentOutOfRangeException(nameof(renderScaling));
        _confirm = confirmValueChange ?? throw new ArgumentNullException(nameof(confirmValueChange));
        _legacyVelocityThreshold = 125f * (float)renderScaling;
    }

    private bool Confirm(SwipeToDismissBoxValue value) => _confirm?.Invoke(value) ?? true;

    /// <summary>The closest anchor passed during the current movement, including mid-drag.</summary>
    public SwipeToDismissBoxValue CurrentValue => _current;
    public SwipeToDismissBoxValue TargetValue => _target;
    /// <summary>The last completed anchor; unlike CurrentValue this does not change mid-drag.</summary>
    public SwipeToDismissBoxValue SettledValue => _settled;
    public SwipeToDismissBoxValue DismissDirection => _direction;
    /// <summary>Logical start-axis offset in DIP; NaN until the first layout.</summary>
    public double CurrentOffset => _currentOffset;
    /// <summary>Progress from SettledValue to TargetValue; 1 when both anchors coincide.</summary>
    public double Progress => _progress;
    public double RequireOffset() => double.IsNaN(CurrentOffset)
        ? throw new InvalidOperationException("The swipe offset is not initialized. Wait for the first layout.") : CurrentOffset;
    public Task ResetAsync(CancellationToken cancellationToken = default) => Animate(SwipeToDismissBoxValue.Settled, false, _velocity, cancellationToken);
    public Task DismissAsync(SwipeToDismissBoxValue direction, CancellationToken cancellationToken = default) => Animate(direction, false, _velocity, cancellationToken);

    public Task SnapToAsync(SwipeToDismissBoxValue value, CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        CancelMutation();
        if (!float.IsNaN(Position(value))) DragTo(Position(value));
        if (Confirm(value))
        {
            if (_confirm is not null && !float.IsNaN(Position(value))) DragTo(Position(value), _velocity);
            SetSettled(value);
        }
        Refresh();
        return Task.CompletedTask;
    }

    internal float OffsetPx => _offset;
    internal bool IsAnimationRunning => _dragTarget is not null;
    internal bool IsSettlingAnimation => _mutation is not null;
    internal void Attach(SwipeToDismissBox owner) => _host.Attach(owner);

    internal void Detach(SwipeToDismissBox owner)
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
                SetAndRaise(CurrentValueProperty, ref _current, SettledValue);
                _offset = Position(SettledValue);
                if (float.IsNaN(_offset)) _offset = 0;
            }
            if (!_dragging || _host.Primary is null) CancelMutation();
        }
        if (_coordinates.Remove(owner) is { } next) TakeOver(next);
    }

    internal float LayoutOffset(SwipeToDismissBox view, double width, double density)
    {
        if (!_coordinates.Measure(view, width, density, out var size))
            return size.Project(_offset, _layout.Size);
        UpdateAnchors(new(size, view.EnableDismissFromStartToEnd, view.EnableDismissFromEndToStart));
        return _offset;
    }

    private void TakeOver(SwipeToDismissBox view)
    {
        if (!_coordinates.TakeOver(view, out var size)) return;
        _pendingAnchors = null;
        var layout = new AnchorLayout(size, view.EnableDismissFromStartToEnd, view.EnableDismissFromEndToStart);
        if (_layout == layout) return;
        _offset = size.Project(_offset, _layout.Size);
        _velocity = size.Project(_velocity, _layout.Size);
        ApplyAnchors(layout, transfer: true);
    }

    private void UpdateAnchors(AnchorLayout layout)
    {
        if (_layout == layout) { _pendingAnchors = null; return; }
        if (_mutation is null || _host.Scope is not { } scope)
        {
            _pendingAnchors = null;
            ApplyAnchors(layout);
            return;
        }
        var pending = _pendingAnchors is not null;
        _pendingAnchors = layout;
        if (pending) return;
        _ = scope.Launch(async ct =>
        {
            // Compose applies size/configuration changes after animation writes in the next
            // recomposition frame; snapshotFlow then restarts from that frame's latest offset.
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            if (_pendingAnchors is not { } next) return;
            _pendingAnchors = null;
            ApplyAnchors(next);
        }, "Swipe anchors update");
    }

    private void ApplyAnchors(AnchorLayout layout, bool transfer = false)
    {
        var previous = _anchors.Length == 0 ? CurrentValue : TargetValue;
        _layout = layout;
        var anchors = new List<(SwipeToDismissBoxValue, float)> { (SwipeToDismissBoxValue.Settled, 0) };
        if (layout.Start) anchors.Add((SwipeToDismissBoxValue.StartToEnd, layout.Size.WidthPx));
        if (layout.End) anchors.Add((SwipeToDismissBoxValue.EndToStart, -layout.Size.WidthPx));
        _anchors = anchors.ToArray();
        var target = float.IsNaN(Position(previous)) ? SwipeToDismissBoxValue.Settled : previous;
        if (transfer && _mutation is null)
        {
            // Transferring a partial swipe is not a settlement or a confirmation.
            _offset = ClampOffset(_offset);
            if (float.IsNaN(Position(SettledValue))) SetSettled(SwipeToDismissBoxValue.Settled);
            else if (float.IsNaN(Position(CurrentValue)))
                SetAndRaise(CurrentValueProperty, ref _current, SwipeToDismissBoxValue.Settled);
        }
        else if (_mutation is not null || _dragging)
        {
            _dragTarget = target;
            _restart?.Cancel();
        }
        else
        {
            DragTo(Position(target));
            _dragTarget = null;
            SetSettled(target);
        }
        Refresh();
    }

    internal void BeginDrag(HorizontalDrag? input = null, SwipeToDismissBox? view = null)
    {
        CancelMutation();
        if (view is not null) TakeOver(view);
        _input = input;
        _dragging = true;
    }
    internal void DragBy(float delta)
    {
        DragTo(ClampOffset((float.IsNaN(_offset) ? 0 : _offset) + delta));
        Refresh();
    }
    internal Task EndDrag(float velocity)
    {
        _input = null;
        _dragging = false;
        // The no-target anchoredDrag completes before fling takes the mutex.
        CompleteAtClosest();
        var target = ComputeTarget(velocity);
        if (_confirm is null) return Animate(target, true, velocity, default);
        var previous = CurrentValue;
        return Animate(Confirm(target) ? target : previous, false, velocity, default, useDecay: true);
    }
    internal void CancelDrag()
    {
        _input = null;
        _dragging = false;
        CompleteAtClosest();
        _dragTarget = null;
        Refresh();
    }

    private float Position(SwipeToDismissBoxValue value) => _anchors.FirstOrDefault(a => a.Value == value, (Value: value, Position: float.NaN)).Position;
    private float ClampOffset(float offset) => Math.Clamp(offset, _anchors.Min(a => a.Position), _anchors.Max(a => a.Position));
    private SwipeToDismissBoxValue Closest(float offset, bool? upwards = null)
    {
        var closest = CurrentValue;
        var minimum = float.PositiveInfinity;
        foreach (var anchor in _anchors)
        {
            var delta = upwards is { } up ? (up ? anchor.Position - offset : offset - anchor.Position) : Math.Abs(anchor.Position - offset);
            var distance = delta < 0 ? float.PositiveInfinity : delta;
            if (distance <= minimum) { minimum = distance; closest = anchor.Value; }
        }
        return closest;
    }
    private SwipeToDismissBoxValue ComputeTarget(float velocity)
    {
        if (velocity == 0) return Closest(_offset);
        var forward = velocity > 0;
        if (Math.Abs(velocity) >= (_confirm is null ? 125 * _layout.Size.Density : _legacyVelocityThreshold)) return Closest(_offset, forward);
        var left = Closest(_offset, false);
        var right = Closest(_offset, true);
        var distance = Math.Abs(Position(left) - Position(right));
        var threshold = Math.Abs((float)(_positionalThreshold(distance / _layout.Size.Density) * _layout.Size.Density));
        var origin = forward ? Position(left) : Position(right);
        return Math.Abs(origin - _offset) >= threshold ? (forward ? right : left) : (forward ? left : right);
    }

    private Task Animate(SwipeToDismissBoxValue value, bool fling, float velocity, CancellationToken cancellationToken, bool useDecay = false)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        // AnchoredDraggable allows a programmatic target with no anchor (also before layout).
        if (!fling && float.IsNaN(Position(value)))
        {
            if (Confirm(value)) SetSettled(value);
            Refresh();
            return Task.CompletedTask;
        }
        if (_host.Scope is not { } scope || scope.Lifetime.IsCancellationRequested)
            throw new InvalidOperationException("Mount a SwipeToDismissBox before animating its measured state.");
        CancelMutation();
        var mutation = CancellationTokenSource.CreateLinkedTokenSource(scope.Lifetime, cancellationToken);
        _mutation = mutation;
        // A fling uses the no-target anchoredDrag overload. Its target stays the closest anchor.
        _dragTarget = fling ? null : value;
        Refresh();
        return scope.Launch(async _ =>
        {
            try
            {
                while (true)
                {
                    using var restart = CancellationTokenSource.CreateLinkedTokenSource(mutation.Token);
                    _restart = restart;
                    var latestTarget = fling ? ComputeTarget(velocity) : _dragTarget!.Value;
                    var target = Position(latestTarget);
                    var initial = float.IsNaN(_offset) ? 0 : _offset;
                    var animation = new AnimationState<float>(new FloatConverter(), fling ? 0 : initial, AnimationVector.From([velocity]));
                    try
                    {
                        var decay = useDecay && velocity * (target - initial) > 0
                            ? DecayAnimationSpec.ExponentialDecay<float>() : null;
                        var projected = decay?.CalculateTargetValue(initial, velocity);
                        if (decay is not null && (velocity > 0 ? projected >= target : projected <= target))
                        {
                            var previous = initial;
                            await SuspendAnimation.AnimateDecayAsync(scope, animation, decay, block: frame =>
                            {
                                var crossed = frame.Value < target && previous > target || frame.Value > target && previous < target;
                                var next = frame.Value;
                                if (crossed)
                                    next = target == 0 ? 0 : target > 0 ? Math.Min(next, target) : Math.Max(next, target);
                                DragTo(next, frame.Velocity);
                                previous = _offset;
                                Refresh();
                                if (crossed) frame.CancelAnimation();
                            }, cancellationToken: restart.Token);
                        }
                        else if (fling || initial != target)
                        {
                            var consumed = 0f;
                            await SuspendAnimation.AnimateToAsync(scope, animation, fling ? target - initial : target,
                                new TweenSpec<float>(TimeSpan.FromMilliseconds(300)), block: frame =>
                                {
                                    if (fling)
                                    {
                                        var delta = frame.Value - consumed;
                                        var next = ClampOffset(_offset + delta);
                                        var actual = next - _offset;
                                        DragTo(next);
                                        consumed += actual;
                                        if (Math.Abs(delta - actual) > .5f) frame.CancelAnimation();
                                    }
                                    else DragTo(frame.Value, frame.Velocity);
                                    Refresh();
                                }, cancellationToken: restart.Token);
                        }
                        if (mutation.IsCancellationRequested || scope.Lifetime.IsCancellationRequested) return;
                        if (restart.IsCancellationRequested) { if (!fling && !useDecay) velocity = _velocity; continue; }
                        if (fling) CompleteAtClosest();
                        else if (Confirm(latestTarget))
                        {
                            // Commit the target used by this restart. The pinned upstream commits
                            // the original target here, writing NaN if that anchor was removed.
                            DragTo(Position(latestTarget), _velocity);
                            SetSettled(latestTarget);
                        }
                        break;
                    }
                    catch (OperationCanceledException) when (!mutation.IsCancellationRequested && restart.IsCancellationRequested)
                    { if (!fling && !useDecay) velocity = _velocity; }
                    finally { if (_restart == restart) _restart = null; }
                }
            }
            finally
            {
                if (_mutation == mutation) { _mutation = null; _dragTarget = null; Refresh(); }
                mutation.Dispose();
            }
        }, "Swipe to dismiss anchored animation");
    }

    private void DragTo(float offset, float velocity = 0)
    {
        var previous = _offset;
        _offset = offset;
        _velocity = velocity;
        if (float.IsNaN(previous)) return;
        var forward = offset >= previous;
        SwipeToDismissBoxValue left, right;
        if (offset == Position(CurrentValue))
        {
            var other = Closest(offset + (forward ? 1 : -1), forward);
            left = forward ? CurrentValue : other;
            right = forward ? other : CurrentValue;
        }
        else { left = Closest(offset, false); right = Closest(offset, true); }
        var next = forward ? right : left;
        if (Math.Abs(offset - Position(CurrentValue)) >= Math.Abs(Position(left) - Position(right)) / 2 && Confirm(next))
            SetAndRaise(CurrentValueProperty, ref _current, next);
    }
    private void CompleteAtClosest()
    {
        var closest = Closest(_offset);
        if (Math.Abs(_offset - Position(closest)) < .5f && Confirm(closest)) SetSettled(closest);
    }
    private void SetSettled(SwipeToDismissBoxValue value)
    {
        SetAndRaise(CurrentValueProperty, ref _current, value);
        SetAndRaise(SettledValueProperty, ref _settled, value);
    }
    private void CancelMutation()
    {
        _input?.Release();
        _input = null;
        _dragging = false;
        _mutation?.Cancel();
        _mutation = null;
        _dragTarget = null;
        Refresh();
    }
    private void Refresh()
    {
        var currentPosition = Position(CurrentValue);
        var target = _dragTarget ?? (float.IsNaN(_offset) || float.IsNaN(currentPosition) || _offset == currentPosition ? CurrentValue : Closest(_offset));
        SetAndRaise(TargetValueProperty, ref _target, target);
        SetAndRaise(CurrentOffsetProperty, ref _currentOffset, _offset / _layout.Size.Density);
        SetAndRaise(DismissDirectionProperty, ref _direction, float.IsNaN(_offset) || _offset == 0 ? SwipeToDismissBoxValue.Settled : _offset > 0 ? SwipeToDismissBoxValue.StartToEnd : SwipeToDismissBoxValue.EndToStart);
        var start = Position(SettledValue);
        var end = Position(TargetValue);
        var progress = Math.Abs(end - start) > 1e-6f ? (_offset - start) / (end - start) : 1;
        SetAndRaise(ProgressProperty, ref _progress, progress < 1e-6f ? 0 : progress > 1 - 1e-6f ? 1 : progress);
    }
}
