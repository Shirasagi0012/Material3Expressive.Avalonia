using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Overlays;

// PopupOverlayLayer.MeasureOverride in Avalonia 12.1.5 enumerates its live
// children. A nested declaration may be attached and templated inside that
// loop. Re-read its request on Loaded, before creating a host or taking focus.
internal static class OverlayMount
{
    private static readonly AttachedProperty<Action?> PendingProperty =
        AvaloniaProperty.RegisterAttached<Control, Action?>("PendingPresentation", typeof(OverlayMount));

    internal static bool DeferNestedOpen(Control owner, Action present)
    {
        if (owner.IsLoaded || !owner.GetVisualAncestors().OfType<OverlayPopupHost>().Any()) return false;
        if (owner.GetValue(PendingProperty) is null)
        {
            owner.SetValue(PendingProperty, present);
            owner.Loaded += Loaded;
            owner.DetachedFromVisualTree += Detached;
        }
        return true;
    }

    private static void Loaded(object? sender, RoutedEventArgs e) => Take((Control)sender!)?.Invoke();
    private static void Detached(object? sender, VisualTreeAttachmentEventArgs e) => Take((Control)sender!);

    private static Action? Take(Control owner)
    {
        owner.Loaded -= Loaded;
        owner.DetachedFromVisualTree -= Detached;
        var update = owner.GetValue(PendingProperty);
        owner.ClearValue(PendingProperty);
        return update;
    }
}
