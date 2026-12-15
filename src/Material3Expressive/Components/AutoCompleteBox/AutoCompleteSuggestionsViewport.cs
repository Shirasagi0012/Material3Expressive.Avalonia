using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

internal sealed class AutoCompleteSuggestionsViewport : Decorator
{
    private PlatformWindowInsets? _insets;
    private Thickness _padding;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TemplatedParent is not AutoCompleteBox anchor || TopLevel.GetTopLevel(anchor) is not { } window) return;
        _insets = new PlatformWindowInsets(window, UpdateViewport);
        LayoutUpdated += UpdateAvailableSpace;
        UpdateViewport();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= UpdateAvailableSpace;
        _insets?.Dispose();
        _insets = null;
        MaterialWindowInsets.SetSceneInsets(this, null);
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateViewport()
    {
        if (Parent is not Popup popup || TemplatedParent is not AutoCompleteBox anchor ||
            TopLevel.GetTopLevel(anchor) is not { } window) return;
        _padding = _insets!.Read(usePlatformInsets: true);
        MaterialWindowInsets.SetSceneInsets(this, _padding);
        UpdateAvailableSpace(null, EventArgs.Empty);

        // The native overlay positioner already sees IInsetsManager. Only a
        // host-supplied safe area needs an alternative to its screen bounds.
        var useOverride = MaterialWindowInsets.GetSystemBarsOverride(window) is not null;
        if (useOverride) popup.CustomPopupPlacementCallback = PlaceWithinOverride;
        popup.SetCurrentValue(Popup.PlacementProperty, useOverride ? PlacementMode.Custom : PlacementMode.BottomEdgeAlignedLeft);
        popup.PlacementRect = new Rect(anchor.Bounds.Size);
        popup.PlacementRect = null;
    }

    private void UpdateAvailableSpace(object? sender, EventArgs e)
    {
        if (TemplatedParent is not AutoCompleteBox anchor || TopLevel.GetTopLevel(anchor) is not { } window ||
            anchor.TransformToVisual(window) is not { } transform) return;

        // Measure against the same transformed rectangle as IPopupPositioner.CalculateAnchorRect.
        var bounds = new Rect(anchor.Bounds.Size).TransformToAABB(transform);
        var viewport = new Rect(window.ClientSize).Deflate(_padding);
        var above = bounds.Top - viewport.Top;
        var below = viewport.Bottom - bounds.Bottom;
        MaxHeight = Math.Clamp(Math.Max(above, below), 0, viewport.Height);
        MaxWidth = viewport.Width;
        MinWidth = Math.Min(anchor.Bounds.Width, viewport.Width);
    }

    private void PlaceWithinOverride(CustomPopupPlacement placement)
    {
        if (TopLevel.GetTopLevel(placement.Target) is not { } window) return;
        var layout = new PopupLayout(window, _padding);
        var bounds = layout.AnchorBounds(placement.AnchorRectangle);
        var size = layout.ToPixels(placement.PopupSize);
        var rtl = placement.Target.FlowDirection == FlowDirection.RightToLeft;
        // ManagedPopupPositioner.Calculate for BottomEdgeAlignedLeft. Flip
        // only if the opposite alignment fits, then slide into the viewport.
        var start = bounds.X;
        var end = bounds.Right - size.Width;
        var x = rtl ? end : start;
        var other = rtl ? start : end;
        var y = bounds.Bottom;
        var viewport = layout.WindowSize;
        if ((x < 0 || x + size.Width > viewport.Width) && other >= 0 && other + size.Width <= viewport.Width)
            x = other;
        if ((y < 0 || y + size.Height > viewport.Height) && bounds.Y >= size.Height && bounds.Y <= viewport.Height)
            y = bounds.Y - size.Height;
        layout.Place(placement, new PixelPoint(x, y), rtl, clip: true);
    }
}
