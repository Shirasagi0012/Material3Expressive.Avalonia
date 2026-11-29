using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal sealed class NavigationSuitePanel : Panel
{
    private Rect _content, _navigation, _primary;
    private bool _bottom;
    private NavigationSuiteScaffoldLayout Owner => (NavigationSuiteScaffoldLayout)TemplatedParent!;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsFinite(availableSize.Width) || !double.IsFinite(availableSize.Height))
            throw new InvalidOperationException("NavigationSuiteScaffoldLayout requires a finite client area.");
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        Rect Box(int x, int y, int w, int h) => new(x / scale, y / scale, w / scale, h / scale);
        var w = Px(availableSize.Width);
        var h = Px(availableSize.Height);
        var navigation = Children[1];
        var primary = (ContentPresenter)Children[2];
        navigation.Measure(availableSize);
        var navWidth = Px(navigation.DesiredSize.Width);
        var navHeight = Px(navigation.DesiredSize.Height);
        _bottom = Owner.NavigationSuiteType is NavigationSuiteType.NavigationBar
            or NavigationSuiteType.ShortNavigationBarCompact or NavigationSuiteType.ShortNavigationBarMedium;
        navigation.ZIndex = _bottom ? 1 : -1;
        primary.IsVisible = _bottom;
        if (_bottom) primary.Measure(availableSize);
        else
        {
            // Compose measures this slot even when it is not placed. Hide only the presenter.
            primary.ApplyTemplate();
            primary.Child?.Measure(availableSize);
        }

        var progress = Owner.Progress;
        if (_bottom)
        {
            var visibleHeight = (int)(navHeight * progress);
            var primaryWidth = Px(primary.DesiredSize.Width);
            var primaryHeight = Px(primary.DesiredSize.Height);
            var padding = Px(16);
            var x = Owner.PrimaryActionContentHorizontalAlignment switch
            {
                HorizontalAlignment.Left => padding,
                HorizontalAlignment.Center => (w - primaryWidth) / 2,
                _ => w - primaryWidth - padding
            };
            _navigation = Box(0, h - visibleHeight, navWidth, navHeight);
            _primary = Box(x, h - primaryHeight - padding - visibleHeight, primaryWidth, primaryHeight);
            _content = Box(0, 0, w, Math.Max(0, h - visibleHeight));
        }
        else
        {
            var visibleWidth = (int)(navWidth * progress);
            _navigation = Box((int)(-navWidth * (1f - progress)), 0, navWidth, navHeight);
            _content = Box(visibleWidth, 0, Math.Max(0, w - visibleWidth), h);
        }
        Children[0].Measure(_content.Size);
        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Children[0].Arrange(_content);
        Children[1].Arrange(_navigation);
        if (_bottom) Children[2].Arrange(_primary);
        return finalSize;
    }
}
