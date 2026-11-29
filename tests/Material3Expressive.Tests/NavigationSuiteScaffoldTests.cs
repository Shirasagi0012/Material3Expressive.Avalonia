using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationSuiteScaffoldTests
{
    [AvaloniaFact]
    public void MovesTheActualPrimaryActionAndConsumesOnlyTheBodyInsets()
    {
        using var clock = new MotionTestClockScope();
        var body = new MaterialWindowInsetsPadding { Insets = new Thickness(20, 12, 30, 100) };
        var action = new Button { Content = "Compose" };
        var item = new NavigationSuiteItem { Label = "Inbox" };
        var page = new NavigationSuiteScaffold { Content = body, PrimaryActionContent = action,
            NavigationSuiteType = NavigationSuiteType.ShortNavigationBarCompact, NavigationItems = { item } };
        page.Resources[MaterialTokens.Comp.ShortNavigationBar.WindowInsets] = new Thickness(2, 3, 5, 7);
        page.Resources[MaterialTokens.Comp.NavigationRail.WindowInsets] = new Thickness(11, 9, 17, 13);
        var window = DialogTests.Show(page);
        try
        {
            var layout = page.GetVisualDescendants().OfType<NavigationSuiteScaffoldLayout>().Single();
            Assert.Same(page.State, layout.State);
            Assert.Null(action.FindAncestorOfType<NavigationSuite>());
            Assert.True(action.IsAttachedToVisualTree());
            Assert.IsType<ShortNavigationBarItem>(item.Child);
            Assert.Equal(new Thickness(20, 12, 30, 29), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.Resources[MaterialTokens.Comp.ShortNavigationBar.WindowInsets] = new Thickness(2, 3, 5, 12);
            window.UpdateLayout();
            Assert.Equal(new Thickness(20, 12, 30, 24), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.FlowDirection = FlowDirection.RightToLeft;
            page.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            window.UpdateLayout();
            Assert.NotNull(action.FindAncestorOfType<NavigationSuite>());
            Assert.IsType<NavigationRailItem>(item.Child);
            Assert.Equal(new Thickness(20, 12, 13, 100), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.State.SnapToAsync(NavigationSuiteScaffoldValue.Hidden).GetAwaiter().GetResult();
            window.UpdateLayout();
            Assert.Equal(body.Insets, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            var visible = new NavigationSuiteScaffoldState();
            page.State = visible;
            window.UpdateLayout();
            Assert.Same(visible, layout.State);
            Assert.Equal(new Thickness(20, 12, 13, 100), body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            page.NavigationSuiteType = NavigationSuiteType.None;
            window.UpdateLayout();
            Assert.False(action.IsAttachedToVisualTree());
            Assert.False(item.IsAttachedToVisualTree());
            page.NavigationSuiteType = null;
            window.UpdateLayout();
            Assert.Equal(NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(WindowSizeClass.Calculate(window)), layout.NavigationSuiteType);
        }
        finally { window.Close(); }
    }
}
