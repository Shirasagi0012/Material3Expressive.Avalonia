// ExposedDropdownMenu / DropdownMenuContent at the fixed Material3 baseline.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

internal sealed class ComboBoxPopup : NativeMenuPopup
{
    protected override bool Animate => true;

    public ComboBoxPopup() => CustomPopupPlacementCallback = PlaceMenu;

    private void PlaceMenu(CustomPopupPlacement placement)
    {
        if (TopLevel.GetTopLevel(placement.Target) is not { } window) return;
        MenuPlacement.Place(placement, new PopupLayout(window, default), placement.AnchorRectangle,
            new ExposedDropdownMenuPositionProvider(window.RenderScaling), Child,
            placement.Target.FlowDirection == FlowDirection.RightToLeft, clip: false);
    }
}
