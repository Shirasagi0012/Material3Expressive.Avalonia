using Avalonia;

namespace Material3Expressive.Foundation.Overlays;

internal static class PopupLayout
{
    // Fixed desktop Popup.skiko.kt / clipPosition, after the provider chooses a physical origin.
    internal static PixelPoint ClipPosition(PixelPoint origin, PixelSize content, PixelSize window) =>
        new(Math.Clamp(origin.X, 0, Math.Max(0, window.Width - content.Width)),
            Math.Clamp(origin.Y, 0, Math.Max(0, window.Height - content.Height)));
}
