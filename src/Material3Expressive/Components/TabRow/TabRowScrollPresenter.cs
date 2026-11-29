using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

// ScrollGesture is bubble-only. Preview it on the presenter before the native instance
// handler changes Offset, so a PreventUserInput mutation can reject the entire gesture.
internal sealed class TabRowScrollPresenter : ScrollContentPresenter
{
    public TabRowScrollPresenter()
    {
        // The tab cancels its press when the finger leaves its bounds. Let the scrollable
        // claim a drag crossing slop before that cancellation releases implicit capture.
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (GestureRecognizers.FirstOrDefault() is TabRowScrollGestureRecognizer recognizer)
                recognizer.PreviewMove(e);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    static TabRowScrollPresenter()
    {
        ScrollGestureEvent.AddClassHandler<TabRowScrollPresenter>((presenter, args) =>
        {
            if (args.Delta.X == 0 || presenter.FindAncestorOfType<TabRowChrome>() is not { Scrollable: true } chrome) return;
            if (!chrome.Content.AcceptNativeGesture(args.Id))
            {
                args.Handled = true;
                args.ShouldEndScrollGesture = true;
            }
        });
        ScrollGestureEndedEvent.AddClassHandler<TabRowScrollPresenter>((presenter, args) =>
            presenter.FindAncestorOfType<TabRowChrome>()?.Content.EndNativeGesture(args.Id), handledEventsToo: true);
    }
}

// Native ScrollGestureEnded combines release, cancellation and the end of inertia. Observe
// the tracked pointer before the base recognizer collapses these into the same routed event.
internal sealed class TabRowScrollGestureRecognizer : ScrollGestureRecognizer
{
    private IPointer? _tracking;
    private TabRowContent? Content => (Target as Visual)?.FindAncestorOfType<TabRowChrome>()?.Content;

    protected override void PointerPressed(PointerPressedEventArgs e)
    {
        if (e.Pointer.Type is PointerType.Touch or PointerType.Pen && e.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
        {
            Content?.EndNativeDrag(cancelled: true);
            _tracking = e.Pointer;
        }
        base.PointerPressed(e);
    }

    internal void PreviewMove(PointerEventArgs e)
    {
        if (e.Pointer != _tracking || Target is not TabRowScrollPresenter presenter) return;
        // The recognizer checks edges in physical coordinates. The presenter applies
        // the logical direction to the scroll delta itself.
        var x = presenter.FlowDirection == Avalonia.Media.FlowDirection.RightToLeft
            ? presenter.Extent.Width - presenter.Viewport.Width - presenter.Offset.X : presenter.Offset.X;
        SetValue(OffsetProperty, new Vector(x, presenter.Offset.Y));
        base.PointerMoved(e);
    }

    protected override void PointerReleased(PointerReleasedEventArgs e)
    {
        if (e.Pointer == _tracking)
        {
            _tracking = null;
            Content?.EndNativeDrag(cancelled: false);
        }
        base.PointerReleased(e);
    }

    protected override void PointerCaptureLost(IPointer pointer)
    {
        if (pointer == _tracking)
        {
            _tracking = null;
            Content?.EndNativeDrag(cancelled: true);
        }
        base.PointerCaptureLost(pointer);
    }
}
