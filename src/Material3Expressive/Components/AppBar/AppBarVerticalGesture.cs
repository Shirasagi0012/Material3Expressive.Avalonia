using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Platform;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

// Native pointer recognition/capture, with velocity kept until the nested fling protocol completes.
// Unlike ScrollGestureRecognizer, recognition does not stop at the content's scroll boundaries.
internal sealed class AppBarVerticalGesture(
    Func<bool> enabled,
    Action pressed,
    Func<float, int, Vector> scroll,
    Action<float, int, bool> stopped,
    bool directDrag = false) : GestureRecognizer
{
    internal Func<float, int, Vector> Scroll { get; set; } = scroll;

    private IPointer? _pointer;
    private Point _start, _previous;
    private Control? _layoutTarget;
    private TopLevel? _root;
    private Visual? _pressedVisual;
    private (Point? Owner, Point? Source) _lastLocalPosition;
    private ulong _lastMoveTime;
    private bool _dragging;
    private int _id;
    private readonly VelocityTracker _velocity = new();

    protected override void PointerPressed(PointerPressedEventArgs e)
    {
        if (!enabled() || !directDrag && e.Pointer.Type is not (PointerType.Touch or PointerType.Pen))
            return;

        Cancel();
        pressed();
        _pointer = e.Pointer;
        _pressedVisual = e.Source as Visual;
        _id = ScrollGestureEventArgs.GetNextFreeId();
        _start = _previous = e.GetPosition(TopLevel.GetTopLevel((Visual)Target!));
        _velocity.Reset();
        _velocity.Add(e.Timestamp, (float)_start.Y);
    }

    protected override void PointerMoved(PointerEventArgs e)
    {
        if (_pointer != e.Pointer)
            return;

        var point = e.GetPosition(TopLevel.GetTopLevel((Visual)Target!));
        if (!directDrag) _velocity.Add(e.Timestamp, (float)point.Y);
        if (!_dragging)
        {
            var delta = point - _start;
            double slop;
            if (directDrag)
            {
                if (!PointerSlop.TryCross(e.Pointer.Type, delta.Y, out slop)) return;
            }
            else
            {
                var distance = (Application.Current?.PlatformSettings?.GetTapSize(e.Pointer.Type).Height ?? 10) / 2;
                if (Math.Abs(delta.Y) <= distance || Math.Abs(delta.Y) < Math.Abs(delta.X)) return;
                slop = Math.CopySign(distance, delta.Y);
            }

            _dragging = true;
            _previous = new Point(_previous.X, _previous.Y + slop);
            Capture(e.Pointer);
            if (directDrag && e.Pointer.Type == PointerType.Mouse && Target is Control target &&
                TopLevel.GetTopLevel(target) is { } root)
            {
                _layoutTarget = target;
                _root = root;
                target.LayoutUpdated += LayoutUpdated;
            }
        }

        if (directDrag) _velocity.Add(e.Timestamp, (float)point.Y);
        var movement = (float)(point.Y - _previous.Y);
        _previous = point;
        _lastMoveTime = e.Timestamp;
        if (_layoutTarget is not null) _lastLocalPosition = LocalPosition();
        Scroll(movement, _id);
        e.Handled = true;
    }

    // Core's scene reprocesses the last mouse position after layout. An already
    // captured drag receives no displacement, but this is an input to its LSQ2 fit.
    // HitPathTracker suppresses a redundant Move when the last position in both
    // the recognizer and its hit child stayed the same, even if the bar resized.
    private (Point? Owner, Point? Source) LocalPosition() =>
        (_layoutTarget is null ? null : _root?.TranslatePoint(_previous, _layoutTarget),
         _pressedVisual is null ? null : _root?.TranslatePoint(_previous, _pressedVisual));

    private void LayoutUpdated(object? sender, EventArgs args)
    {
        var local = LocalPosition();
        if (local == _lastLocalPosition) return;
        _lastLocalPosition = local;
        _velocity.Add(_lastMoveTime, (float)_previous.Y);
    }

    private void StopTrackingLayout()
    {
        if (_layoutTarget is { } target) target.LayoutUpdated -= LayoutUpdated;
        _layoutTarget = null;
        _root = null;
        _pressedVisual = null;
    }

    protected override void PointerReleased(PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer)
            return;

        StopTrackingLayout();
        _pointer = null;
        if (!_dragging)
            return;

        _dragging = false;
        e.Handled = true;
        stopped(_velocity.Calculate(e.Timestamp), _id, false);
    }

    protected override void PointerCaptureLost(IPointer pointer)
    {
        if (_pointer == pointer)
            Cancel();
    }

    internal void Cancel()
    {
        StopTrackingLayout();
        _pointer = null;
        if (_dragging)
        {
            _dragging = false;
            stopped(0, _id, true);
        }

        _velocity.Reset();
    }
}
