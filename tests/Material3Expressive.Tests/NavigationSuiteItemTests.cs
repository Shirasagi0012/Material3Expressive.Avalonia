using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationSuiteItemTests
{
    [AvaloniaTheory]
    [InlineData(ShortNavigationBarArrangement.EqualWeight)]
    [InlineData(ShortNavigationBarArrangement.Centered)]
    public void TallBarMeasuresAndAllocatesTheWrappedItemWithOneTopInset(ShortNavigationBarArrangement arrangement)
    {
        using var clock = new MotionTestClockScope();
        var label = new Border { Width = 16, Height = 16 };
        var destination = new NavigationSuiteItem { Icon = new Border { Width = 24, Height = 24 }, Label = label };
        var suite = new NavigationSuite { NavigationSuiteType = NavigationSuiteType.NavigationBar, Items = { destination } };
        var window = DialogTests.Show(new StackPanel { Children = { suite } });
        try
        {
            var bar = Assert.IsType<ShortNavigationBar>(suite.Child);
            bar.Arrangement = arrangement;
            window.UpdateLayout();
            var item = Assert.IsType<ShortNavigationBarItem>(destination.Child);
            Assert.Equal(80, bar.Bounds.Height);
            Assert.Equal(8, item.Bounds.Y);
            Assert.Equal(72, item.Bounds.Height);

            label.Height = 48;
            window.UpdateLayout();
            Assert.Equal(104, bar.Bounds.Height);
            Assert.Equal(96, item.Bounds.Height);

            suite.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarCompact;
            window.UpdateLayout();
            var compact = Assert.IsType<ShortNavigationBarItem>(destination.Child);
            Assert.Equal(0, compact.Bounds.Y);
            Assert.Equal(96, compact.Bounds.Height);
            Assert.Equal(96, Assert.IsType<ShortNavigationBar>(suite.Child).Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OvershootingIndicatorCentersOnceInTheAllocatedItem(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var item = new NavigationSuiteItem
        {
            Icon = new Border { Width = 24, Height = 24 },
            Label = new Border { Width = 32, Height = 16 },
            NavigationSuiteType = NavigationSuiteType.NavigationBar,
            Width = 180,
            VerticalAlignment = VerticalAlignment.Top,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        var window = DialogTests.Show(item);
        try
        {
            window.SetRenderScaling(4);
            var layout = item.GetVisualDescendants().OfType<ShortNavigationBarItemLayout>().Single();
            // Core placeLabelAndTopIcon at 256ms of navigation-suite-item.navigationbar.fixed.
            layout.SelectionProgress = 225f / 224;
            window.UpdateLayout();
            var indicator = layout.Children[0];
            Assert.Equal(180, layout.Bounds.Width);
            Assert.Equal(56.25, indicator.Bounds.Width);
            Assert.Equal(61.75, indicator.Bounds.X); // (720 - 225) / 2 = 247px before placeRelative
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReusesSameFamilyAndMovesControlSlotsAcrossBadgeAndDrawer()
    {
        using var clock = new MotionTestClockScope();
        var icon = new Border { Width = 20, Height = 20 };
        var label = new TextBlock { Text = "Home" };
        var badge = new Border { Width = 8, Height = 8 };
        var item = new NavigationSuiteItem { Icon = icon, Label = label, IsSelected = true };
        var suite = new NavigationSuiteScaffoldLayout { NavigationSuite = item };
        var window = DialogTests.Show(suite);
        try
        {
            var shortItem = Assert.IsType<ShortNavigationBarItem>(item.Child);
            Assert.Same(icon, shortItem.Icon);
            suite.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarMedium;
            window.UpdateLayout();
            Assert.Same(shortItem, item.Child);
            Assert.Equal(NavigationItemIconPosition.Start, shortItem.IconPosition);
            item.Badge = badge;
            window.UpdateLayout();
            Assert.Same(icon, Assert.IsType<BadgedBox>(shortItem.Icon).Content);
            Assert.True(badge.IsAttachedToVisualTree());
            suite.NavigationSuiteType = NavigationSuiteType.NavigationDrawer;
            window.UpdateLayout();
            var drawer = Assert.IsType<NavigationDrawerItem>(item.Child);
            Assert.Same(icon, drawer.Icon);
            Assert.Same(badge, drawer.Badge);
            Assert.Same(label, drawer.Content);
            item.ItemEnabled = false;
            Assert.True(drawer.IsEffectivelyEnabled);
            var clicks = 0;
            item.Click += (_, _) => clicks++;
            drawer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, clicks);
            Assert.True(item.IsSelected);
            suite.NavigationSuiteType = NavigationSuiteType.WideNavigationRailExpanded;
            window.UpdateLayout();
            var wide = Assert.IsType<WideNavigationRailItem>(item.Child);
            Assert.True(wide.RailExpanded);
            Assert.False(wide.IsEnabled);
            Assert.Same(label, wide.Label);
            item.Badge = null;
            window.UpdateLayout();
            Assert.Same(icon, wide.Icon);
            suite.NavigationSuiteType = NavigationSuiteType.None;
            window.UpdateLayout();
            Assert.Null(item.Child);
            Assert.False(icon.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitKindOverridesLayoutAndProjectsSelectedColorsAndInteractionSource()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var colors = new NavigationItemColors(Colors.Aqua, Colors.Red, Colors.Blue, Colors.Green,
            Colors.Gray, Colors.Black, Colors.Pink, Colors.Orange);
        var item = new NavigationSuiteItem { NavigationSuiteType = NavigationSuiteType.NavigationRail, Colors = colors,
            Label = "Home", Icon = "H", InteractionSource = source };
        var suite = new NavigationSuiteScaffoldLayout { NavigationSuite = item };
        var window = DialogTests.Show(suite);
        try
        {
            var rail = Assert.IsType<NavigationRailItem>(item.Child);
            Assert.Equal(Colors.Red, rail.SelectedTextColor);
            Assert.Same(source, rail.InteractionSource);
            item.NavigationSuiteType = NavigationSuiteType.NavigationDrawer;
            window.UpdateLayout();
            var drawer = Assert.IsType<NavigationDrawerItem>(item.Child);
            Assert.Equal(Colors.Blue, drawer.SelectedTextColor);
            Assert.Equal(Colors.Green, drawer.SelectedContainerColor);
            item.NavigationSuiteType = NavigationSuiteType.NavigationBar;
            window.UpdateLayout();
            var legacy = Assert.IsType<ShortNavigationBarItem>(item.Child);
            Assert.Equal(8, legacy.Margin.Top);
            item.Colors = null;
            window.UpdateLayout();
            Assert.NotEqual(Colors.Green, legacy.IndicatorColor);
            item.NavigationSuiteType = null;
            window.UpdateLayout();
            Assert.Equal(0, Assert.IsType<ShortNavigationBarItem>(item.Child).Margin.Top);
        }
        finally { window.Close(); }
    }
}
