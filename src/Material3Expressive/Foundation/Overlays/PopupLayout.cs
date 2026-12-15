using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;

namespace Material3Expressive.Foundation.Overlays;

// Popup.skiko.kt / positionWithInsets. Providers, including custom ones, see
// integer pixels relative to the unoccluded window. Only the final placement
// knows about the physical inset offset and Avalonia's direction mirroring.
internal readonly struct PopupLayout(TopLevel window, Thickness insets)
{
    private int Pixel(double dip) => MathUtils.DipToPx(dip, window.RenderScaling);

    internal PixelSize WindowSize => new(
        Math.Max(0, Pixel(window.ClientSize.Width) - Pixel(insets.Left) - Pixel(insets.Right)),
        Math.Max(0, Pixel(window.ClientSize.Height) - Pixel(insets.Top) - Pixel(insets.Bottom)));
    internal PixelSize ToPixels(Size size) => new(Pixel(size.Width), Pixel(size.Height));
    internal PixelRect AnchorBounds(Rect anchor) =>
        new(Pixel(anchor.X) - Pixel(insets.Left), Pixel(anchor.Y) - Pixel(insets.Top),
            Pixel(anchor.Width), Pixel(anchor.Height));

    internal PixelPoint Place(CustomPopupPlacement placement, PixelPoint position, bool rtl, bool clip)
    {
        if (clip) position = ClipPosition(position, ToPixels(placement.PopupSize), WindowSize);
        var origin = new PixelPoint(Pixel(insets.Left) + position.X, Pixel(insets.Top) + position.Y);
        placement.AnchorRectangle = new Rect(origin.X / window.RenderScaling, origin.Y / window.RenderScaling, 0, 0);
        placement.Anchor = rtl ? PopupAnchor.TopRight : PopupAnchor.TopLeft;
        placement.Gravity = rtl ? PopupGravity.BottomLeft : PopupGravity.BottomRight;
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
        return origin;
    }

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
