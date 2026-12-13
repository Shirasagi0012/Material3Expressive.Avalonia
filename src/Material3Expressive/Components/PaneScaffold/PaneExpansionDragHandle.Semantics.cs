// Fixed PaneExpansionDraggableModifier.kt, semanticsAction and semanticsWithDefaults. Apache-2.0.
using Avalonia;
using Avalonia.Input;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>Replaces the divider's default anchor descriptions and activation action.</summary>
public sealed record PaneExpansionHandleSemantics(
    string? Description = null, string? StateDescription = null, string? ActionLabel = null, Func<bool>? OnClick = null);

public sealed partial class PaneExpansionDragHandle
{
    public static readonly StyledProperty<PaneExpansionHandleSemantics?> SemanticsProperty =
        AvaloniaProperty.Register<PaneExpansionDragHandle, PaneExpansionHandleSemantics?>(nameof(Semantics));
    public PaneExpansionHandleSemantics? Semantics { get => GetValue(SemanticsProperty); set => SetValue(SemanticsProperty, value); }

    private MaterialInteractionController? _interaction;
    private bool _clicking;
    private readonly Dictionary<Key, (MaterialInteractionSource Source, MaterialInteractionEvent.Press Press)> _keys = [];

    private void UpdateClickHandling()
    {
        var clickable = Semantics?.OnClick is not null;
        if (!clickable)
        {
            EndClick(true);
            CancelKeys();
        }
        SetCurrentValue(FocusableProperty, clickable);
        MaterialInteraction.SetIsInteractive(this, clickable);
        if (clickable)
        {
            _interaction ??= MaterialInteraction.GetOrCreate(this);
            // Draggable can claim a pressed pointer. It owns capture through release.
            _interaction.ObservedInput = InteractionState.Hovered | InteractionState.Focused;
        }
        _interaction?.ConnectSource(clickable ? ActiveSource : null);
    }

    private void EndClick(bool cancelled)
    {
        if (!_clicking) return;
        _clicking = false;
        _interaction?.EndPress(cancelled);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Source != this || e.Key is not (Key.Space or Key.Enter) || Semantics?.OnClick is null || !IsEffectivelyEnabled) return;
        e.Handled = true;
        if (_keys.ContainsKey(e.Key)) return;
        var press = new MaterialInteractionEvent.Press(new Rect(InputTarget.Bounds.Size).Center);
        var source = ActiveSource;
        _keys.Add(e.Key, (source, press));
        source.Emit(press);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Source != this || !_keys.Remove(e.Key, out var pair)) return;
        var action = !e.Handled && IsEffectivelyEnabled ? Semantics?.OnClick : null;
        pair.Source.Emit(action is null ? new MaterialInteractionEvent.CancelPress(pair.Press) : new MaterialInteractionEvent.Release(pair.Press));
        if (action is null) return;
        e.Handled = true;
        action();
    }

    private void CancelKeys()
    {
        var keys = _keys.Values.ToArray();
        _keys.Clear();
        foreach (var pair in keys) pair.Source.Emit(new MaterialInteractionEvent.CancelPress(pair.Press));
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        CancelKeys();
    }
}
