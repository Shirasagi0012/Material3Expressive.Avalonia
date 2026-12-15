using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

// Configuration can be shared, but playback belongs to one attached presenter.
// Each host chooses its own configuration property and owns the transition policy.
internal interface ISurfaceElevation
{
    IDisposable Update(MaterialSurface surface, Control owner, MaterialInteractionController interaction,
        bool updateInteraction, IDisposable? playback);
}

public sealed partial class MaterialSurface
{
    internal static readonly AttachedProperty<AvaloniaProperty?> ElevationSourceProperty =
        AvaloniaProperty.RegisterAttached<Control, AvaloniaProperty?>("ElevationSource", typeof(MaterialSurface));

    private IDisposable? _elevationPlayback;

    void IInteractionPresenter.UpdateElevation(Control owner, MaterialInteractionController controller,
        bool updateInteraction, AvaloniaProperty? changedProperty)
    {
        var source = owner.GetValue(ElevationSourceProperty);
        if (source is null || changedProperty is not null && changedProperty != source) return;
        if (owner.GetValue(source) is not ISurfaceElevation elevation)
        {
            _elevationPlayback?.Dispose();
            _elevationPlayback = null;
            return;
        }
        if (controller.Motion is not { Lifetime.IsCancellationRequested: false }) return;
        _elevationPlayback = elevation.Update(this, owner, controller, updateInteraction, _elevationPlayback);
    }
}
