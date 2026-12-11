using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Interaction;

// For components that only need the controller's feedback from this source.
// Collectors that also track shape, elevation or activation have their own replacement order.
// Store directly in a mutable field on each owner. The default value is disconnected.
internal struct IndicationSourceBinding
{
    private MaterialInteractionSource? _local;
    private MaterialInteractionSource? _connected;

    internal void ConnectIfAttached(Control owner, StyledProperty<MaterialInteractionSource?> property)
    {
        if (owner.IsAttachedToVisualTree()) Connect(owner, owner.GetValue(property));
    }

    internal void Connect(Control owner, MaterialInteractionSource? source)
    {
        source ??= _local ??= new MaterialInteractionSource();
        if (ReferenceEquals(_connected, source)) return;

        var replacing = _connected is not null;
        // Publish the choice before cancellation handlers on the old stream can run.
        _connected = source;
        var controller = MaterialInteraction.GetOrCreate(owner);
        controller.ConnectSource(source);
        if (replacing) controller.ResetSourceIndication();
    }

    internal void Disconnect(Control owner)
    {
        MaterialInteraction.GetOrCreate(owner).ConnectSource(null);
        _connected = null;
    }
}
