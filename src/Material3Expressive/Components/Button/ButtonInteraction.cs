using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

// Button.kt / ToggleButton.kt / SplitButton.kt: shape and elevation collectors live outside
// the indication node. The template layout owns their composition lifetime.
internal sealed class ButtonInteraction : IDisposable
{
    public static readonly AttachedProperty<bool> IsPressedProperty =
        AvaloniaProperty.RegisterAttached<Button, bool>("IsPressed", typeof(ButtonInteraction));
    public static bool GetIsPressed(Button button) => button.GetValue(IsPressedProperty);
    public static void SetIsPressed(Button button, bool value) => button.SetValue(IsPressedProperty, value);

    internal static readonly AttachedProperty<InteractionState?> ElevationInteractionProperty =
        AvaloniaProperty.RegisterAttached<Button, InteractionState?>("ElevationInteraction", typeof(ButtonInteraction));

    private readonly Button _owner;
    private readonly FrameInteractionSource _source;
    private readonly List<MaterialInteractionEvent.Press> _presses = [];
    private readonly List<MaterialInteractionEvent> _elevationInteractions = [];
    private bool _collectPresses;

    private readonly MaterialSurface? _surface;
    private IDisposable? _selectionFrame, _background, _foreground, _stateLayer;

    internal ButtonInteraction(Button owner, MaterialSurface? surface)
    {
        _owner = owner;
        _surface = surface;
        if (owner is ToggleButton toggle && surface is not null)
        {
            surface.CommitCheckedOverlay(toggle.IsChecked == true);
            toggle.AddHandler(ToggleButton.IsCheckedChangedEvent, CheckedChanged, handledEventsToo: true);
        }
        _source = new(owner, MaterialButton.InteractionSourceProperty, ReceiveInteraction, SourceReplaced);
        owner.SetValue(ElevationInteractionProperty, InteractionState.None);
        UpdateShapeCollection();
        owner.PropertyChanged += OwnerChanged;
        _source.Attach();
    }

    // Avalonia raises IsCheckedChanged before refreshing bindings. Keep the native
    // owner synchronous for Click, UIA and two-way binding. Only the template paint
    // stays at its previous selection until the next composition.
    private void CheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (e.Source != _owner || _selectionFrame is not null || _surface is not { } surface) return;
        if (TopLevel.GetTopLevel(_owner) is not { } window) return;
        _selectionFrame = AnimationScope.GetRoot(window).ScheduleFrameCommit(ReleaseSelection);
        _background = surface.SetValue(MaterialSurface.BackgroundProperty, surface.Background, BindingPriority.Animation);
        _foreground = surface.SetValue(TextElement.ForegroundProperty, TextElement.GetForeground(surface), BindingPriority.Animation);
        _stateLayer = surface.SetValue(MaterialSurface.StateLayerBrushProperty, surface.StateLayerBrush, BindingPriority.Animation);
    }

    private void ReleaseSelection()
    {
        _selectionFrame?.Dispose();
        _background?.Dispose();
        _foreground?.Dispose();
        _stateLayer?.Dispose();
        if (_owner is ToggleButton toggle) _surface?.CommitCheckedOverlay(toggle.IsChecked == true);
        _selectionFrame = _background = _foreground = _stateLayer = null;
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == MaterialButton.InteractionSourceProperty) _source.Update();
        if (e.Property == MaterialButton.PressedCornerRadiusProperty || e.Property == MaterialButton.ShapeProperty
            || e.Property == MaterialButton.PressedShapeProperty) UpdateShapeCollection();
    }

    private void UpdateShapeCollection()
    {
        var collect = _owner is ToggleButton || MaterialButton.GetPressedCornerRadius(_owner) is not null
            || MaterialButton.GetShape(_owner) is not null && MaterialButton.GetPressedShape(_owner) is not null;
        if (_collectPresses == collect) return;
        _collectPresses = collect;
        _presses.Clear();
        SetIsPressed(_owner, false);
    }

    private void SourceReplaced(MaterialInteractionController controller)
    {
        // Elevation remembers all starts, while the shape retains the last pressed value.
        _presses.Clear();
        controller.ResetSourceIndication(preserveSurfaceMotion: true);
    }

    private void ReceiveInteraction(MaterialInteractionEvent interaction)
    {
        if (_collectPresses)
            SetIsPressed(_owner, interaction.UpdatePresses(_presses));

        interaction.UpdateActive(_elevationInteractions, InteractionState.Pressed | InteractionState.Hovered | InteractionState.Focused);
        _owner.SetValue(ElevationInteractionProperty,
            _elevationInteractions.LastOrDefault()?.StartState ?? InteractionState.None);
    }

    public void Dispose()
    {
        _owner.PropertyChanged -= OwnerChanged;
        if (_owner is ToggleButton toggle)
            toggle.RemoveHandler(ToggleButton.IsCheckedChangedEvent, CheckedChanged);
        ReleaseSelection();
        if (_owner is ToggleButton) _surface?.CommitCheckedOverlay(null);
        _source.Detach();
        _presses.Clear();
        _elevationInteractions.Clear();
        SetIsPressed(_owner, false);
        _owner.ClearValue(ElevationInteractionProperty);
    }
}
