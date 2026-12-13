// TrackpadScrollingLogic.kt at the fixed Core commit. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Input;

internal sealed partial class NonTouchScroll
{
    private int? _cancelledPan;

    private void ListenForPan()
    {
        _owner.AddHandler(MaterialScrollInput.PanEvent, (_, e) =>
        {
            if (e.Handled || (e.Route == RoutingStrategies.Tunnel) != (_active?.PanId == e.Id)) return;
            e.Handled = Pan(e.Id, e.Phase, e.Sample, e.History);
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);

        // Native ScrollGesture events only bubble. A recognizer may already
        // supply inertial displacements. Let them finish, then only snap.
        _owner.AddHandler(InputElement.ScrollGestureEvent, (_, e) =>
        {
            if (!e.Handled) e.Handled = Pan(e.Id, PanPhase.Update, new(e.Delta, Now()));
        });
        _owner.AddHandler(InputElement.ScrollGestureInertiaStartingEvent, (_, e) =>
        {
            if (_active is { PanId: { } id } motion && id == e.Id) motion.NativeInertia = true;
        }, handledEventsToo: true);
        _owner.AddHandler(InputElement.ScrollGestureEndedEvent, (_, e) =>
        {
            if (_active?.PanId == e.Id) Pan(e.Id, PanPhase.End, new(default, Now()));
        }, handledEventsToo: true);
    }

    private ulong Now()
    {
        var clock = AnimationScope.Get(_owner).TimeProvider;
        return (ulong)clock.GetElapsedTime(0, clock.GetTimestamp()).TotalMilliseconds;
    }

    private bool Pan(int id, PanPhase phase, PanSample sample, IReadOnlyList<PanSample>? history = null)
    {
        if (!_owner.IsEffectivelyEnabled) return false;
        if (phase == PanPhase.Begin) _cancelledPan = null;
        if (_cancelledPan == id) return false;
        if (phase == PanPhase.Cancel)
        {
            if (_active?.PanId != id) return false;
            Cancel();
            return true;
        }

        var density = (float)(TopLevel.GetTopLevel(_owner)?.RenderScaling ?? 1);
        var reverse = !_vertical && _owner.FlowDirection == FlowDirection.RightToLeft;
        var handled = _active?.PanId == id;
        if (history is not null)
            foreach (var previous in history) Send(previous, false);
        Send(sample, phase == PanPhase.End);
        return handled;

        void Send(PanSample input, bool end)
        {
            var x = (float)input.Delta.X * density;
            var y = (float)input.Delta.Y * density;
            var delta = DominantAxis(x, y, _vertical);
            if (reverse) delta = -delta;
            // A zero PanStart must not steal the first real move from a child.
            // Always deliver End to the receiver that owns this stream, even at a bound.
            if (!float.IsFinite(delta)) delta = 0;
            if (!(end && handled) && (delta == 0 || !_canConsume(delta))) return;
            Receive(new(delta, input.Timestamp, End: end), density, id);
            handled = true;
        }
    }
}
