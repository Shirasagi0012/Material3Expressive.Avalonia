using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationSuiteLayoutTests
{
    [Theory]
    [InlineData(400, 300, true, NavigationSuiteType.ShortNavigationBarCompact, NavigationSuiteType.NavigationBar)]
    [InlineData(610, 300, false, NavigationSuiteType.ShortNavigationBarMedium, NavigationSuiteType.NavigationBar)]
    [InlineData(900, 1000, true, NavigationSuiteType.ShortNavigationBarMedium, NavigationSuiteType.NavigationBar)]
    [InlineData(900, 500, false, NavigationSuiteType.WideNavigationRailCollapsed, NavigationSuiteType.NavigationRail)]
    public void ChoosesExpressiveAndTraditionalNavigation(double width, double height, bool tabletop, NavigationSuiteType expressive, NavigationSuiteType traditional)
    {
        var size = WindowSizeClass.CalculateFromSize(new(width, height));
        Assert.Equal(expressive, NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(size, tabletop));
        Assert.Equal(traditional, NavigationSuiteScaffoldDefaults.CalculateFromAdaptiveInfo(size, tabletop));
    }

    [AvaloniaFact]
    public void SwitchesAxesAndRetainsPrimaryContentWhileUnplaced()
    {
        var nav = new Border { Width = 55, Height = 40 };
        var primary = new Button { Width = 24, Height = 18 };
        var body = new Border();
        var suite = new NavigationSuiteScaffoldLayout { Width = 300, Height = 200, NavigationSuite = nav,
            PrimaryActionContent = primary, Content = body, PrimaryActionContentHorizontalAlignment = HorizontalAlignment.Center };
        using var clock = new MotionTestClockScope();
        var window = DialogTests.Show(suite);
        try
        {
            Assert.Equal(new Size(300, 160), body.Bounds.Size);
            Assert.Equal(new Point(138, 126), primary.TranslatePoint(default, suite));
            suite.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            window.UpdateLayout();
            Assert.Equal(new Size(245, 200), body.Bounds.Size);
            Assert.Equal(new Point(55, 0), body.TranslatePoint(default, suite));
            Assert.False(primary.IsEffectivelyVisible);
            Assert.Same(suite, primary.Parent);
            suite.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarMedium;
            window.UpdateLayout();
            Assert.True(primary.IsEffectivelyVisible);
            Assert.Equal(new Point(138, 126), primary.TranslatePoint(default, suite));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SnapPublishesStateBeforeLayoutStartsItsOwnFrameSequence()
    {
        using var clock = new MotionTestClockScope();
        var state = new NavigationSuiteScaffoldState();
        var body = new Border();
        var suite = new NavigationSuiteScaffoldLayout
        {
            Width = 241, Height = 167, Content = body, State = state,
            NavigationSuite = new Border { Width = 53.25, Height = 167 },
            NavigationSuiteType = NavigationSuiteType.WideNavigationRailExpanded,
            FlowDirection = Avalonia.Media.FlowDirection.RightToLeft
        };
        var window = DialogTests.Show(suite);
        window.SetRenderScaling(4);
        void At(int millis)
        {
            clock.SendFrame(TimeSpan.FromMilliseconds(millis));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
        try
        {
            At(0);
            Assert.True(state.SnapToAsync(NavigationSuiteScaffoldValue.Hidden).IsCompletedSuccessfully);
            Assert.Equal(NavigationSuiteScaffoldValue.Hidden, state.CurrentValue);
            Assert.False(state.IsAnimating);
            At(16);
            At(32);
            Assert.Equal(187.75, body.Bounds.Width);
            At(48);
            // Core navigation-suite-layout.rail.rtl, 32ms after the snap frame.
            Assert.Equal(191.5, body.Bounds.Width);
            At(96);
            Assert.Equal(216.5, body.Bounds.Width);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SavesTargetWhileHidingAndAnimatesLayoutFromCurrentValue()
    {
        using var clock = new MotionTestClockScope();
        var state = new NavigationSuiteScaffoldState();
        var body = new Border();
        var suite = new NavigationSuiteScaffoldLayout { Width = 300, Height = 200, Content = body,
            State = state, NavigationSuite = new Border { Height = 40, Width = 300 } };
        var window = DialogTests.Show(suite);
        void Advance(int count)
        {
            for (var i = 0; i < count; i++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }
        try
        {
            var hide = state.HideAsync();
            Advance(4);
            Assert.Equal(NavigationSuiteScaffoldValue.Hidden, state.Save());
            Assert.True(state.IsAnimating);
            Assert.InRange(body.Bounds.Height, 160, 200);
            Advance(50);
            Assert.True(hide.IsCompletedSuccessfully);
            Assert.Equal(200, body.Bounds.Height);
            var show = state.ShowAsync();
            Advance(4);
            Assert.Equal(NavigationSuiteScaffoldValue.Hidden, state.CurrentValue);
            Assert.Equal(NavigationSuiteScaffoldValue.Visible, state.Save());
            Assert.Equal(200, body.Bounds.Height);
            Advance(60);
            Assert.True(show.IsCompletedSuccessfully);
            Assert.Equal(160, body.Bounds.Height);
            suite.State = new NavigationSuiteScaffoldState(NavigationSuiteScaffoldValue.Hidden);
            Advance(40);
            Assert.Equal(200, body.Bounds.Height);
            Assert.Throws<InvalidOperationException>(() => { _ = state.HideAsync(); });
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }
}
