// AndroidX DatePicker.HorizontalMonthsList / LazyListSnapLayoutInfoProvider, Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Input;
using SmoothScroll.Avalonia.Interaction;

namespace Material3Expressive.Components;

// Equal-width months need only the visible month and its neighbour. Keep the first item's
// index and physical offset separately so even the full DateOnly range retains pixel precision.
internal sealed class DateMonthStrip : Panel, IScrollGestureSource
{
    bool IScrollGestureSource.IsWaitingForDrag(IPointer pointer) => _pointer == pointer && !_dragging;
    Orientation? IScrollGestureSource.GestureAxis => IsEffectivelyEnabled && _width > 0 ? Orientation.Horizontal : null;

    protected override bool BypassFlowDirectionPolicies => true;
    private readonly DateOnly _first;
    private readonly int _count;
    private readonly Func<DateOnly, Control> _create;
    private readonly Action<DateOnly> _changed;
    private readonly Func<SpringSpec<float>> _snap;
    private readonly Dictionary<int, Control> _realized = [];
    private readonly VelocityTracker _velocity = new();
    private readonly ScrollInput _scrollInput;
    private int _index, _offset, _width;
    private float _pending;
    private CancellationTokenSource? _cancellation;
    private IPointer? _pointer;
    private Point _down, _last;
    private bool _dragging, _notifying;
    internal bool IsScrollInProgress => _dragging || _cancellation is not null;
    internal DateOnly FirstVisibleMonth => _first.AddMonths(_index);
    internal bool CanScrollPrevious => _index > 0 || _offset > 0;
    internal bool CanScrollNext => _index < _count - 1;
    internal double ScrollOffset => _offset / Density;
    private float Density => (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
    private int Direction => FlowDirection == FlowDirection.RightToLeft ? -1 : 1;

    internal DateMonthStrip(DateOnly first, DateOnly last, DateOnly initial,
        Func<DateOnly, Control> create, Action<DateOnly> changed, Func<SpringSpec<float>> snap)
    {
        _first = first;
        _count = (last.Year - first.Year) * 12 + last.Month - first.Month + 1;
        _index = Index(initial); _create = create; _changed = changed; _snap = snap;
        ClipToBounds = true;
        Background = Brushes.Transparent;
        AddHandler(PointerPressedEvent, Down, RoutingStrategies.Tunnel);
        // Day buttons may consume moves while pressed. Claim the horizontal drag after slop
        // in the tunnel so they receive capture loss and cancel their click/ripple.
        AddHandler(PointerMovedEvent, Move, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, Up, RoutingStrategies.Tunnel);
        AddHandler(PointerCaptureLostEvent, (_, e) =>
        {
            if (_pointer != e.Pointer || e.Source != this) return;
            var drag = _dragging; _pointer = null; _dragging = false;
            if (drag) _ = RunAnimation(null, 0);
        });
        _scrollInput = new(this, vertical: false, delta =>
            !_dragging && (delta < 0 ? _index > 0 || _offset > 0 : _index < _count - 1), ScrollNonTouchAsync);
    }

    private int Index(DateOnly month) => Math.Clamp((month.Year - _first.Year) * 12 + month.Month - _first.Month, 0, _count - 1);

    internal void ShowMonth(DateOnly month)
    {
        if (_notifying || IsScrollInProgress) return; // DatePicker's LaunchedEffect(monthIndex).
        _index = Index(month); _offset = 0; _pending = 0;
        InvalidateMeasure();
    }

    internal Task<bool> AnimateToAsync(DateOnly month) => RunAnimation(Index(month), 0);
    internal Task SettleAsync(float velocity) => RunAnimation(null, velocity);
    internal void JumpToMonth(DateOnly month)
    {
        CancelAnimation();
        Place(Index(month));
    }

    private async Task<bool> RunAnimation(int? target, float velocity)
    {
        CancelAnimation();
        if (_width <= 0 || VisualRoot is null) return false;
        var scope = _scrollInput.Motion;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        try
        {
            if (target is { } index)
                await AnimateToMonth(scope, index, cancellation.Token);
            else
                await _scrollInput.ReleaseAsync(velocity, (available, token) =>
                    SnapFling.RunAsync(scope, available, DecayAnimationSpec.ExponentialDecay<float>(),
                        _snap(), delta => _scrollInput.Move(delta, Consume, isUserInput: false),
                        (_, _) => 0, SnapOffset, token), cancellation.Token);
            // A year jump may cancel this request and land on the very same month.
            return !cancellation.IsCancellationRequested && !scope.Lifetime.IsCancellationRequested &&
                (target is null || target == _index && _offset == 0);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested || scope.Lifetime.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation)) _cancellation = null;
        }
    }

    private async Task AnimateToMonth(AnimationScope scope, int index, CancellationToken token)
    {
        // LazyLayoutScrollScope.animateScrollToItem has two phases. As soon as the target
        // enters the visible list, it restarts from that item's integer offset, carrying
        // velocity and frame time. A single spring to the original distance is not equivalent.
        var state = new AnimationState<float>(new FloatConverter(), 0);
        var forward = index > _index;
        bool Visible() => index == _index || _offset > 0 && index == _index + 1;
        float Distance() => (index - _index) * (float)_width - _offset;
        AnimationState<float> Restart() => new(new FloatConverter(), 0,
            AnimationVector.From(state.VelocityVector), state.LastFrameTime, state.FinishedTime);
        static float Clamp(float value, float target) => target > 0 ? MathF.Min(value, target) : target < 0 ? MathF.Max(value, target) : 0;
        while (!Visible() && !token.IsCancellationRequested)
        {
            var distance = Distance();
            var target = MathF.Abs(distance) < 2500 * Density
                ? MathF.Max(MathF.Abs(distance), 50 * Density) * (forward ? 1 : -1)
                : 2500 * Density * (forward ? 1 : -1);
            state = Restart();
            var previous = 0f;
            var stopped = false;
            await SuspendAnimation.AnimateToAsync(scope, state, target, sequentialAnimation: state.Velocity != 0,
                block: frame =>
                {
                    var value = Clamp(frame.Value, target);
                    var delta = value - previous;
                    var consumed = Consume(delta);
                    if (forward ? _index > index || _index == index && _offset > 0 : _index < index)
                    {
                        Place(index); stopped = true; frame.CancelAnimation();
                    }
                    else if (Visible()) frame.CancelAnimation();
                    else
                    {
                        previous += delta;
                        if (delta != consumed) { stopped = true; frame.CancelAnimation(); }
                        else if (MathF.Abs(frame.Value) > 1500 * Density) frame.CancelAnimation();
                    }
                }, cancellationToken: token);
            if (stopped) return;
        }
        if (token.IsCancellationRequested) return;
        state = Restart();
        var seek = Distance();
        var prev = 0f;
        await SuspendAnimation.AnimateToAsync(scope, state, seek, sequentialAnimation: state.Velocity != 0,
            block: frame =>
            {
                var value = Clamp(frame.Value, seek);
                var delta = value - prev;
                var consumed = Consume(delta);
                if (delta != consumed || value != frame.Value) frame.CancelAnimation();
                prev += delta;
            }, cancellationToken: token);
        if (!token.IsCancellationRequested) Place(index);
    }

    private void Place(int index)
    {
        _index = index; _offset = 0; _pending = 0;
        InvalidateMeasure();
        _notifying = true;
        try { _changed(FirstVisibleMonth); }
        finally { _notifying = false; }
    }

    // LazyList's integer placement plus fractional scrollToBeConsumed. Unlike Pager, a list
    // waits until accumulated movement exceeds half a pixel before requesting remeasurement.
    internal float Consume(float delta)
    {
        if (_width <= 0) return 0;
        if (delta < 0 && !CanScrollPrevious || delta > 0 && !CanScrollNext) return 0;
        _pending += delta;
        if (MathF.Abs(_pending) <= .5f) return delta;
        var requested = MathUtils.RoundToInt(_pending);
        var position = (long)_index * _width + _offset;
        var updated = Math.Clamp(position + requested, 0, (long)(_count - 1) * _width);
        var consumed = (int)(updated - position);
        _pending -= consumed;
        _index = (int)(updated / _width); _offset = (int)(updated % _width);
        InvalidateMeasure();
        _notifying = true;
        try { _changed(FirstVisibleMonth); }
        finally { _notifying = false; }
        if (MathF.Abs(_pending) <= .5f) return delta;
        var result = delta - _pending; _pending = 0;
        return result;
    }

    internal float SnapOffset(float velocity)
    {
        // Full viewport items make Center equal Start. Only intersecting items participate.
        if (_offset == 0) return 0;
        var lower = -_offset;
        var upper = _index + 1 < _count ? _width - _offset : float.PositiveInfinity;
        var distance = MathF.Abs(velocity) < 400 * Density
            ? MathF.Abs(upper) <= MathF.Abs(lower) ? upper : lower
            : velocity > 0 ? upper : lower;
        return float.IsFinite(distance) ? distance : 0;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var visible = _offset > 0 && _index + 1 < _count ? new[] { _index, _index + 1 } : new[] { _index };
        foreach (var index in _realized.Keys.Except(visible).ToArray())
        {
            Children.Remove(_realized[index]); _realized.Remove(index);
        }
        foreach (var index in visible)
            if (!_realized.ContainsKey(index))
            {
                var month = _create(_first.AddMonths(index));
                _realized.Add(index, month); Children.Add(month);
            }
        foreach (var child in Children) child.Measure(availableSize);
        return new Size(Children.Max(child => child.DesiredSize.Width), Children.Max(child => child.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _width = MathUtils.DipToPx(finalSize.Width, Density);
        foreach (var (index, child) in _realized)
            child.Arrange(new Rect(((index - _index) * _width - _offset) * Direction / Density, 0,
                finalSize.Width, finalSize.Height));
        return finalSize;
    }

    private void Down(object? sender, PointerPressedEventArgs e)
    {
        // Core Scrollable excludes mouse-button dragging. Trackpads enter through pan or wheel events.
        if (e.Pointer.Type == PointerType.Mouse || _pointer is not null || !IsEffectivelyEnabled) return;
        if (IScrollGestureSource.IsReserved(this, e.Source, Orientation.Horizontal)) return;
        if (TopLevel.GetTopLevel(this) is not { } root) return;
        _pointer = e.Pointer; _down = _last = e.GetPosition(root);
        _velocity.Begin(e.Timestamp, (float)_down.X * Density, root.PointToScreen(default).X);
        if (IsScrollInProgress) StartDrag(e);
    }
    private void StartDrag(PointerEventArgs e)
    {
        _scrollInput.Cancel(); CancelAnimation();
        _dragging = true; e.Pointer.Capture(this); e.Handled = true;
    }
    private void Move(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer || !IsEffectivelyEnabled || TopLevel.GetTopLevel(this) is not { } root) return;
        var point = e.GetPosition(root);
        _velocity.Move(e.Timestamp, (float)point.X * Density, root.PointToScreen(default).X);
        if (!_dragging)
        {
            if (!PointerSlop.TryCross(e.Pointer.Type, point.X - _down.X, out var slop)) return;
            StartDrag(e);
            _last = new Point(_down.X + slop, _down.Y);
        }
        _scrollInput.Move((float)(_last.X - point.X) * Density * Direction, Consume);
        _last = point; e.Handled = true;
    }
    private void Up(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        var dragging = _dragging; _pointer = null; _dragging = false;
        if (!dragging) return;
        if (e.Pointer.Captured == this) e.Pointer.Capture(null);
        e.Handled = true;
        _ = RunAnimation(null, -_velocity.Calculate(e.Timestamp) * Direction);
    }
    private async Task ScrollNonTouchAsync(NonTouchMotion motion, CancellationToken lifetime)
    {
        CancelAnimation();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        _cancellation = cancellation;
        var scope = _scrollInput.Motion;
        float velocity;
        try
        {
            velocity = await motion.ScrollAsync(scope, delta => _scrollInput.Move(delta, Consume), cancellation.Token);
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation)) _cancellation = null;
        }
        if (!cancellation.IsCancellationRequested) _ = SettleAsync(velocity);
    }

    private void CancelAnimation()
    {
        var cancellation = _cancellation; _cancellation = null; cancellation?.Cancel();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled || change.Property == FlowDirectionProperty)
        {
            _scrollInput.Cancel(); CancelAnimation();
            var pointer = _pointer; _pointer = null; _dragging = false;
            if (pointer?.Captured == this) pointer.Capture(null);
            if (VisualRoot is not null && _offset != 0) _ = SettleAsync(0);
        }
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _scrollInput.Cancel(); CancelAnimation();
        var pointer = _pointer; _pointer = null; _dragging = false;
        if (pointer?.Captured == this) pointer.Capture(null);
        base.OnDetachedFromVisualTree(e);
    }
}
