using Avalonia.Controls;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Catalog;

// The sample emits these events, so it also owns the exit on replacement and detach.
internal sealed class HoverPreview
{
    private (MaterialInteractionSource Source, MaterialInteractionEvent.HoverEnter Enter)? _active;

    internal HoverPreview(Control owner) => owner.DetachedFromVisualTree += (_, _) => End();

    internal void Toggle(MaterialInteractionSource source)
    {
        if (_active is not null)
        {
            End();
            return;
        }
        var enter = new MaterialInteractionEvent.HoverEnter();
        _active = (source, enter);
        source.Emit(enter);
    }

    internal void End()
    {
        if (_active is not { } active) return;
        _active = null;
        active.Source.Emit(new MaterialInteractionEvent.HoverExit(active.Enter));
    }
}
