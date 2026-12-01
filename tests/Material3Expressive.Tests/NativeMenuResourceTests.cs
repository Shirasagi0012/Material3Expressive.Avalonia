using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class NativeMenuResourceTests
{
    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("material")]
    [InlineData("context")]
    public void OpenMenuUpdatesOncePerChangeFromItsCurrentOwner(string kind)
    {
        using var clock = new MotionTestClockScope();
        var first = new Button { Content = "First owner" };
        var second = new Button { Content = "Second owner" };
        var firstScope = new StackPanel { Children = { first } };
        var secondScope = new StackPanel { Children = { second } };
        var row = new MenuItem { Header = "Action" };
        var flyout = kind == "material" ? new MaterialMenuFlyout() : new MenuFlyout();
        var context = new ContextMenu { Placement = PlacementMode.Bottom };
        if (kind == "context")
        {
            first.ContextMenu = second.ContextMenu = context;
            context.Items.Add(row);
        }
        else
        {
            first.Flyout = second.Flyout = flyout;
            flyout.Items.Add(row);
        }

        var window = DialogTests.Show(new StackPanel
        {
            Margin = new Thickness(24),
            Children = { firstScope, secondScope },
        });
        try
        {
            Open(first);
            var notifications = new List<ResourcesChangedEventArgs>();
            row.ResourcesChanged += (_, e) => notifications.Add(e);
            var chrome = Chrome();
            Assert.Equal(44, chrome.MinimumContainerHeight);

            firstScope.Resources[Comp.Menu.VerticalItemHeight] = 51d;
            Assert.Equal(51, chrome.MinimumContainerHeight);
            Assert.Single(notifications);
            first.Resources[Comp.Menu.VerticalItemHeight] = 56d;
            Assert.Equal(56, chrome.MinimumContainerHeight);
            Assert.Equal(2, notifications.Count);
            Assert.NotEqual(notifications[0], notifications[1]);
            second.Resources[Comp.Menu.VerticalItemHeight] = 58d;
            Assert.Equal(56, chrome.MinimumContainerHeight);
            Assert.Equal(2, notifications.Count);

            var firstPopup = Assert.IsType<Popup>(row.FindLogicalAncestorOfType<Popup>());
            Assert.Same(first, firstPopup.Parent);
            Close();
            notifications.Clear();
            first.Resources[Comp.Menu.VerticalItemHeight] = 57d;
            Assert.Empty(notifications);
            Open(second);
            Assert.Same(second, Assert.IsType<Popup>(row.FindLogicalAncestorOfType<Popup>()).Parent);
            chrome = Chrome();
            Assert.Equal(58, chrome.MinimumContainerHeight);
            notifications.Clear();
            firstScope.Resources[Comp.Menu.VerticalItemHeight] = 60d;
            Assert.Empty(notifications);
            second.Resources.Remove(Comp.Menu.VerticalItemHeight);
            Assert.Equal(44, chrome.MinimumContainerHeight);
            Assert.Single(notifications);
        }
        finally { window.Close(); }

        MenuItemChrome Chrome() => Assert.Single(row.GetVisualDescendants().OfType<MenuItemChrome>());

        void Open(Button owner)
        {
            if (kind == "context") context.Open(owner);
            else flyout.ShowAt(owner);
            Settle();
        }

        void Close()
        {
            if (kind == "context") context.Close();
            else flyout.Hide();
            Settle();
            Assert.Null(TopLevel.GetTopLevel(row));
        }

        void Settle()
        {
            for (var i = 0; i < 30; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                if (TopLevel.GetTopLevel(row) is PopupRoot root) root.UpdateLayout();
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
        }
    }
}
