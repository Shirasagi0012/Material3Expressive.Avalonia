using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using SmoothScroll.Avalonia.Controls;

namespace Material3Expressive.Components;

public partial class MultiAspectCarouselItem
{
    private IDisposable? _composition;
    private (ScrollPresenter Presenter, MaskLayout Layout, double Density) _boundLayout;

    // Only value data crosses to the compositor. A position in viewport DIP is
    // projected back into the item's unscaled coordinate space before masking.
    private readonly record struct MaskLayout(Size Size, Orientation Axis, double Start, double Inset,
        Size Viewport, bool OwnCross, float Spacing)
    {
        internal MultiAspectCarouselItemDrawInfo At(Vector position, double scale)
        {
            var horizontal = Axis == Orientation.Horizontal;
            var offset = (float)(Start + (Inset - (horizontal ? position.X : position.Y)) / scale);
            var main = (float)(horizontal ? Size.Width : Size.Height);
            var extent = (float)((horizontal ? Viewport.Width : Viewport.Height) / scale);
            var cross = OwnCross ? horizontal ? Size.Height : Size.Width
                : (horizontal ? Viewport.Height : Viewport.Width) / scale;
            return MultiAspectCarouselItemDrawInfo.Calculate(0, extent, offset, main, (float)cross,
                offset < extent && offset + main + Spacing > 0, Axis);
        }
    }

    private bool BindComposition(ScrollPresenter presenter, MaskLayout layout, double density)
    {
        if (_composition is not null && _boundLayout == (presenter, layout, density)) return true;
        ReleaseComposition();
        if (_outline is not MultiAspectOutline outline || !BorderThickness.IsUniform ||
            BorderThickness.Top > 0 && BorderBrush is not null and not ISolidColorBrush ||
            _maskShape.Capture(FlowDirection, density) is not { } draw) return false;
        var border = _borderShape.HasShape ? _borderShape.Capture(FlowDirection, density) : null;
        if (_borderShape.HasShape && border is null) return false;

        // The border reads this rectangle under the same compositor lock as
        // the clip writer. Neither callback accesses the controls or a brush.
        var current = new Rect(layout.Size);
        (Rect, Vector) Project(Vector position, double scale)
        {
            var info = layout.At(position, scale);
            current = info.Mask(layout.Size);
            return (current, info.Translation);
        }

        _composition = presenter.TryBindScrollMask(_mask!, _content!, Project, draw);
        if (_composition is null) return false;
        _boundLayout = (presenter, layout, density);
        outline.SetCompositionBounds(() => current, border);
        return true;
    }

    private void ReleaseComposition()
    {
        if (_composition is null) return;
        _composition.Dispose();
        _composition = null;
        _boundLayout = default;
        if (_outline is MultiAspectOutline outline) outline.SetCompositionBounds(null);
    }
}
