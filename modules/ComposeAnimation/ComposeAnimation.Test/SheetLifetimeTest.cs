using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Scene = ComposeAnimation.Test.SheetTest.Scene;

namespace ComposeAnimation.Test;

public class SheetLifetimeTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RebindingDuringCompactRestorationKeepsOnlyTheLatestConnection(bool settled) => OnUi(() =>
    {
        using var s = new Scene();
        s.Click(s.Row);
        s.Step(16);
        s.Step(94);
        if (settled)
        {
            s.Settle(true);
        }

        var changed = false;
        AvaloniaProperty release = settled ? InputElement.IsEnabledProperty : Visual.OpacityProperty;
        s.Bar.PropertyChanged += (_, args) =>
        {
            if (args.Property != release || changed)
            {
                return;
            }
            changed = true;
            if (settled)
            {
                Sheet.SetFrom(s.Full, s.Other);
            }
            else
            {
                s.Model.Open = false;
            }
        };
        Sheet.SetBackdrop(s.Full, null);
        s.Flush();
        Assert.True(changed);
        Assert.Equal(settled, s.Full.IsVisible);
        Assert.Equal(!settled, s.Other.IsEnabled);
        Assert.Equal(1, s.Bar.Opacity);
        Assert.True(s.Bar.IsEnabled);
        Assert.Equal(0, s.Clock.PendingFrameCount);

        s.Full.ClearValue(Sheet.IsOpenProperty);
        s.Flush();
        Assert.True(s.Full.IsVisible);
        Assert.True(s.Other.IsEnabled);
        Assert.True(s.Other.IsHitTestVisible);
        Assert.Equal(1, s.Other.Opacity);
        s.Window.MouseDown(new Point(156, 220), MouseButton.Left);
        s.Window.MouseMove(new Point(156, 440));
        s.Flush();
        Assert.Null(s.Full.RenderTransform);
        s.Window.MouseUp(new Point(156, 440), MouseButton.Left);
        s.Flush();
        Assert.Null(Sheet.GetIsOpen(s.Full));
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Empty(s.Errors);
    });

    [Fact]
    public Task DisconnectingTheReplacementDuringInitialHidePreservesClosedVisibility() => OnUi(() =>
    {
        using var s = new Scene();
        s.Model.Open = true;
        s.Settle(true);
        s.Other.PropertyChanged += (_, args) =>
        {
            if (args.Property == InputElement.IsEnabledProperty && !s.Other.IsEnabled)
            {
                s.Host.Children.Remove(s.Other);
                s.Model.Open = false;
            }
        };
        Sheet.SetFrom(s.Full, s.Other);
        s.Flush();
        Assert.False(s.Model.Open);
        Assert.False(s.Full.IsVisible);
        Assert.True(s.Other.IsEnabled);
        Assert.True(s.Bar.IsEnabled);
        Assert.True(s.Backdrop.IsEnabled);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        s.Model.Open = true;
        Assert.True(s.Full.IsVisible);
        Assert.Empty(s.Errors);
    });

    [Fact]
    public Task RemovingAPeerEndsTheRunAndRemountingUsesTheCurrentDestination() => OnUi(() =>
    {
        using var s = new Scene();
        s.Click(s.Row);
        s.Step(16);
        s.Step(83);
        s.Host.Children.Remove(s.Bar);
        s.Flush();
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Equal(1, s.Bar.Opacity);
        Assert.Equal(0, s.Position(s.Full).Top);
        Assert.True(s.Full.ClipToBounds);
        Assert.Null(s.Art.RenderTransform);
        s.Host.Children.Insert(1, s.Bar);
        s.Flush();
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.False(s.Bar.IsEnabled);
        s.Model.Open = false;
        s.Settle(false);
    });

    [Fact]
    public Task ReplacedPartCancelsMotionAndLeavesNoContributionOnTheRetiredControl() => OnUi(() =>
    {
        using var s = new Scene();
        s.Click(s.Row);
        s.Step(16);
        s.Step(94);
        s.Full.Children.Remove(s.Art);
        s.Flush();
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Null(s.Art.RenderTransform);
        Assert.Equal(0, s.Position(s.Full).Top);
        Assert.True(s.Full.ClipToBounds);
    });

    [Fact]
    public Task IndependentWindowsDoNotTransferAnOriginOrShareAClock() => OnUi(() =>
    {
        using var a = new Scene();
        using var b = new Scene();
        a.Click(a.Row);
        Sheet.OpenFrom(b.Full, a.Row);
        b.Flush();
        Assert.Equal(b.Position(b.SmallArt), b.Position(b.Art));
        a.Step(16);
        a.Step(100);
        Assert.NotEqual(a.Position(a.Art), b.Position(b.Art));
        var before = a.Position(a.Art);
        b.Window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, b.Clock.PendingFrameCount);
        Assert.Equal(before, a.Position(a.Art));
        a.Settle(true);
    });

    [Fact]
    public Task TouchCancellationWhenTheWholePageLeavesDoesNotAttemptToAnimate() => OnUi(() =>
    {
        using var s = new Scene();
        using var finger = s.Window.TouchBegin(new Point(145, 571));
        s.Window.TouchMove(finger, new Point(145, 318));
        s.Flush();
        Assert.True(s.Full.IsVisible);
        s.Window.Content = null;
        s.Flush();
        Assert.Empty(s.Errors);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Null(s.Art.RenderTransform);
        Assert.True(s.Full.ClipToBounds);
        Assert.True(s.Bar.IsHitTestVisible);
        s.Window.Content = s.Host;
        s.Flush();
        Assert.False(s.Full.IsVisible);
        s.Click(s.OpenButton);
        s.Settle(true);
    });

    [Fact]
    public Task RemovingThePageInsideTwoWayWritebackDoesNotLeaveAPendingRun() => OnUi(() =>
    {
        using var s = new Scene();
        s.Model.PropertyChanged += (_, args) =>
        {
            if (args.Property == SheetBindingModel.OpenProperty && s.Model.Open)
            {
                s.Window.Content = null;
            }
        };
        var start = new Point(145, 571);
        s.Window.MouseDown(start, MouseButton.Left);
        s.Window.MouseMove(start.WithY(94));
        s.Window.MouseUp(start.WithY(94), MouseButton.Left);
        s.Flush();
        Assert.Null(s.Window.Content);
        Assert.True(s.Model.Open);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Null(s.Full.RenderTransform);
        Assert.True(s.Full.ClipToBounds);
        Assert.Empty(s.Errors);
    });

    [Theory]
    [InlineData("start")]
    [InlineData("first-layout")]
    [InlineData("finish")]
    public Task RemovingSheetInsideAPropertyNotificationReleasesEveryContribution(string phase) => OnUi(() =>
    {
        using var s = new Scene();
        var removed = false;
        void Remove()
        {
            if (!removed)
            {
                removed = true;
                s.Host.Children.Remove(s.Full);
            }
        }
        s.Full.PropertyChanged += (_, e) =>
        {
            if (phase == "start" && e.Property == Visual.RenderTransformProperty)
            {
                Remove();
            }
        };
        s.Art.PropertyChanged += (_, e) =>
        {
            if (phase == "first-layout" && e.Property == Visual.RenderTransformProperty)
            {
                Remove();
            }
        };
        s.Bar.PropertyChanged += (_, e) =>
        {
            if (phase == "finish" && e.Property == InputElement.IsEnabledProperty)
            {
                Remove();
            }
        };
        s.Model.Open = true;
        s.Flush();
        s.Step(16);
        s.Step(1500);
        Assert.True(removed);
        Assert.Empty(s.Errors);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.True(s.Bar.IsEnabled);
        Assert.True(s.Bar.IsHitTestVisible);
        Assert.Equal(1, s.Bar.Opacity);
        Assert.True(s.Backdrop.IsEnabled);
        Assert.Equal(1, s.Backdrop.Opacity);
        Assert.Equal(1, s.Full.Opacity);
        Assert.True(s.Full.ClipToBounds);
        Assert.Null(s.Full.RenderTransform);
        Assert.Null(s.Art.RenderTransform);
    });

    [Fact]
    public Task RedirectFromPreparationCannotBeOverwrittenByTheOriginalCommand() => OnUi(() =>
    {
        using var s = new Scene();
        var redirected = false;
        s.Full.PropertyChanged += (_, change) =>
        {
            if (!redirected && change.Property == Visual.OpacityProperty)
            {
                redirected = true;
                s.Model.Open = false;
            }
        };
        s.Click(s.Row);
        Assert.True(redirected);
        s.Settle(false);
        Assert.Equal(1, s.Row.Opacity);
    });

    [Fact]
    public Task ClosingDuringAnActiveDragReleasesCaptureAndReturnsToTheRequestedState() => OnUi(() =>
    {
        using var s = new Scene();
        s.Model.Open = true;
        s.Settle(true);
        using var touch = s.Window.TouchBegin(new Point(145, 112));
        s.Window.TouchMove(touch, new Point(145, 312));
        s.Flush();
        Assert.Equal(200, s.Position(s.Full).Y, 6);
        s.Model.Open = false;
        s.Settle(false);
        s.Window.TouchEnd(touch, new Point(145, 112));
        s.Flush();
        Assert.False(s.Model.Open);
        Assert.Equal(0, s.Clock.PendingFrameCount);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LosingCaptureCanDisposeTheNavigatingSession(bool detach) => OnUi(() =>
    {
        using var s = new Scene();
        using var finger = s.Window.TouchBegin(new Point(152, 551));
        s.Window.TouchMove(finger, new Point(152, 326));
        s.Flush();
        Assert.Equal(275, s.Position(s.Full).Y, 6);
        var retired = false;
        s.Host.PointerCaptureLost += (_, _) =>
        {
            retired = true;
            if (detach)
            {
                s.Host.Children.Remove(s.Full);
            }
            else
            {
                s.Full.ClearValue(Sheet.IsOpenProperty);
            }
        };
        s.Model.Open = true;
        s.Flush();
        Assert.True(retired);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        Assert.Null(s.Full.RenderTransform);
        Assert.True(s.Full.ClipToBounds);
        Assert.Equal(1, s.Bar.Opacity);
        Assert.True(s.Bar.IsHitTestVisible);
    });

    [Fact]
    public Task ClearingSheetAndReplacingThePartDuringLayoutRestoresNativeValues() => OnUi(() =>
    {
        using var s = new Scene();
        var retired = false;
        s.Art.PropertyChanged += (_, e) =>
        {
            if (retired || e.Property != Visual.RenderTransformProperty)
            {
                return;
            }
            retired = true;
            s.Full.ClearValue(Sheet.IsOpenProperty);
            s.Full.Children.Clear();
            s.Full.Children.Add(new Border());
        };
        s.Model.Open = true;
        s.Flush();
        Assert.True(retired);
        Assert.True(s.Full.IsVisible);
        Assert.Null(s.Art.RenderTransform);
        Assert.Equal(1, s.Bar.Opacity);
        Assert.Equal(0, s.Clock.PendingFrameCount);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ExplicitOpenCanBeReversedWhenTheDestinationBecomesVisible(bool bound) => OnUi(() =>
    {
        using var s = new Scene();
        if (!bound)
        {
            Sheet.SetIsOpen(s.Full, false);
        }
        var reversed = false;
        s.Full.PropertyChanged += (_, change) =>
        {
            if (change.Property == Visual.IsVisibleProperty && s.Full.IsVisible && !reversed)
            {
                reversed = true;
                if (bound)
                {
                    s.Full.SetCurrentValue(Sheet.IsOpenProperty, false);
                }
                else
                {
                    Sheet.SetIsOpen(s.Full, false);
                }
            }
        };
        Sheet.OpenFrom(s.Full, bound ? s.RowArt : s.SmallArt);
        Assert.True(reversed);
        Assert.False(Sheet.GetIsOpen(s.Full));
        s.Settle(false);
    });

    [Fact]
    public Task CompactControlCanBeTheMatchedElement() => OnUi(() =>
    {
        using var s = new Scene();
        Sheet.SetPart(s.SmallArt, null);
        Sheet.SetPart(s.Bar, "art");
        var compact = s.Position(s.Bar);
        s.Model.Open = true;
        s.Flush();
        var start = s.Position(s.Art);
        Assert.Equal(compact.TopLeft, start.TopLeft);
        Assert.Equal(compact.Height, start.Height);
        s.Step(16);
        s.Step(112);
        Assert.InRange(s.Position(s.Art).Height, compact.Height + 1, 159);
        s.Settle(true);
    });

    [Fact]
    public Task ExternalRetargetsAndDisabledMotionUseTheSameCommittedState() => OnUi(() =>
    {
        using var s = new Scene();
        s.Model.Open = true;
        s.Flush();
        for (var i = 0; i < 10; ++i)
        {
            s.Step(16);
            s.Step(94);
            var before = s.Position(s.Art);
            s.Model.Open = !s.Model.Open;
            s.Flush();
            Assert.Equal(before, s.Position(s.Art));
            Assert.Equal(1, s.Clock.PendingFrameCount);
        }
        AnimationScope.SetDurationScale(s.Full, 0);
        s.Step(16);
        Assert.Equal(0, s.Position(s.Full).Top);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        s.Model.Open = false;
        s.Step(16);
        Assert.False(s.Full.IsVisible);
        Assert.Equal(0, s.Clock.PendingFrameCount);
    });
}
