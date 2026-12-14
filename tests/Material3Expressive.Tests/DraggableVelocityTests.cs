using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Input;
using Xunit;

namespace Material3Expressive.Tests;

public class DraggableVelocityTests
{
    [Fact]
    public void RootMotionIsCompensatedOnceAndTheNextPressStartsANewHistory()
    {
        var tracker = new VelocityTracker();
        tracker.Begin(1000, 100, 500);
        tracker.Move(1016, 84, 504);
        tracker.Move(1032, 54, 522);
        // Screen positions 600, 588, 576.
        Assert.Equal(-750, tracker.Calculate(1036), 2);
        // Start again while all previous samples are still in the tracking window.
        tracker.Begin(1040, 200, -200);
        tracker.Move(1056, 176, -160);
        Assert.Equal(1000, tracker.Calculate(1096), 2);
        Assert.Equal(0, tracker.Calculate(1097));
    }

    [AvaloniaFact]
    public void ScrollFieldKeepsTheSelectionAfterStoppingJustPastSlop()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(7, 3);
        var field = new ScrollField { State = state, Width = 120, Height = 200 };
        var window = DialogTests.Show(field);
        DragToStop(window, clock, field, false, () => Assert.Equal(2f / state.PageSize, state.OffsetFraction));
        Assert.Equal(3, state.SelectedOption);
        Assert.Equal(0, state.OffsetFraction);
    }

    [AvaloniaFact]
    public void HorizontalCalendarKeepsTheMonthAfterStoppingJustPastSlop()
    {
        using var clock = new MotionTestClockScope();
        var month = new DateOnly(2024, 2, 1);
        var strip = new DateMonthStrip(month.AddMonths(-1), month.AddMonths(1), month,
            _ => new Border { Background = Brushes.Blue }, _ => { }, () => new());
        var window = DialogTests.Show(strip, height: 180, width: 240);
        DragToStop(window, clock, strip, true, () => Assert.Equal(2, strip.ScrollOffset));
        Assert.Equal(month, strip.FirstVisibleMonth);
        Assert.Equal(0, strip.ScrollOffset);
    }

    [AvaloniaFact]
    public void VerticalCalendarDoesNotFlingAfterStoppingJustPastSlop()
    {
        using var clock = new MotionTestClockScope();
        var month = new DateOnly(2024, 2, 1);
        var list = new DateRangeMonthList(month.AddMonths(-1), month.AddMonths(2), month,
            _ => new Border { Height = 240, Background = Brushes.Blue }, _ => { });
        var window = DialogTests.Show(list, height: 180, width: 240);
        DragToStop(window, clock, list, false, () => Assert.Equal(2, list.FirstVisibleOffset));
        Assert.Equal(month, list.FirstVisibleMonth);
        Assert.Equal(2, list.FirstVisibleOffset);
    }

    [AvaloniaFact]
    public void DividerSkipsFlingBeforeReturningToTheAnchor()
    {
        using var clock = new MotionTestClockScope();
        var handle = new PaneExpansionDragHandle();
        var deltas = new List<float>();
        var state = new PaneExpansionState([new PaneExpansionAnchor.Proportion(.5f)], 0,
            consumeDragDelta: delta => { deltas.Add(delta); return delta; });
        var window = DialogTests.Show(new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionDragHandle = handle,
            PaneExpansionState = state, Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 }
        });
        DragToStop(window, clock, handle, true, () => Assert.True(state.IsDragging));
        Assert.Equal(-2, Assert.Single(deltas));
    }

    [AvaloniaFact]
    public void FloatingToolbarStartsSnappingWithoutAnExtraDecayStep()
    {
        using var clock = new MotionTestClockScope();
        var behavior = FloatingToolbarDefaults.ExitAlwaysScrollBehavior(FloatingToolbarExitDirection.Top);
        var toolbar = new HorizontalFloatingToolbar
        {
            Content = new Border { Width = 48, Height = 48 }, ScrollBehavior = behavior,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top
        };
        var window = DialogTests.Show(new Grid { Children = { toolbar } });
        var minimum = 0f;
        behavior.State.PropertyChanged += (_, _) => minimum = Math.Min(minimum, behavior.State.Offset);
        DragToStop(window, clock, toolbar, false, () => Assert.Equal(-2, behavior.State.Offset));
        Assert.Equal(-2, minimum);
        Assert.Equal(0, behavior.State.Offset);
    }

    // The 15 DIP sample is below slop. Including it gives an LSQ2 release velocity of
    // zero, while fitting just 0 and 20 gives 625 DIP/s. Only 2 DIP reach the control.
    private static void DragToStop(Window window, MotionTestClockScope clock, Control target, bool horizontal, Action checkDrag)
    {
        clock.SendFrame(TimeSpan.Zero);
        using (window.CaptureRenderedFrame()) { }
        var origin = target.TranslatePoint(new Rect(target.Bounds.Size).Center, window)!.Value;
        using var touch = new TouchDevice();
        var platform = window.PlatformImpl!;
        var root = (IInputRoot)platform.GetType().GetProperty("InputRoot")!.GetValue(platform)!;
        void Send(ulong time, RawPointerEventType type, double distance)
        {
            var point = origin - (horizontal ? new Vector(distance, 0) : new Vector(0, distance));
            platform.Input!(new RawTouchEventArgs(touch, time, root, type, point, RawInputModifiers.None, 1));
            window.UpdateLayout();
        }
        Send(1000, RawPointerEventType.TouchBegin, 0);
        Send(1016, RawPointerEventType.TouchUpdate, 15);
        Send(1032, RawPointerEventType.TouchUpdate, 20);
        checkDrag();
        Send(1048, RawPointerEventType.TouchEnd, 20);
        for (var i = 0; i < 60; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
        }
    }
}
