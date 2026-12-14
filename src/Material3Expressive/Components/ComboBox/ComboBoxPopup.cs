// ExposedDropdownMenu / DropdownMenuContent at the fixed Material3 baseline.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

internal sealed class ComboBoxPopup : NativeMenuPopup
{
    protected override bool Animate => true;

    private ComboBox? _owner;
    private PlatformWindowInsets? _insets;
    private Thickness _padding;

    public ComboBoxPopup()
    {
        CustomPopupPlacementCallback = PlaceMenu;
        Opened += (_, _) =>
        {
            if (TemplatedParent is not ComboBox owner || TopLevel.GetTopLevel(owner) is not { } window) return;
            _owner = owner;
            _insets = new PlatformWindowInsets(window, UpdateViewport);
            owner.LayoutUpdated += UpdateAvailableHeight;
            owner.PropertyChanged += OwnerChanged;
            UpdateViewport();
        };
        Closed += (_, _) =>
        {
            if (_owner is not null)
            {
                _owner.LayoutUpdated -= UpdateAvailableHeight;
                _owner.PropertyChanged -= OwnerChanged;
                _owner = null;
            }
            _insets?.Dispose();
            _insets = null;
            _padding = default;
            if (Child is { } child) MaterialWindowInsets.SetSceneInsets(child, null);
        };
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == MaterialComboBox.UsePlatformInsetsProperty) UpdateViewport();
    }

    private void UpdateViewport()
    {
        if (_owner is null || TopLevel.GetTopLevel(_owner) is not { } window) return;
        _padding = _insets!.Read(MaterialComboBox.GetUsePlatformInsets(_owner));
        if (Child is { } child) MaterialWindowInsets.SetSceneInsets(child, _padding);
        MaxWidth = window.ClientSize.Deflate(_padding).Width;
        UpdateAvailableHeight(null, EventArgs.Empty);
        // A shifted safe area can keep the same size. Invalidate the native
        // placement without retaining a stale copy of the anchor rectangle.
        if (PlacementTarget is { } anchor)
        {
            PlacementRect = new Rect(anchor.Bounds.Size);
            PlacementRect = null;
        }
    }

    private void UpdateAvailableHeight(object? sender, EventArgs e)
    {
        if (_owner is not { } anchor || Child is not { } chrome || TopLevel.GetTopLevel(anchor) is not { } window ||
            anchor.PhysicalOriginIn(window) is not { } origin) return;

        var gap = ExposedDropdownMenu.CalculateMaxHeight(new Rect(origin, anchor.Bounds.Size),
            window.ClientSize.Height, window.RenderScaling);
        chrome.MaxHeight = Math.Min(gap, window.ClientSize.Deflate(_padding).Height);
    }

    private void PlaceMenu(CustomPopupPlacement placement)
    {
        if (TopLevel.GetTopLevel(placement.Target) is not { } window) return;
        MenuPlacement.Place(placement, new PopupLayout(window, _padding), placement.AnchorRectangle,
            new ExposedDropdownMenuPositionProvider(window.RenderScaling), Child,
            placement.Target.FlowDirection == FlowDirection.RightToLeft, clip: true);
    }
}
