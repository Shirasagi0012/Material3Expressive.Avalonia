using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Overlays;

internal static class OverlayFocus
{
    // Logical ownership may stay with the declaration outside the popup. Enumerate
    // the mounted visual content, keeping sibling order for equal tab indices.
    internal static Control[] TabStops(Control layer) =>
        layer.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.IsTabStop && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)
            .OrderBy(KeyboardNavigation.GetTabIndex).ToArray();
}
