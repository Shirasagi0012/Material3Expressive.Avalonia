using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

public sealed partial class MaterialSurface
{
    // Both animations bind this presenter's ShadowElevation. ResetMotion removes the
    // bindings before the controller disposes the attachment's animation scope.
    private ButtonElevationController? _buttonElevation;
    private FloatingActionButtonElevationController? _fabElevation;

    void IInteractionPresenter.UpdateElevation(Control owner, MaterialInteractionController controller,
        bool updateInteraction, AvaloniaProperty? changedProperty)
    {
        if (changedProperty is not null && changedProperty != MaterialButton.ElevationProperty
            && changedProperty != FloatingActionButton.ElevationProperty) return;

        var motion = controller.Motion;
        if (owner is FloatingActionButton fab)
        {
            if (motion is null || motion.Lifetime.IsCancellationRequested) return;
            if (fab.Elevation is not { } elevation)
            {
                _fabElevation?.Dispose();
                _fabElevation = null;
                return;
            }
            var interaction = controller.LastPressHoverOrFocus;
            if (_fabElevation is null)
                _fabElevation = new FloatingActionButtonElevationController(this, motion, elevation, interaction);
            else
            {
                _fabElevation.UpdateConfiguration(elevation);
                // FAB updates its interaction collector independently of configuration.
                if (updateInteraction) _fabElevation.UpdateInteraction(interaction);
            }
            return;
        }

        if (owner is not Button button || MaterialButton.GetElevation(button) is not { } values)
        {
            _buttonElevation?.Dispose();
            _buttonElevation = null;
            return;
        }
        if (motion is null || motion.Lifetime.IsCancellationRequested) return;

        // Button.kt collects only press, hover, and focus; drag belongs to other components.
        var target = button.GetValue(ButtonInteraction.ElevationInteractionProperty) ?? controller.LastPressHoverOrFocus;
        _buttonElevation ??= new ButtonElevationController(this, motion,
            ButtonElevationController.Target(values, target, controller.IsEnabled));
        _buttonElevation.Update(values, target, controller.IsEnabled);
    }
}
