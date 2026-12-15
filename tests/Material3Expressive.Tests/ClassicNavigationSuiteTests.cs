using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class ClassicNavigationSuiteTests
{
    [AvaloniaFact]
    public void NavigationColorDefaultsResolveBeforeTheScaffoldContentColor()
    {
        using var clock = new MotionTestClockScope();
        var body = new Border();
        var page = new NavigationSuiteScaffold
        {
            NavigationSuiteType = NavigationSuiteType.NavigationBar, Variant = NavigationSuiteVariant.Classic,
            Foreground = Brushes.Blue, NavigationColors = new(NavigationBarContainerColor: Colors.Beige),
            Content = body
        };
        var parent = new Border { Child = page };
        TextElement.SetForeground(parent, Brushes.Teal);
        var window = DialogTests.Show(parent);
        try
        {
            var bar = page.GetVisualDescendants().OfType<NavigationBar>().Single();
            Assert.Equal(Brushes.Teal, bar.Foreground);
            Assert.Equal(Brushes.Blue, TextElement.GetForeground(body));
            TextElement.SetForeground(parent, Brushes.Gold);
            Assert.Equal(Brushes.Gold, bar.Foreground);
            page.NavigationColors = page.NavigationColors with { NavigationBarContentColor = Colors.Red };
            Assert.Equal(Colors.Red, Assert.IsAssignableFrom<ISolidColorBrush>(bar.Foreground).Color);
            page.NavigationColors = new(NavigationBarContainerColor: Colors.Beige);
            Assert.Equal(Brushes.Gold, bar.Foreground);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SwitchingVariantsAtTheSameTypeRebindsRealControlsAndTheirSharedSource()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var icon = new Border();
        var badge = new Border();
        var label = new TextBlock { Text = "Inbox" };
        var palette = new NavigationItemColors(Colors.Red, Colors.Green, Colors.Blue, Colors.Pink,
            Colors.Plum, Colors.Brown, Colors.Navy, Colors.Olive);
        var item = new NavigationSuiteItem { Icon = icon, Label = label, Badge = badge, IsSelected = true,
            AlwaysShowLabel = false, InteractionSource = source, ClassicColors = new(palette, palette,
                new(SelectedContainerColor: Colors.Orange, UnselectedContainerColor: Colors.Beige, SelectedBadgeColor: Colors.Gold)) };
        var action = new Button();
        var suite = new NavigationSuite { Items = { item }, PrimaryActionContent = action,
            Variant = NavigationSuiteVariant.Classic, NavigationSuiteType = NavigationSuiteType.NavigationBar };
        var window = DialogTests.Show(suite);
        try
        {
            var bar = Assert.IsType<NavigationBarItem>(item.Child);
            Assert.IsType<NavigationBar>(suite.Child);
            Assert.False(bar.AlwaysShowLabel);
            Assert.Same(source, bar.InteractionSource);
            Assert.Same(icon, Assert.IsType<BadgedBox>(bar.Icon).Content);
            Assert.Equal(Colors.Pink, bar.IndicatorColor);
            item.AlwaysShowLabel = true;
            Assert.True(bar.AlwaysShowLabel);
            item.AlwaysShowLabel = false;
            suite.Variant = NavigationSuiteVariant.Expressive;
            window.UpdateLayout();
            Assert.IsType<ShortNavigationBar>(suite.Child);
            Assert.IsType<ShortNavigationBarItem>(item.Child);
            suite.Variant = NavigationSuiteVariant.Classic;
            suite.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            window.UpdateLayout();
            Assert.Null(Assert.IsType<NavigationRail>(suite.Child).Header);
            Assert.False(Assert.IsType<NavigationRailItem>(item.Child).AlwaysShowLabel);
            Assert.False(action.IsAttachedToVisualTree());
            item.ItemEnabled = false;
            suite.NavigationSuiteType = NavigationSuiteType.NavigationDrawer;
            window.UpdateLayout();
            var drawer = Assert.IsType<NavigationDrawerItem>(item.Child);
            Assert.True(drawer.IsEnabled);
            Assert.True(drawer.IsSelected);
            Assert.Same(source, drawer.InteractionSource);
            Assert.Same(label, drawer.Content);
            Assert.Same(badge, drawer.Badge);
            Assert.Equal(Colors.Gold, drawer.SelectedBadgeColor);
            Assert.Equal(Colors.Beige, drawer.UnselectedContainerColor);
            item.ClassicColors = null;
            Assert.NotEqual(Colors.Beige, drawer.UnselectedContainerColor);
            suite.NavigationSuiteType = NavigationSuiteType.WideNavigationRailExpanded;
            window.UpdateLayout();
            Assert.True(Assert.IsType<WideNavigationRailItem>(item.Child).RailExpanded);
            Assert.False(action.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClassicScaffoldUsesTraditionalBreakpointsAndConsumesOnlyTheNativeInset()
    {
        using var clock = new MotionTestClockScope();
        var body = new MaterialWindowInsetsPadding { Insets = new Thickness(22, 15, 23, 100) };
        var action = new Button();
        var page = new NavigationSuiteScaffold { Variant = NavigationSuiteVariant.Classic, PrimaryActionContent = action,
            Content = body, NavigationItems = { new NavigationSuiteItem { Label = "Home" } } };
        page.Resources[MaterialTokens.Comp.NavigationBar.WindowInsets] = new Thickness(2, 3, 5, 7);
        page.Resources[MaterialTokens.Comp.NavigationRail.WindowInsets] = new Thickness(8, 4, 9, 2);
        var window = DialogTests.Show(page);
        try
        {
            var suite = page.GetVisualDescendants().OfType<NavigationSuite>().Single();
            Assert.Equal(NavigationSuiteScaffoldDefaults.CalculateFromAdaptiveInfo(WindowSizeClass.Calculate(window)), suite.EffectiveNavigationSuiteType);
            page.NavigationSuiteType = NavigationSuiteType.NavigationBar;
            window.UpdateLayout();
            Assert.Equal(new Thickness(22, 15, 23, 93), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.FlowDirection = FlowDirection.RightToLeft;
            page.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            window.UpdateLayout();
            Assert.Equal(new Thickness(22, 15, 14, 100), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarMedium;
            window.UpdateLayout();
            Assert.Equal(body.Insets, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            Assert.False(action.IsAttachedToVisualTree());
            page.Variant = NavigationSuiteVariant.Expressive;
            window.UpdateLayout();
            Assert.True(action.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }
}
