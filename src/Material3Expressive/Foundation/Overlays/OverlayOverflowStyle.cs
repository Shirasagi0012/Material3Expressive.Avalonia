using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;

namespace Material3Expressive.Foundation.Overlays;

/// <summary>Allow shadows and spring overshoot through both in-window popup wrappers.</summary>
internal sealed class OverlayOverflowStyle : Style
{
    public OverlayOverflowStyle() : base(s => Selectors.Or(
        s.OfType<OverlayPopupHost>(),
        s.OfType<OverlayPopupHost>().Template().OfType<LayoutTransformControl>()))
    {
        Setters.Add(new Setter(Visual.ClipToBoundsProperty, false));
    }

    internal static void Install(Popup popup)
    {
        // Reopening a native template reuses its popup. Explicit caller styles
        // must remain later in the cascade.
        if (!popup.Styles.OfType<OverlayOverflowStyle>().Any())
            popup.Styles.Insert(0, new OverlayOverflowStyle());
    }
}
