using Avalonia;

namespace Material3Expressive.Foundation.Overlays;

internal static class PopupLayout
{
    // ComposeSceneLayerMeasurePolicy.kt / preferredDialogWidth.
    internal static double PlatformWidth(Size window)
    {
        var shortest = Math.Min(window.Width, window.Height);
        return Math.Min(window.Width, shortest >= 600 ? 580 : shortest >= 480 ? 440 : 320);
    }

    // Fixed desktop Popup.skiko.kt / clipPosition, after the provider chooses a physical origin.
    internal static PixelPoint ClipPosition(PixelPoint origin, PixelSize content, PixelSize window) =>
        new(Math.Clamp(origin.X, 0, Math.Max(0, window.Width - content.Width)),
            Math.Clamp(origin.Y, 0, Math.Max(0, window.Height - content.Height)));
}
