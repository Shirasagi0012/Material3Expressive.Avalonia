// ExposedDropdownMenu / DropdownMenuContent at the fixed Material3 baseline.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal sealed class ComboBoxPopup : NativeMenuPopup
{
    protected override bool Animate => true;

    public ComboBoxPopup() => CustomPopupPlacementCallback = PlaceMenu;

    private void PlaceMenu(CustomPopupPlacement placement)
    {
        if (TopLevel.GetTopLevel(placement.Target) is not { } window) return;
        var density = window.RenderScaling;
        int Pixel(double dip) => MathUtils.DipToPx(dip, density);
        var anchor = placement.AnchorRectangle;
        var rtl = placement.Target.FlowDirection == FlowDirection.RightToLeft;
        var provider = new ExposedDropdownMenuPositionProvider(density);
        var position = provider.CalculatePosition(
            new(Pixel(anchor.X), Pixel(anchor.Y), Pixel(anchor.Width), Pixel(anchor.Height)),
            new(Pixel(window.ClientSize.Width), Pixel(window.ClientSize.Height)), rtl,
            new(Pixel(placement.PopupSize.Width), Pixel(placement.PopupSize.Height)));
        if (Child is { } layer)
            layer.RenderTransformOrigin = rtl
                ? new RelativePoint(1 - provider.TransformOrigin.Point.X, provider.TransformOrigin.Point.Y, RelativeUnit.Relative)
                : provider.TransformOrigin;
        placement.AnchorRectangle = new Rect(position.X / density, position.Y / density, 0, 0);
        placement.Anchor = rtl ? PopupAnchor.TopRight : PopupAnchor.TopLeft;
        placement.Gravity = rtl ? PopupGravity.BottomLeft : PopupGravity.BottomRight;
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
    }
}
