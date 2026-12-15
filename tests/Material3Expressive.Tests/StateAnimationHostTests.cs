using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class StateAnimationHostTests
{
    [AvaloniaTheory]
    [InlineData("rail")]
    [InlineData("drawer")]
    [InlineData("swipe")]
    public void ClosingTheFirstWindowDoesNotDisableTheRemainingConsumer(string component)
    {
        using var clock = new MotionTestClockScope();
        var rail = new WideNavigationRailState();
        var drawer = new DrawerState();
        var swipe = new SwipeToDismissBoxState();
        Control MakeView() => component switch
        {
            "rail" => new WideNavigationRail { State = rail },
            "drawer" => new ModalNavigationDrawer
            {
                State = drawer, Content = new Border(), DrawerContent = new ModalDrawerSheet { Width = 240 }
            },
            _ => new SwipeToDismissBox { State = swipe, Width = 240, Height = 48, Content = new Border() }
        };
        var first = DialogTests.Show(MakeView());
        var second = DialogTests.Show(MakeView());
        try
        {
            first.Close();
            var moving = component switch
            {
                "rail" => rail.ExpandAsync(),
                "drawer" => drawer.OpenAsync(),
                _ => swipe.DismissAsync(SwipeToDismissBoxValue.StartToEnd)
            };
            for (var i = 0; i < 90 && !moving.IsCompleted; i++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                second.UpdateLayout();
            }
            Assert.True(moving.IsCompletedSuccessfully);
            if (component == "rail") Assert.Equal(WideNavigationRailValue.Expanded, rail.CurrentValue);
            else if (component == "drawer") Assert.True(drawer.IsOpen);
            else Assert.Equal(SwipeToDismissBoxValue.StartToEnd, swipe.CurrentValue);
            Assert.Null(second.MotionRoot.Diagnostics.LastError);
        }
        finally { second.Close(); }
    }

    [AvaloniaFact]
    public void SameWindowOutlivesIndividualConsumersAndKeepsTheRunningClock()
    {
        using var clock = new MotionTestClockScope();
        var state = new DrawerState();
        ModalNavigationDrawer MakeDrawer() => new()
        {
            State = state, Content = new Border(), DrawerContent = new ModalDrawerSheet { Width = 240 }
        };
        var original = MakeDrawer();
        var panel = new Grid { Children = { original, MakeDrawer() } };
        var first = DialogTests.Show(panel);
        var second = DialogTests.Show(MakeDrawer());
        try
        {
            var opening = state.OpenAsync();
            for (var i = 0; i < 4; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.InRange(state.CurrentOffset, -239, -1);
            var before = state.CurrentOffset;
            panel.Children.Remove(original);
            Assert.Equal(before, state.CurrentOffset);
            Assert.False(opening.IsCompleted);
            second.Close();
            for (var i = 0; i < 90 && !opening.IsCompleted; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(opening.IsCompletedSuccessfully);
            Assert.True(state.IsOpen);
            Assert.Null(first.MotionRoot.Diagnostics.LastError);
        }
        finally { second.Close(); first.Close(); }
    }

    [AvaloniaFact]
    public void ConsumersRequiringOneWindowCanMoveAfterTheLastViewDetaches()
    {
        using var clock = new MotionTestClockScope();
        var a = new Border();
        var b = new Border();
        var c = new Border();
        var first = DialogTests.Show(new Grid { Children = { a, b } });
        var second = DialogTests.Show(c);
        try
        {
            var search = new SearchBarState();
            var pull = new PullToRefreshState();
            var suite = new NavigationSuiteScaffoldState();
            Check(search.Attach, search.Detach);
            Check(pull.Attach, pull.Detach);
            Check(suite.Attach, suite.Detach);

            void Check(Action<Control> attach, Action<Control> detach)
            {
                attach(a);
                attach(a);
                attach(b);
                Assert.Throws<InvalidOperationException>(() => attach(c));
                detach(c);
                detach(a);
                Assert.Throws<InvalidOperationException>(() => attach(c));
                detach(b);
                attach(c);
                detach(c);
            }
        }
        finally { second.Close(); first.Close(); }
    }

    [AvaloniaFact]
    public void RailMovesItsSavedTargetToTheRemainingWindowDuringAnAnimation()
    {
        using var clock = new MotionTestClockScope();
        var state = new WideNavigationRailState();
        var first = DialogTests.Show(new WideNavigationRail { State = state });
        var second = DialogTests.Show(new WideNavigationRail { State = state });
        try
        {
            var opening = state.ExpandAsync();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(state.IsAnimating);
            first.Close();
            Assert.Equal(WideNavigationRailValue.Expanded, state.TargetValue);
            Assert.Equal(state.TargetValue, state.CurrentValue);
            Assert.False(state.IsAnimating);
            Dispatcher.UIThread.RunJobs();
            Assert.True(opening.IsCompletedSuccessfully);
            var closing = state.CollapseAsync();
            for (var i = 0; i < 90 && !closing.IsCompleted; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(closing.IsCompletedSuccessfully);
            Assert.Equal(WideNavigationRailValue.Collapsed, state.CurrentValue);
            Assert.Null(second.MotionRoot.Diagnostics.LastError);
        }
        finally { first.Close(); second.Close(); }
    }
}
