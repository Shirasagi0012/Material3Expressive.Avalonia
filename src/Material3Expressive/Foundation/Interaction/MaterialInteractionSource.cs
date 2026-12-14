using Avalonia;
using Avalonia.Threading;

namespace Material3Expressive.Foundation.Interaction;

/// <summary>A UI-thread interaction stream. End events refer to the exact start instance.
/// Observers receive future events; the source does not retain or replay state.</summary>
public sealed class MaterialInteractionSource
{
    public event Action<MaterialInteractionEvent>? Interaction;
    public void Emit(MaterialInteractionEvent interaction)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(interaction);
        Interaction?.Invoke(interaction);
    }
}

public abstract class MaterialInteractionEvent
{
    private protected MaterialInteractionEvent() { }

    // End events remove one occurrence of the original object, in arrival order.
    // A text drop target is not a drag of the control (DragInteraction.Start).
    internal MaterialInteractionEvent? EndedStart => this switch
    {
        Release e => e.Start,
        CancelPress e => e.Start,
        Unfocus e => e.Start,
        HoverExit e => e.Start,
        DragStop e => e.Start,
        DragCancel e => e.Start,
        DragAndDropExit e => e.Start,
        _ => null,
    };

    internal InteractionState StartState => this switch
    {
        Press => InteractionState.Pressed,
        Focus => InteractionState.Focused,
        HoverEnter => InteractionState.Hovered,
        DragStart => InteractionState.Dragged,
        _ => InteractionState.None,
    };

    // The caller owns the list and chooses when to forget it. A return value
    // of true means the collector observes this kind, even for an unmatched end.
    internal bool UpdateActive(List<MaterialInteractionEvent> active, InteractionState observed =
        InteractionState.Pressed | InteractionState.Focused | InteractionState.Hovered | InteractionState.Dragged)
    {
        var ended = EndedStart;
        if (((ended ?? this).StartState & observed) == 0) return false;
        if (ended is null) active.Add(this);
        else active.Remove(ended);
        return true;
    }

    // collectIsPressedAsState samples the active presses on every event.
    internal bool UpdatePresses(List<Press> presses)
    {
        if (this is Press press) presses.Add(press);
        else if (EndedStart is Press released) presses.Remove(released);
        return presses.Count != 0;
    }

    // Avalonia tears down capture and notifies clients synchronously. A visual
    // collector can distinguish cleanup which Compose emits during composition
    // from ordinary input that was available before that frame.
    internal bool FromComposition { get; init; }
    public sealed class Press(Point position) : MaterialInteractionEvent { public Point Position { get; } = position; }
    public sealed class Release(Press press) : MaterialInteractionEvent { public Press Start { get; } = press; }
    public sealed class CancelPress(Press press) : MaterialInteractionEvent { public Press Start { get; } = press; }
    public sealed class Focus : MaterialInteractionEvent;
    public sealed class Unfocus(Focus focus) : MaterialInteractionEvent { public Focus Start { get; } = focus; }
    public sealed class HoverEnter : MaterialInteractionEvent;
    public sealed class HoverExit(HoverEnter enter) : MaterialInteractionEvent { public HoverEnter Start { get; } = enter; }
    public sealed class DragAndDropEnter : MaterialInteractionEvent;
    public sealed class DragAndDropExit(DragAndDropEnter enter) : MaterialInteractionEvent { public DragAndDropEnter Start { get; } = enter; }
    public sealed class DragStart : MaterialInteractionEvent;
    public sealed class DragStop(DragStart start) : MaterialInteractionEvent { public DragStart Start { get; } = start; }
    public sealed class DragCancel(DragStart start) : MaterialInteractionEvent { public DragStart Start { get; } = start; }
}
