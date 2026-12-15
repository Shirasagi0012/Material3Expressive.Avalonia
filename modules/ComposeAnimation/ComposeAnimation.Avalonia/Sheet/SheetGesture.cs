using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace ComposeAnimation;

internal sealed class SheetGesture : IDisposable
{
    internal Control Host { get; }
    private readonly SheetSession session;
    private Press? active;

    private sealed class Press(IPointer pointer, Point start, ulong time)
    {
        internal IPointer Pointer { get; } = pointer;
        internal Point Start { get; } = start;
        internal SheetPosition? Origin;
        internal double PreviousY = start.Y;
        internal ulong PreviousTime = time;
        internal double Velocity;

        internal void Sample(double y, ulong at, double travel)
        {
            if (at > PreviousTime)
            {
                var ms = at - PreviousTime;
                var speed = (PreviousY - y) / travel * 1000 / ms;
                Velocity = ms > 100 ? 0 : Velocity * .45 + speed * .55;
            }
            PreviousY = y;
            PreviousTime = at;
        }
    }

    internal SheetGesture(Control host, SheetSession session)
    {
        Host = host;
        this.session = session;
        host.AddHandler(InputElement.PointerPressedEvent, Pressed, RoutingStrategies.Tunnel, true);
        host.AddHandler(InputElement.PointerMovedEvent, Moved, RoutingStrategies.Tunnel, true);
        host.AddHandler(InputElement.PointerReleasedEvent, Released, RoutingStrategies.Tunnel, true);
        host.PointerCaptureLost += Lost;
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (active != null)
        {
            if (active.Origin != null && active.Pointer != e.Pointer && e.Source is Control other &&
                session.CanStart(other))
            {
                e.Handled = true;
            }
            return;
        }
        if (!e.GetCurrentPoint(Host).Properties.IsLeftButtonPressed ||
            e.Source is not Control source || !session.CanStart(source))
        {
            return;
        }
        active = new Press(e.Pointer, e.GetPosition(Host), e.Timestamp);
        if (session.Moving && Capture(active))
        {
            e.Handled = true;
        }
    }

    private bool Capture(Press press)
    {
        press.Pointer.Capture(Host);
        if (press.Pointer.Captured != Host)
        {
            active = null;
            return false;
        }
        if (active != press)
        {
            press.Pointer.Capture(null);
            return false;
        }
        press.Origin = session.TakeOver();
        return active == press;
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (active is not { } press || press.Pointer != e.Pointer)
        {
            return;
        }
        var point = e.GetPosition(Host);
        var distance = press.Start.Y - point.Y;
        if (press.Origin == null)
        {
            if (Math.Abs(distance) < 6 || Math.Abs(distance) < Math.Abs(point.X - press.Start.X))
            {
                return;
            }
            if (!Capture(press))
            {
                return;
            }
        }
        var travel = Math.Max(1, session.Travel);
        press.Sample(point.Y, e.Timestamp, travel);
        session.Seek(press.Origin!.Value.Drag(distance / travel));
        e.Handled = true;
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        if (active is not { } press || press.Pointer != e.Pointer)
        {
            return;
        }
        active = null;
        if (press.Origin is { } origin)
        {
            var y = e.GetPosition(Host).Y;
            var travel = Math.Max(1, session.Travel);
            press.Sample(y, e.Timestamp, travel);
            session.Seek(origin.Drag((press.Start.Y - y) / travel));
            if (e.Pointer.Captured == Host)
            {
                e.Pointer.Capture(null);
            }
            e.Handled = true;
            session.Release(press.Velocity, false);
        }
    }

    private void Lost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (active is not { } press || press.Pointer != e.Pointer || e.Pointer.Captured == Host)
        {
            return;
        }
        active = null;
        if (press.Origin != null && TopLevel.GetTopLevel(Host) != null)
        {
            session.Release(0, true);
        }
    }

    internal void Cancel()
    {
        var press = active;
        active = null;
        if (press?.Pointer.Captured == Host)
        {
            press.Pointer.Capture(null);
        }
    }

    public void Dispose()
    {
        Cancel();
        Host.RemoveHandler(InputElement.PointerPressedEvent, Pressed);
        Host.RemoveHandler(InputElement.PointerMovedEvent, Moved);
        Host.RemoveHandler(InputElement.PointerReleasedEvent, Released);
        Host.PointerCaptureLost -= Lost;
    }
}
