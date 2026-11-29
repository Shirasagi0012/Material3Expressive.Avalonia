using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationSuiteTests
{
    [AvaloniaFact]
    public void MovesTheDestinationCollectionAndHeaderBetweenTheActualNavigationComponents()
    {
        using var clock = new MotionTestClockScope();
        var item = new NavigationSuiteItem { Icon = new Border { Width = 12, Height = 12 }, Label = "Inbox", IsSelected = true };
        var primary = new Button { Content = "New" };
        var nav = new NavigationSuite { PrimaryActionContent = primary, Items = { item } };
        var layout = new NavigationSuiteScaffoldLayout { NavigationSuite = nav };
        var window = DialogTests.Show(layout);
        try
        {
            foreach (var kind in Enum.GetValues<NavigationSuiteType>())
            {
                layout.NavigationSuiteType = kind;
                window.UpdateLayout();
                Assert.Equal(kind, nav.EffectiveNavigationSuiteType);
                if (kind == NavigationSuiteType.None)
                {
                    Assert.Null(nav.Child);
                    Assert.False(item.IsAttachedToVisualTree());
                    continue;
                }
                Assert.True(item.IsAttachedToVisualTree());
                Assert.True(item.IsSelected);
                Assert.IsType(kind switch
                {
                    NavigationSuiteType.NavigationRail => typeof(NavigationRail),
                    NavigationSuiteType.NavigationDrawer => typeof(PermanentDrawerSheet),
                    NavigationSuiteType.WideNavigationRailExpanded or NavigationSuiteType.WideNavigationRailCollapsed => typeof(WideNavigationRail),
                    _ => typeof(ShortNavigationBar)
                }, nav.Child);
                if (nav.Child is WideNavigationRail rail)
                    Assert.Equal(kind == NavigationSuiteType.WideNavigationRailExpanded, rail.State.TargetValue == WideNavigationRailValue.Expanded);
                Assert.Equal(nav.Child is not ShortNavigationBar, primary.IsAttachedToVisualTree());
            }
            nav.NavigationSuiteType = NavigationSuiteType.NavigationDrawer;
            window.UpdateLayout();
            Assert.IsType<NavigationDrawerItem>(item.Child);
            Assert.True(primary.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RestoresThemeAndRefreshesDataAndColorsWhileDetached()
    {
        using var clock = new MotionTestClockScope();
        var item = new NavigationSuiteItem { Label = "Inbox" };
        var nav = new NavigationSuite { NavigationSuiteType = NavigationSuiteType.NavigationRail, Items = { item } };
        var parent = new Border { Child = nav };
        var window = DialogTests.Show(parent);
        try
        {
            var rail = Assert.IsType<NavigationRail>(nav.Child);
            var themed = rail.Background;
            parent.Child = null;
            item.Label = "Archive";
            nav.Colors = new NavigationSuiteColors(NavigationRailContainerColor: Colors.Blue, NavigationRailContentColor: Colors.White);
            parent.Child = nav;
            window.UpdateLayout();
            Assert.Same(rail, nav.Child);
            Assert.Equal("Archive", Assert.IsType<NavigationRailItem>(item.Child).Label);
            Assert.Equal(Colors.Blue, Assert.IsAssignableFrom<ISolidColorBrush>(rail.Background).Color);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(rail.Foreground).Color);
            nav.Colors = null;
            Assert.Equal(themed, rail.Background);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void UpdatesBoundDataAndCreatesItemsInTheSelectedFamily()
    {
        using var clock = new MotionTestClockScope();
        var destinations = new AvaloniaList<string> { "Inbox" };
        var nav = new NavigationSuite { NavigationSuiteType = NavigationSuiteType.NavigationRail, ItemsSource = destinations,
            ItemTemplate = new FuncDataTemplate<string>((name, _) => new NavigationSuiteItem { Label = name }) };
        var window = DialogTests.Show(nav);
        try
        {
            Assert.Single(nav.GetVisualDescendants().OfType<NavigationRailItem>());
            destinations.Add("Archive");
            window.UpdateLayout();
            Assert.Equal(2, nav.GetVisualDescendants().OfType<NavigationRailItem>().Count());
            nav.NavigationSuiteType = NavigationSuiteType.WideNavigationRailExpanded;
            window.UpdateLayout();
            Assert.Equal(new[] { "Inbox", "Archive" }, nav.GetVisualDescendants().OfType<WideNavigationRailItem>().Select(i => i.Label));
        }
        finally { window.Close(); }
    }
}
