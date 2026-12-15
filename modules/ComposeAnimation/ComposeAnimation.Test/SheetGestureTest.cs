using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Scene = ComposeAnimation.Test.SheetTest.Scene;

namespace ComposeAnimation.Test;

public class SheetGestureTest
{
    [Fact]
    public Task DragFromAButtonDoesNotClickOrWriteBackUntilRelease() => OnUi(() =>
    {
        using var s = new Scene();
        var updates = 0;
        var clicks = 0;
        s.SmallPlay.Click += (_, _) => clicks++;
        s.Model.PropertyChanged += (_, change) =>
        {
            if (change.Property == SheetBindingModel.OpenProperty)
            {
                updates++;
            }
        };
        var start = s.Position(s.SmallPlay).Center;
        var halfway = start.WithY(start.Y - 250);
        s.Window.MouseDown(start, MouseButton.Left);
        s.Window.MouseMove(halfway);
        s.Flush();
        Assert.Equal(250, s.Position(s.Full).Top);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        var picture = s.Position(s.Art);
        var play = s.Position(s.Play);
        Assert.InRange(picture.Width, 49, 159);
        Assert.InRange(play.Width, 41, 63);
        s.Step(500);
        Assert.Equal(picture, s.Position(s.Art));
        s.Window.MouseMove(start.WithY(start.Y - 36));
        s.Flush();
        Assert.Equal(464, s.Position(s.Full).Top, 6);
        s.Window.MouseMove(halfway);
        s.Flush();
        Assert.Equal(picture, s.Position(s.Art));
        Assert.Equal(play, s.Position(s.Play));
        Assert.Equal(0, updates);
        s.Window.MouseMove(start.WithY(80));
        s.Window.MouseUp(start.WithY(80), MouseButton.Left);
        s.Settle(true);
        Assert.Equal(1, updates);
        Assert.Equal(0, clicks);
    });

    [Fact]
    public Task CatchRowSpringAndReverseTowardCompactWithoutAJump() => OnUi(() =>
    {
        using var s = new Scene();
        s.Click(s.Row);
        s.Step(16);
        s.Step(103);
        var picture = s.Position(s.Art);
        var play = s.Position(s.Play);
        var top = s.Position(s.Full).Top;
        var start = new Point(190, 338);
        Assert.InRange(top, 210, 330);
        s.Window.MouseDown(start, MouseButton.Left);
        s.Step(250);
        Assert.Equal(picture, s.Position(s.Art));
        Assert.Equal(play, s.Position(s.Play));
        Assert.Equal(0, s.Clock.PendingFrameCount);
        s.Window.MouseMove(start.WithY(465));
        s.Flush();
        Assert.Equal(top + 127, s.Position(s.Full).Top, 6);
        s.Window.MouseMove(start);
        s.Flush();
        Assert.Equal(picture, s.Position(s.Art));
        Assert.Equal(play, s.Position(s.Play));
        var end = new Point(190, 599);
        s.Window.MouseMove(end);
        s.Flush();
        Assert.Equal(s.Position(s.SmallArt), s.Position(s.Art));
        Assert.Equal(s.Position(s.SmallPlay), s.Position(s.Play));
        s.Window.MouseUp(end, MouseButton.Left);
        s.Settle(false);
    });

    [Fact]
    public Task DragEnabledIsInheritedAndAChildMayOptBackIn() => OnUi(() =>
    {
        using var s = new Scene();
        Sheet.SetIsDragEnabled(s.Full, false);
        Sheet.SetIsDragEnabled(s.Art, true);
        s.Model.Open = true;
        s.Settle(true);
        using (var pointer = s.Window.TouchBegin(new Point(32, 100)))
        {
            s.Window.TouchMove(pointer, new Point(32, 493));
            s.Window.TouchEnd(pointer, new Point(32, 493));
        }
        s.Flush();
        Assert.Equal(0, s.Position(s.Full).Top);
        Assert.Equal(0, s.Clock.PendingFrameCount);
        using (var pointer = s.Window.TouchBegin(new Point(142, 80)))
        {
            s.Window.TouchMove(pointer, new Point(142, 269));
            s.Flush();
            Assert.Equal(189, s.Position(s.Full).Top, 6);
            s.Window.TouchMove(pointer, new Point(142, 545));
            s.Window.TouchEnd(pointer, new Point(142, 545));
        }
        s.Settle(false);
    });

    [Fact]
    public Task CancellationRestoresCommittedStateAndAnotherContactCannotStealTheDrag() => OnUi(() =>
    {
        using var s = new Scene();
        var clicks = 0;
        s.Play.Click += (_, _) => clicks++;
        using (var pointer = s.Window.TouchBegin(new Point(110, 547)))
        {
            s.Window.TouchMove(pointer, new Point(110, 72));
            s.Flush();
            var play = s.Position(s.Play);
            Assert.Equal(25, s.Position(s.Full).Top, 6);
            using var other = s.Window.TouchBegin(play.Center);
            s.Window.TouchEnd(other, play.Center);
            s.Flush();
            Assert.Equal(0, clicks);
            Assert.Equal(play, s.Position(s.Play));
        }
        s.Settle(false);
        s.Model.Open = true;
        s.Settle(true);
        using (var pointer = s.Window.TouchBegin(new Point(147, 85)))
        {
            s.Window.TouchMove(pointer, new Point(147, 531));
            s.Flush();
            Assert.Equal(446, s.Position(s.Full).Top, 6);
        }
        s.Settle(true);
    });

    [Fact]
    public Task ShortReleaseDoesNotSwallowTheNextButtonPress() => OnUi(() =>
    {
        using var s = new Scene();
        s.Window.AnimationRoot.DurationScale = 2;
        var clicks = 0;
        s.Play.Click += (_, _) => clicks++;
        s.SmallPlay.Click += (_, _) => clicks++;
        using (var finger = s.Window.TouchBegin(new Point(131, 577)))
        {
            s.Window.TouchMove(finger, new Point(131, 126));
            s.Window.TouchEnd(finger, new Point(131, 126));
        }
        s.Step(16);
        s.Step(980);
        s.Click(s.Play);
        Assert.Equal(1, clicks);
        using (var finger = s.Window.TouchBegin(new Point(125, 95)))
        {
            s.Window.TouchMove(finger, new Point(125, 546));
            s.Window.TouchEnd(finger, new Point(125, 546));
        }
        s.Step(16);
        s.Step(980);
        s.Click(s.SmallPlay);
        Assert.Equal(2, clicks);
    });

    [Fact]
    public Task UnrelatedButtonInSameHostIsInteractiveDuringFlight() => OnUi(() =>
    {
        using var s = new Scene();
        var clicks = 0;
        s.Other.Click += (_, _) => clicks++;
        s.Click(s.OpenButton);
        s.Step(16);
        s.Step(90);
        var before = s.Position(s.Art);
        s.Click(s.Other);
        Assert.Equal(1, clicks);
        Assert.Equal(before, s.Position(s.Art));
        s.Settle(true);
        Assert.True(s.Other.IsEnabled);
    });

    [Fact]
    public Task FocusFollowsKeyboardLaunchAndReturnsToTheOriginalButton() => OnUi(() =>
    {
        using var s = new Scene();
        Assert.True(s.Row.Focus(NavigationMethod.Tab));
        var original = s.Position(s.RowArt);
        s.Window.KeyPressQwerty(PhysicalKey.Enter, default);
        s.Window.KeyReleaseQwerty(PhysicalKey.Enter, default);
        s.Flush();
        Assert.Equal(original, s.Position(s.Art));
        s.Settle(true);
        Assert.True(s.Play.IsFocused);
        Assert.Contains(":focus-visible", s.Play.Classes);
        s.Model.Open = false;
        s.Settle(false);
        Assert.True(s.Row.IsFocused);
        Assert.Contains(":focus-visible", s.Row.Classes);
    });

    [Fact]
    public Task PointerLaunchDoesNotInventAKeyboardFocusRing() => OnUi(() =>
    {
        using var s = new Scene();
        s.Click(s.Row);
        s.Settle(true);
        Assert.True(s.Play.IsFocused);
        Assert.DoesNotContain(":focus-visible", s.Play.Classes);
        s.Model.Open = false;
        s.Settle(false);
        Assert.True(s.Row.IsFocused);
        Assert.DoesNotContain(":focus-visible", s.Row.Classes);
    });

    [Fact]
    public Task WindowResizeUpdatesMeasuredEndpointsAndRestoresApplicationValues() => OnUi(() =>
    {
        using var s = new Scene();
        var transform = new TranslateTransform(3, 5);
        s.Backdrop.Opacity = .72;
        s.Full.RenderTransform = transform;
        using var pointer = s.Window.TouchBegin(new Point(130, 550));
        s.Window.TouchMove(pointer, new Point(130, 300));
        s.Flush();
        var before = s.Position(s.Art);
        s.Backdrop.Opacity = .91;
        s.Window.Width = 480;
        s.Window.Height = 700;
        s.Flush();
        Assert.True(s.Position(s.Art).Left > before.Left);
        Assert.Equal(300, s.Position(s.Full).Top, 6);
        s.Window.TouchMove(pointer, new Point(130, 26));
        s.Window.TouchEnd(pointer, new Point(130, 26));
        s.Settle(true);
        Assert.Same(transform, s.Full.RenderTransform);
        s.Model.Open = false;
        s.Settle(false);
        Assert.Equal(.91, s.Backdrop.Opacity);
        Assert.True(s.Full.ClipToBounds);
    });
}
