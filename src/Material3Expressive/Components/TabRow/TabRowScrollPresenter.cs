using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

// ScrollGesture is bubble-only. Preview it on the presenter before the native instance
// handler changes Offset, so a PreventUserInput mutation can reject the entire gesture.
internal sealed class TabRowScrollPresenter : ScrollContentPresenter
{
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
