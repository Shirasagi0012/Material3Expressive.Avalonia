using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class WindowInsetsDefaultsTests
{
    private static readonly Thickness Bars = new(13, 7, 5, 11);

    [AvaloniaFact]
    public void EachThemeChoosesItsOwnEdgesAndOnlyStartTracksDirection()
    {
        using var clock = new MotionTestClockScope();
        var top = new TopAppBar();
        var bottom = new BottomAppBar();
        var search = new AppBarWithSearch();
        var inline = new InlineSearchBar();
        var bar = new NavigationBar();
        var compact = new ShortNavigationBar();
        var drawer = new PermanentDrawerSheet();
        var rail = new NavigationRail();
        var page = new Scaffold { Content = new Border() };
        var root = new Grid { Children = { top, bottom, search, inline, bar, compact, drawer, rail, page } };
        var window = DialogTests.Show(root);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, Bars);
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new(0, 0, 0, 80));
            window.UpdateLayout();
            Assert.Equal(Bars, page.ContentWindowInsets);
            Assert.Equal(Bars, page.ContentPadding);
            Assert.Equal(new Thickness(13, 7, 0, 11), rail.WindowInsets);
            Assert.Equal(rail.WindowInsets, drawer.WindowInsets);

            root.FlowDirection = FlowDirection.RightToLeft;
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 7, 5, 11), rail.WindowInsets);
            Assert.Equal(rail.WindowInsets, drawer.WindowInsets);
            Assert.Equal(new Thickness(13, 7, 5, 0), top.WindowInsets);
            Assert.Equal(top.WindowInsets, search.WindowInsets);
            Assert.Equal(top.WindowInsets, inline.WindowInsets);
            Assert.Equal(new Thickness(13, 0, 5, 11), bottom.WindowInsets);
            Assert.Equal(bottom.WindowInsets, bar.WindowInsets);
            Assert.Equal(bottom.WindowInsets, compact.WindowInsets);
            Assert.Equal(Bars, page.ContentWindowInsets);
            Assert.Equal(new Thickness(5, 7, 13, 11), page.ContentPadding);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReparentAndScalingUseTheNewWindowWithoutOverridingTheApplication()
    {
        using var clock = new MotionTestClockScope();
        var rail = new NavigationRail();
        var first = DialogTests.Show(rail);
        var host = new Border();
        var second = DialogTests.Show(host);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(first, Bars);
            MaterialWindowInsets.SetSystemBarsOverride(second, new(8.25, 5.75, 3.5, 6.25));
            Assert.Equal(new Thickness(13, 7, 0, 11), rail.WindowInsets);
            first.Content = null;
            first.UpdateLayout();
            host.Child = rail;
            second.UpdateLayout();
            Assert.Equal(new Thickness(8, 6, 0, 6), rail.WindowInsets);
            second.SetRenderScaling(4);
            second.UpdateLayout();
            Assert.Equal(new Thickness(8.25, 5.75, 0, 6.25), rail.WindowInsets);

            var token = MaterialTokens.Comp.NavigationRail.WindowInsets;
            host.Resources[token] = new Thickness(1, 2, 3, 4);
            rail.FlowDirection = FlowDirection.RightToLeft;
            Assert.Equal(new Thickness(1, 2, 3, 4), rail.WindowInsets);
            rail.WindowInsets = default;
            host.Resources.Remove(token);
            MaterialWindowInsets.SetSystemBarsOverride(second, Bars);
            Assert.Equal(default, rail.WindowInsets);
            rail.ClearValue(NavigationRail.WindowInsetsProperty);
            Assert.Equal(new Thickness(0, 7, 5, 11), rail.WindowInsets);
            MaterialWindowInsets.SetSystemBarsOverride(first, new(50));
            Assert.Equal(new Thickness(0, 7, 5, 11), rail.WindowInsets);
            MaterialWindowInsets.SetSystemBarsOverride(second, null);
            Assert.Equal(default, rail.WindowInsets);
        }
        finally { first.Close(); second.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 80)]
    [InlineData(true, 64)]
    public void InsetsDeflateTheOuterMinimumBeforeDefaultMinSize(bool compact, int tokenHeight)
    {
        using var clock = new MotionTestClockScope();
        ItemsControl bar = compact ? new ShortNavigationBar() : new NavigationBar();
        bar.MinHeight = 72;
        var parent = new Border { Child = bar };
        var window = DialogTests.Show(parent);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, Bars);
            void Expect(int total, int content)
            {
                window.UpdateLayout();
                Assert.Equal(total, bar.Bounds.Height);
                Assert.Equal(content, bar.ItemsPanelRoot!.Bounds.Height);
            }
            Expect(72, 61);
            bar.MinHeight = 97;
            Expect(97, 86);
            MaterialWindowInsets.SetConsumeInsets(parent, new(0, 0, 0, 8));
            Expect(97, 94);
            bar.MinHeight = 3;
            Expect(tokenHeight + 3, tokenHeight);
            bar.Height = 55;
            Expect(55, 52);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SuiteBodyAndNavigationReadTheSameBarsButConsumeDifferentSides()
    {
        using var clock = new MotionTestClockScope();
        var body = new Border();
        var page = new NavigationSuiteScaffold { Content = body,
            NavigationSuiteType = NavigationSuiteType.ShortNavigationBarCompact,
            NavigationItems = { new NavigationSuiteItem { Icon = new Border() } } };
        var window = DialogTests.Show(page);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, Bars);
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 0, 0, 75), body.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Equal(new Thickness(13, 0, 5, 11), page.GetVisualDescendants().OfType<ShortNavigationBar>().Single().WindowInsets);
            page.FlowDirection = FlowDirection.RightToLeft;
            page.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 0, 5, 0), body.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Equal(new Thickness(0, 7, 5, 11), page.GetVisualDescendants().OfType<NavigationRail>().Single().WindowInsets);
            MaterialWindowInsets.SetSystemBarsOverride(window, new(8, 7, 15, 19));
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 0, 15, 0), body.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
        }
        finally { window.Close(); }
    }
}
