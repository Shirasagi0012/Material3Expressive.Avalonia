using System.Collections.Generic;

namespace Material3Expressive.Foundation.Interaction;

internal sealed partial class MaterialInteractionController
{
    private MaterialInteractionSource? _source;
    private bool _receivingSource;
    private bool _deferSourceStateLayer;
    private MaterialInteractionEvent.Press? _nativePress;
    private readonly Dictionary<Avalonia.Input.Key, MaterialInteractionEvent.Press> _nativeKeyPresses = [];
    private readonly Dictionary<InteractionState, MaterialInteractionEvent> _nativeInteractions = [];
    private readonly List<MaterialInteractionEvent> _sourceInteractions = [];
    private readonly Dictionary<MaterialInteractionEvent.Press, RippleAnimation> _sourceRipples = [];
    private readonly HashSet<MaterialInteractionEvent> _previousIndicationStarts = [];

    internal void ResetSourceIndication(bool preserveSurfaceMotion = false)
    {
        // A new Compose indication node observes future events only. The component's
        // independent interaction collector retains its active shape/color state.
        if (preserveSurfaceMotion)
        {
            // IconButton remembers its AnimatedShape outside the indication node. Replacing
            // that node must not snap or restart a shape animation already using this scope.
            _stateLayerSubscription?.Dispose();
            _stateLayerSubscription = null;
            _stateLayerAlpha?.Stop();
            _stateLayerAlpha = null;
            _shownInteraction = InteractionState.None;
            _shownSourceInteraction = null;
            foreach (var ripple in _ripples.ToArray()) ripple.Dispose();
            _ripples.Clear();
        }
        else ResetAnimations();
        _sourceRipples.Clear();
        _previousIndicationStarts.Clear();
        _previousIndicationStarts.UnionWith(_sourceInteractions);
        ResetIndicationObservers();
        if (_motion is null || _motion.Lifetime.IsCancellationRequested)
            _motion = ComposeAnimation.AnimationScope.CreateAttachment(_owner, "Interaction motion");
        _presenter?.OnInteractionFrame();
    }

    internal void ConnectSource(MaterialInteractionSource? source)
    {
        if (ReferenceEquals(_source, source)) return;
        var previous = _source;
        CancelSourceInput();
        if (!ReferenceEquals(previous, _source)) return; // Cancellation can unload or rebind the owner.
        if (previous is not null) previous.Interaction -= ReceiveInteraction;
        _source = source;
        _sourceInteractions.Clear();
        _sourceRipples.Clear();
        _previousIndicationStarts.Clear();
        ResetIndicationObservers(sourceChanged: true);
        _receivingSource = true;
        try
        {
            EndPress();
            Set(InteractionState.Focused, false);
            Set(InteractionState.Hovered, false);
            Set(InteractionState.Dragged, false);
        }
        finally { _receivingSource = false; }
        if (_source is not null)
        {
            _source.Interaction += ReceiveInteraction;
            // FocusableNode.update disposes the old interaction without replaying focus
            // into the new source. Only a subsequent native focus change emits a start.
        }
    }

    private void EmitNative(InteractionState state, bool active)
    {
        if (_source is null || active && !IsEnabled) return;
        if (active)
        {
            if (_nativeInteractions.ContainsKey(state)) return;
            MaterialInteractionEvent start = state switch
            {
                InteractionState.Focused => new MaterialInteractionEvent.Focus(),
                InteractionState.Hovered => new MaterialInteractionEvent.HoverEnter(),
                InteractionState.Dragged => new MaterialInteractionEvent.DragStart(),
                _ => throw new InvalidOperationException("Presses carry their position through StartPress."),
            };
            _nativeInteractions.Add(state, start);
            _source.Emit(start);
        }
        else if (_nativeInteractions.Remove(state, out var start)) _source.Emit(End(start));
    }

    private static MaterialInteractionEvent End(MaterialInteractionEvent start) => start switch
    {
        MaterialInteractionEvent.Focus focus => new MaterialInteractionEvent.Unfocus(focus),
        MaterialInteractionEvent.HoverEnter hover => new MaterialInteractionEvent.HoverExit(hover),
        MaterialInteractionEvent.DragStart drag => new MaterialInteractionEvent.DragCancel(drag),
        MaterialInteractionEvent.Press press => new MaterialInteractionEvent.CancelPress(press),
        _ => throw new ArgumentException("Expected an interaction start.", nameof(start)),
    };

    private void CancelSourceInput()
    {
        if (_source is not { } source) return;
        // Detach the entire batch before the first callback. A cancellation
        // handler may unmount the owner, but every end belongs to this stream.
        var starts = _nativeInteractions.Values.ToArray();
        _nativeInteractions.Clear();
        var press = _nativePress;
        _nativePress = null;
        CancelSourceKeyPresses();
        if (press is not null) source.Emit(new MaterialInteractionEvent.CancelPress(press));
        foreach (var start in starts) source.Emit(End(start));
    }

    private void CancelSourceKeyPresses()
    {
        var source = _source;
        var presses = _nativeKeyPresses.Values.ToArray();
        _nativeKeyPresses.Clear();
        foreach (var press in presses) source?.Emit(new MaterialInteractionEvent.CancelPress(press));
    }

    private void ReceiveInteraction(MaterialInteractionEvent interaction)
    {
        if (!interaction.UpdateActive(_sourceInteractions)) return;
        var start = interaction.EndedStart;
        if (start is not null) _previousIndicationStarts.Remove(start);
        var wasReceiving = _receivingSource;
        _receivingSource = true;
        try
        {
            if (interaction is MaterialInteractionEvent.Press press)
            {
                var count = _ripples.Count;
                StartPress(press.Position);
                if (_ripples.Count > count) _sourceRipples[press] = _ripples[^1];
            }
            else if (start is MaterialInteractionEvent.Press released && _sourceRipples.Remove(released, out var ripple))
                ripple.Finish();
            // Preserve identity and arrival order, including two overlapping starts of the same kind.
            // StateLayer uses the last surviving interaction; shape uses the aggregate flags.
            _interactions.Clear();
            _interactions.AddRange(_sourceInteractions.Select(e => e.StartState));
            _interaction = _interactions.Aggregate(InteractionState.None, (flags, next) => flags | next);
            var indicationGeneration = _indicationGeneration;
            if (_deferSourceStateLayer && Motion is { } motion)
                _ = motion.Launch(async ct =>
                {
                    if (!await motion.WaitForNextFrameAsync(ct)) return;
                    if (indicationGeneration == _indicationGeneration) PublishIndication(interaction);
                }, "Disabled source focus indication exit");
            else PublishIndication(interaction);
            if (!_deferSourceStateLayer) UpdateStateLayer();
            NotifyInteractionChanged(sourceEvent: true);
        }
        finally { _receivingSource = wasReceiving; }
    }
}
