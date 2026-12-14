using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.TestSupport;
using Xunit;

namespace Material3Expressive.Tests;

public class SharedDragLayoutTests
{
    [AvaloniaFact]
    public void ASecondDrawerDoesNotReinterpretClosedAsOpen()
    {
        using var clock = new MotionTestClockScope();
        var state = new DrawerState();
        ModalNavigationDrawer MakeView(double width) => new()
        {
            State = state, Content = new Border(), DrawerContent = new Border { Width = width }
        };
        var narrow = MakeView(120);
        var wide = MakeView(360);
        var first = DialogTests.Show(narrow);
        var second = DialogTests.Show(wide);
        try
        {
            Assert.True(state.IsClosed);
            Assert.Equal(-120, state.CurrentOffset);
            Assert.Equal(-120, X(narrow));
            Assert.Equal(-360, X(wide));
            state.BeginDrag();
            state.DragBy(30);
            first.UpdateLayout();
            second.UpdateLayout();
            Assert.Equal(-90, X(narrow));
            Assert.Equal(-270, X(wide));
            state.SnapToAsync(DrawerValue.Closed).GetAwaiter().GetResult();
            first.Close();
            second.UpdateLayout();
            Assert.True(state.IsClosed);
            Assert.Equal(-360, state.CurrentOffset);
            Assert.Equal(-360, X(wide));
        }
        finally { second.Close(); first.Close(); }

        static double X(ModalNavigationDrawer drawer) =>
            ((Control)drawer.DrawerContent!).TranslatePoint(default, drawer)!.Value.X;
    }

    [AvaloniaFact]
    public void SwipeProjectsProgressWithoutPublishingTwoSettlementsOrBorrowingTheWrongThreshold()
    {
        using var clock = new MotionTestClockScope();
        double thresholdWidth = 0;
        var state = new SwipeToDismissBoxState(SwipeToDismissBoxValue.Settled, w => { thresholdWidth = w; return 56; });
        var narrow = Row(state, 120);
        var wide = Row(state, 360);
        var first = DialogTests.Show(narrow);
        var second = DialogTests.Show(wide);
        var dismissed = 0;
        wide.Dismissed += (_, _) => dismissed++;
        try
        {
            state.BeginDrag();
            state.DragBy(30);
            first.UpdateLayout();
            second.UpdateLayout();
            Assert.Equal(30, state.CurrentOffset);
            Assert.Equal(30, X(narrow));
            Assert.Equal(90, X(wide));
            state.SnapToAsync(SwipeToDismissBoxValue.Settled).GetAwaiter().GetResult();
            first.Close();
            second.UpdateLayout();
            state.BeginDrag();
            state.DragBy(90);
            var release = state.EndDrag(1);
            Assert.Equal(360, thresholdWidth);
            for (var i = 0; i < 90 && !release.IsCompleted; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(release.IsCompletedSuccessfully);
            Assert.Equal(360, state.CurrentOffset);
            Assert.Equal(1, dismissed);
        }
        finally { second.Close(); first.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void GestureUsesTheTouchedRowsWidthAndAllowedDirections(bool allowPositive)
    {
        using var clock = new MotionTestClockScope();
        var state = new SwipeToDismissBoxState();
        var narrow = Row(state, 120);
        var wide = Row(state, 360);
        wide.EnableDismissFromStartToEnd = allowPositive;
        var rows = new StackPanel { Children = { narrow, wide } };
        var window = DialogTests.Show(rows);
        try
        {
            var (origin, mouse) = Press(window, wide);
            mouse.Send(116, "move", origin + new Vector(180, 0));
            window.UpdateLayout();
            Assert.Equal(allowPositive ? 179.875 : 0, state.CurrentOffset);
            Assert.Equal(allowPositive ? 180 : 0, X(wide));
            Assert.Equal(allowPositive ? 60 : 0, X(narrow));
            // The slop leaves 179.875 below half. Cross the midpoint even for zero release velocity.
            mouse.Send(132, "move", origin + new Vector(210, 0));
            Assert.Equal(allowPositive ? 209.875 : 0, state.CurrentOffset);
            mouse.Send(200, "up", origin + new Vector(210, 0));
            for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(allowPositive ? SwipeToDismissBoxValue.StartToEnd : SwipeToDismissBoxValue.Settled, state.SettledValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClockTransferCancelsAnIncompleteActionWithoutSettlingIt(bool drawer)
    {
        using var clock = new MotionTestClockScope();
        var swipe = new SwipeToDismissBoxState();
        var state = new DrawerState();
        Control Make(double width) => drawer
            ? new ModalNavigationDrawer { State = state, DrawerContent = new Border { Width = width } }
            : Row(swipe, width);
        var first = DialogTests.Show(Make(120));
        var second = DialogTests.Show(Make(360));
        var dismissed = 0;
        if (second.Content is SwipeToDismissBox box) box.Dismissed += (_, _) => dismissed++;
        try
        {
            var motion = drawer ? state.OpenAsync() : swipe.DismissAsync(SwipeToDismissBoxValue.StartToEnd);
            for (var i = 0; i < 5; ++i) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.False(motion.IsCompleted);
            first.Close();
            for (var i = 0; i < 40; ++i) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            second.UpdateLayout();
            Assert.True(motion.IsCompletedSuccessfully);
            Assert.Equal(0, dismissed);
            if (drawer)
            {
                Assert.True(state.IsClosed);
                Assert.Equal(-360, state.CurrentOffset);
            }
            else
            {
                Assert.Equal(SwipeToDismissBoxValue.Settled, swipe.SettledValue);
                Assert.Equal(0, swipe.CurrentOffset);
            }
            Assert.Null(second.MotionRoot.Diagnostics.LastError);
        }
        finally { second.Close(); first.Close(); }
    }

    [AvaloniaFact]
    public void ARealDragInTheRemainingWindowKeepsItsCapture()
    {
        using var clock = new MotionTestClockScope();
        var state = new SwipeToDismissBoxState();
        var first = DialogTests.Show(Row(state, 120));
        var wide = Row(state, 360);
        var second = DialogTests.Show(wide);
        try
        {
            var (origin, mouse) = Press(second, wide);
            mouse.Send(116, "move", origin + new Vector(90, 0));
            Assert.Equal(89.875, state.CurrentOffset);
            first.Close();
            mouse.Send(132, "move", origin + new Vector(210, 0));
            Assert.Equal(209.875, state.CurrentOffset);
            mouse.Send(200, "up", origin + new Vector(210, 0));
            for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(SwipeToDismissBoxValue.StartToEnd, state.SettledValue);
        }
        finally { second.Close(); first.Close(); }
    }

    [AvaloniaFact]
    public void RemovingOneOfTwoRowsInTheSameWindowKeepsTheActiveDismissal()
    {
        using var clock = new MotionTestClockScope();
        var state = new SwipeToDismissBoxState();
        var narrow = Row(state, 120);
        var wide = Row(state, 360);
        var rows = new StackPanel { Children = { narrow, wide } };
        var window = DialogTests.Show(rows);
        var dismissed = 0;
        wide.Dismissed += (_, _) => dismissed++;
        try
        {
            var motion = state.DismissAsync(SwipeToDismissBoxValue.EndToStart);
            for (var i = 0; i < 5; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var before = state.CurrentOffset;
            Assert.InRange(before, -119, -1);
            rows.Children.Remove(narrow);
            Assert.Equal(before * 3, state.CurrentOffset, 4);
            Assert.False(motion.IsCompleted);
            for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(motion.IsCompletedSuccessfully);
            Assert.Equal(SwipeToDismissBoxValue.EndToStart, state.SettledValue);
            Assert.Equal(-360, state.CurrentOffset);
            Assert.Equal(1, dismissed);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HandingOffToARowWithoutTheSettledAnchorResetsTheState()
    {
        using var clock = new MotionTestClockScope();
        var state = new SwipeToDismissBoxState(SwipeToDismissBoxValue.EndToStart);
        var narrow = Row(state, 120);
        var wide = Row(state, 360);
        wide.EnableDismissFromEndToStart = false;
        var rows = new StackPanel { Children = { narrow, wide } };
        var window = DialogTests.Show(rows);
        try
        {
            Assert.Equal(SwipeToDismissBoxValue.EndToStart, state.SettledValue);
            rows.Children.Remove(narrow);
            window.UpdateLayout();
            Assert.Equal(SwipeToDismissBoxValue.Settled, state.SettledValue);
            Assert.Equal(state.SettledValue, state.CurrentValue);
            Assert.Equal(state.SettledValue, state.TargetValue);
            Assert.Equal(0, state.CurrentOffset);
            Assert.Equal(0, X(wide));
        }
        finally { window.Close(); }
    }

    private static (Point Origin, HeadlessMouseInput Mouse) Press(Window window, SwipeToDismissBox row)
    {
        // Flush the whole scene, including any previously open windows, before using raw timestamps.
        using (window.CaptureRenderedFrame()) { }
        var origin = row.TranslatePoint(new Point(20, 20), window)!.Value;
        var hit = window.InputHitTest(origin) as Visual;
        Assert.True(hit == row || (hit is not null && row.IsVisualAncestorOf(hit)), $"Hit {hit} at {origin}, row {row.Bounds}");
        var mouse = new HeadlessMouseInput(window);
        mouse.Send(80, "move", origin);
        mouse.Send(100, "down", origin);
        return (origin, mouse);
    }

    private static SwipeToDismissBox Row(SwipeToDismissBoxState state, double width) => new()
    {
        State = state, Width = width, Height = 48, Content = new Border { Background = Brushes.White }
    };

    private static double X(SwipeToDismissBox box) =>
        ((Control)box.Content!).TranslatePoint(default, box)!.Value.X;
}
