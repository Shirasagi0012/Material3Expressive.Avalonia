using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

// Fixed Scaffold.kt: ScaffoldLayout. All calculations use physical integer pixels; RTL is
// converted to Avalonia's mirrored local coordinates only when placing a slot.
internal sealed class ScaffoldLayout : Panel
{
    public static readonly StyledProperty<double> FabSpacingProperty =
        AvaloniaProperty.Register<ScaffoldLayout, double>(nameof(FabSpacing));
    public double FabSpacing
    {
        get => GetValue(FabSpacingProperty);
        set => SetValue(FabSpacingProperty, value);
    }

    static ScaffoldLayout() => AffectsMeasure<ScaffoldLayout>(FabSpacingProperty);

    private int _leftInset, _rightInset, _fabLeft, _fabOffset, _snackbarOffset;
    private bool _hasFab;

    // The template's traversal order is independent of measurement and Z-order.
    private ContentPresenter TopBar => (ContentPresenter)Children[0];
    private Control Body => Children[1];
    private Control Snackbar => Children[2];
    private Control Fab => Children[3];
    private ContentPresenter BottomBar => (ContentPresenter)Children[4];

    private bool FabFollowsBottomBar => ((Scaffold)TemplatedParent!).FloatingActionButtonPosition != FabPosition.EndOverlay;

    internal IEnumerable<(Control Slot, bool FollowsBottomBar)> BottomBarOverlays()
    {
        // Live composition observes the presenter's DIP size. MeasureOverride
        // separately uses integer pixel sizes for Compose slot placement.
        var follows = FabFollowsBottomBar;
        var hasFab = Fab.DesiredSize is { Width: > 0, Height: > 0 };
        yield return (Snackbar, follows || !hasFab);
        yield return (Fab, follows);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = (Scaffold)TemplatedParent!;
        // Like SubcomposeLayout using constraints.maxWidth/maxHeight, Scaffold requires bounded
        // screen constraints. It has no intrinsic/wrap-content measurement in Compose.
        if (!double.IsFinite(availableSize.Width) || !double.IsFinite(availableSize.Height))
            throw new InvalidOperationException("Scaffold requires bounded width and height. Set Height when hosting it in a vertical ScrollViewer.");
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        var width = Px(availableSize.Width);
        var height = Px(availableSize.Height);
        var loose = new Size(width / scale, height / scale);
        var insets = owner.ContentWindowInsets;
        var consumed = owner.GetValue(MaterialWindowInsets.ConsumedPaddingProperty);
        _leftInset = Math.Max(0, Px(insets.Left) - Px(consumed.Left));
        _rightInset = Math.Max(0, Px(insets.Right) - Px(consumed.Right));
        var topInset = Math.Max(0, Px(insets.Top) - Px(consumed.Top));
        var bottomInset = Math.Max(0, Px(insets.Bottom) - Px(consumed.Bottom));
        var insetConstraints = new Size(Math.Max(0, width - _leftInset - _rightInset) / scale,
            Math.Max(0, height - bottomInset) / scale);
        TopBar.Measure(loose);
        Snackbar.Measure(insetConstraints);
        Fab.Measure(insetConstraints);
        var fabWidth = Px(Fab.DesiredSize.Width);
        var fabHeight = Px(Fab.DesiredSize.Height);
        _hasFab = fabWidth != 0 && fabHeight != 0;
        var spacing = Px(FabSpacing);
        var rtl = owner.FlowDirection == FlowDirection.RightToLeft;
        _fabLeft = owner.FloatingActionButtonPosition switch
        {
            FabPosition.Start => rtl ? width - spacing - fabWidth - _rightInset : spacing + _leftInset,
            FabPosition.End or FabPosition.EndOverlay => rtl ? spacing + _leftInset : width - spacing - fabWidth - _rightInset,
            _ => (width - fabWidth + _leftInset - _rightInset) / 2,
        };
        BottomBar.Measure(loose);
        // A present zero-height bar still replaces the corresponding inset, matching the
        // presence of a zero-height placeable rather than an empty composable lambda.
        var bottomHeight = BottomBar.Child is not null ? Px(BottomBar.DesiredSize.Height) : (int?)null;
        _fabOffset = !_hasFab ? 0 : bottomHeight is null || !FabFollowsBottomBar
            ? fabHeight + spacing + bottomInset : bottomHeight.Value + fabHeight + spacing;
        var snackbarHeight = Px(Snackbar.DesiredSize.Height);
        _snackbarOffset = snackbarHeight == 0 ? 0 : snackbarHeight + (_hasFab ? _fabOffset : bottomHeight ?? bottomInset);
        owner.UpdateContentPadding(new Thickness((rtl ? _rightInset : _leftInset) / scale,
            (TopBar.Child is null ? topInset : Px(TopBar.DesiredSize.Height)) / scale,
            (rtl ? _leftInset : _rightInset) / scale, (bottomHeight ?? bottomInset) / scale));
        Body.Measure(loose);
        return loose;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var width = MathUtils.DipToPx(finalSize.Width, scale);
        var height = MathUtils.DipToPx(finalSize.Height, scale);
        void Place(Control child, int x, int y)
        {
            var childWidth = MathUtils.DipToPx(child.DesiredSize.Width, scale);
            var childHeight = MathUtils.DipToPx(child.DesiredSize.Height, scale);
            if (FlowDirection == FlowDirection.RightToLeft) x = width - x - childWidth;
            child.Arrange(new Rect(x / scale, y / scale, childWidth / scale, childHeight / scale));
        }
        Place(TopBar, 0, 0);
        Place(Body, 0, 0);
        var snackbarWidth = MathUtils.DipToPx(Snackbar.DesiredSize.Width, scale);
        Place(Snackbar, (width - snackbarWidth + _leftInset - _rightInset) / 2, height - _snackbarOffset);
        if (_hasFab) Place(Fab, _fabLeft, height - _fabOffset);
        else Fab.Arrange(default);
        Place(BottomBar, 0, height - MathUtils.DipToPx(BottomBar.DesiredSize.Height, scale));
        return finalSize;
    }
}
