using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Input;

/// <summary>One physical pointer stream for horizontal anchored drags. Hosts own the anchors and settlement.</summary>
internal abstract class HorizontalDrag
{
    private readonly Control _host;
    private readonly VelocityTracker _velocity = new();
    private IPointer? _pointer;
    private int _generation;
    private double _down, _last;
    private bool _dragging;
    private FlowDirection _direction;

    protected HorizontalDrag(Control host)
    {
        _host = host;
        host.AddHandler(InputElement.PointerPressedEvent, Pressed, RoutingStrategies.Bubble, handledEventsToo: true);
        host.AddHandler(InputElement.PointerMovedEvent, Moved, RoutingStrategies.Bubble, handledEventsToo: true);
        host.AddHandler(InputElement.PointerReleasedEvent, Released, RoutingStrategies.Tunnel, handledEventsToo: true);
        host.AddHandler(InputElement.PointerCaptureLostEvent, Lost);
    }

    protected abstract bool Enabled { get; }
    protected virtual bool SharesPress(Visual source) => false;
    protected abstract bool GrabImmediately(Visual source);
    protected abstract void Begin();
    protected abstract void DragBy(float deltaPx);
    protected abstract void End(float velocityPx, bool detached);

    public void ConfigurationChanged(AnimationChildScope? scope)
    {
        if (_pointer is null || scope is null) return;
        var generation = _generation;
        _ = scope.Launch(async ct =>
        {
            // The modifier sees the committed configuration after the next frame's writes.
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            if (_pointer is not null && generation == _generation && (!Enabled || _host.FlowDirection != _direction))
                Cancel();
        }, "Horizontal drag configuration");
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        // Bubble gives descendants the first chance at the press. A native Thumb can start
        // its drag without marking the press or subsequent moves handled.
        if (_pointer is not null || !Enabled || !_host.IsEffectivelyEnabled || e.Source is not Visual source
            || e.Handled && !SharesPress(source)
            || e.GetCurrentPoint(_host).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
            || source.GetSelfAndVisualAncestors().TakeWhile(v => v != _host).Any(v => v is Thumb)) return;

        if (TopLevel.GetTopLevel(_host) is not { } root) return;
        _pointer = e.Pointer;
        _generation++;
        _direction = _host.FlowDirection;
        _down = _last = e.GetPosition(root).X;
        _velocity.Begin(e.Timestamp, (float)(_down * root.RenderScaling), root.PointToScreen(default).X);
        if (GrabImmediately(source)) TryBegin(e);
    }

    private bool TryBegin(PointerEventArgs e)
    {
        e.Pointer.Capture(_host);
        // Capture can be vetoed or synchronously replace the state.
        if (_pointer != e.Pointer || e.Pointer.Captured != _host)
        {
            if (e.Pointer.Captured == _host) e.Pointer.Capture(null);
            if (_pointer == e.Pointer) Release();
            return false;
        }
        _dragging = true;
        e.Handled = true;
        Begin();
        return _dragging && _pointer == e.Pointer;
    }

    private int Sign => _direction == FlowDirection.RightToLeft ? -1 : 1;

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        if (!_dragging && e.Handled) { Release(); return; }
        if (_dragging && e.Pointer.Captured != _host) { Cancel(); return; }
        if (e.Handled || !Enabled) return;

        // Measure physical window X. A mirrored local coordinate would reverse RTL twice.
        if (TopLevel.GetTopLevel(_host) is not { } root) return;
        var x = e.GetPosition(root).X;
        var density = LayoutHelper.GetLayoutScale(_host);
        _velocity.Move(e.Timestamp, (float)(x * density), root.PointToScreen(default).X);
        if (!_dragging)
        {
            if (!PointerSlop.TryCross(e.Pointer.Type, x - _down, out var slop) || !TryBegin(e)) return;
            _last = _down + slop;
        }
        var delta = x - _last;
        _last = x;
        e.Handled = true;
        DragBy((float)(delta * density * Sign));
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        if (!_dragging || e.Pointer.Captured != _host) { Cancel(); return; }
        var velocity = Math.Clamp(_velocity.Calculate(e.Timestamp), -float.MaxValue, float.MaxValue) * Sign;
        e.Handled = true;
        Finish(velocity);
    }

    private void Lost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Source == _host && _pointer == e.Pointer) Cancel();
    }

    // AndroidX processDragCancel and the pinned desktop executable settle with zero velocity.
    public void Cancel() => Finish(0);

    // A superseding state mutation takes over without starting a competing settle animation.
    public void Release() => Finish(null);

    private void Finish(float? velocity)
    {
        var pointer = _pointer;
        _pointer = null;
        var dragging = _dragging;
        _dragging = false;
        if (!dragging) return;
        try
        {
            if (velocity is { } value) End(value, !_host.IsAttachedToVisualTree());
        }
        finally
        {
            if (pointer?.Captured == _host) pointer.Capture(null);
        }
    }
}
