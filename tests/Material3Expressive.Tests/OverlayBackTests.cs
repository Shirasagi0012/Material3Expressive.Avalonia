using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Material3Expressive.Tests;

public class OverlayBackTests
{
    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SystemBackGoesOnlyToTheTopFocusableMenuInADialog(bool dismissOnBack, bool focusable)
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Width = 80, Height = 40 };
        var menu = new DropdownMenuPopup
        {
            PlacementTarget = anchor, DismissOnBack = dismissOnBack, IsPopupFocusable = focusable,
            Items = { new Border { Width = 112, Height = 52, Background = Brushes.Blue } }
        };
        var dialog = new Dialog { Content = new Grid { Children = { anchor, menu } }, IsOpen = true };
        var requests = new List<(object? Source, DismissReason Reason)>();
        dialog.DismissRequested += (sender, e) => requests.Add((sender, e.Reason));
        menu.DismissRequested += (sender, e) => requests.Add((sender, e.Reason));
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            Advance(clock, window);
            menu.IsOpen = true;
            Advance(clock, window);
            var point = menu.Presentation!.TranslatePoint(new Point(8, 8), window)!.Value;
            window.MouseDown(point, MouseButton.XButton1);
            window.MouseUp(point, MouseButton.XButton1);
            if (!focusable) Assert.Equal([(dialog, DismissReason.Back)], requests);
            else if (dismissOnBack) Assert.Equal([(menu, DismissReason.Back)], requests);
            else Assert.Empty(requests);
            Assert.True(dialog.IsOpen);
            Assert.True(menu.IsOpen);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SceneBehindFocusablePopupWaitsForTheNextSystemBack()
    {
        using var clock = new MotionTestClockScope();
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail) { ShouldHandleSinglePaneLayout = true };
        PaneSceneEntry Entry(int id, ThreePaneScaffoldRole role) =>
            new(id, () => new Border()) { ListDetailPane = new(role, "work") };
        var host = new PaneSceneHost { Scene = strategy.CalculateScene(
            [Entry(1, ThreePaneScaffoldRole.Secondary), Entry(2, ThreePaneScaffoldRole.Primary)]) };
        var menu = new DropdownMenuPopup { IsOpen = true, PlacementTarget = host,
            Items = { new Border { Width = 120, Height = 48 } } };
        var pops = 0;
        host.PopEntryRequested += (_, _) => pops++;
        menu.DismissRequested += (_, _) => menu.IsOpen = false;
        var window = DialogTests.Show(new Grid { Children = { host, menu } });
        try
        {
            Advance(clock, window);
            Assert.True(menu.IsPresented);
            window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            Assert.False(menu.IsOpen);
            Assert.Equal(0, pops);
            Advance(clock, window);
            Assert.False(menu.IsPresented);
            window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            Assert.Equal(1, pops);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void WindowGestureUsesTheModalSheetPreviewAndCommitsExactlyOneAnchor(bool native)
    {
        using var clock = new MotionTestClockScope();
        var sheet = new ModalBottomSheet { State = new(SheetValue.Expanded), IsOpen = true,
            Content = new Border { Height = 400 } };
        var window = DialogTests.Show(sheet, 600);
        var dismissals = 0;
        sheet.DismissRequested += (_, _) => { dismissals++; sheet.IsOpen = false; };
        try
        {
            Advance(clock, window, 75);
            Assert.True(sheet.TryUpdateBackProgress(.35f));
            var expected = sheet.PresentedSheet!.BackProgress;
            _ = sheet.CancelBackProgressAsync();
            Advance(clock, window, 2);
            Assert.True(OverlayBackGesture.TryBegin(window, out var first));
            Assert.True(first.Update(.35f));
            Assert.Equal(expected, sheet.PresentedSheet.BackProgress);
            sheet.ShouldDismissOnBackPress = false;
            Assert.False(first.Commit());
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            Advance(clock, window);
            Assert.Equal(0, sheet.PresentedSheet.BackProgress);
            sheet.ShouldDismissOnBackPress = true;

            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            Assert.True(gesture.Update(.65f));
            if (native) window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            else Assert.True(gesture.Commit());
            Assert.False(gesture.Commit());
            Advance(clock, window, 75);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue);
            Assert.Equal(0, sheet.PresentedSheet.BackProgress);
            Assert.Equal(0, dismissals);

            Assert.True(OverlayBackGesture.TryBegin(window, out var dismiss));
            Assert.True(dismiss.Update(1));
            Assert.True(dismiss.Commit());
            Advance(clock, window, 3);
            Assert.Equal(1, sheet.PresentedSheet.BackProgress);
            Advance(clock, window, 75);
            Assert.Equal(1, dismissals);
            Assert.False(sheet.IsPresented);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ModalSheetPreviewYieldsToItsChildMenu()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Open" };
        var menu = new DropdownMenuPopup { PlacementTarget = anchor,
            Items = { new Border { Width = 112, Height = 52 } } };
        var sheet = new ModalBottomSheet { State = new(SheetValue.Expanded),
            Content = new Grid { Height = 300, Children = { anchor, menu } } };
        var window = DialogTests.Show(new Grid { Children = { sheet } }, 600);
        try
        {
            sheet.IsOpen = true;
            Advance(clock, window, 75);
            Assert.True(OverlayBackGesture.TryBegin(window, out var preview));
            Assert.True(preview.Update(.6f));
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.True(menu.IsPresented);
            Assert.False(preview.Commit());
            Assert.Equal(0, sheet.PresentedSheet!.BackProgress);
            Assert.False(sheet.TryUpdateBackProgress(.4f));
            menu.IsOpen = false;
            Advance(clock, window);
            Assert.True(sheet.TryUpdateBackProgress(.4f));
            _ = sheet.CancelBackProgressAsync();
            Advance(clock, window);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DialogBackPreviewCancelsVetoesAndFreezesOnlyTheCommittedFrame(bool nativeCompletion)
    {
        using var clock = new MotionTestClockScope();
        var content = new Button { Content = "Save" };
        var dialog = new Dialog { Content = content };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        var requests = new List<DismissReason>();
        var accept = false;
        dialog.DismissRequested += (_, e) => { requests.Add(e.Reason); if (accept) dialog.IsOpen = false; };
        try
        {
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            dialog.IsOpen = true;
            Advance(clock, window);
            var surface = window.GetVisualDescendants().OfType<DialogLayout>().Single();
            Assert.True(OverlayBackGesture.TryBegin(window, out var first));
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Update(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Update(1.01f));
            Assert.True(first.Update(1));
            Assert.Equal(.95, surface.RenderTransform!.Value.M11, 5);
            Assert.Equal(10, surface.RenderTransform.Value.M32);
            Assert.Equal(.2, surface.Opacity, 5);
            Assert.True(first.Update(.5f));
            Assert.InRange(dialog.AppearanceProgress, 0.01f, .5f);
            first.Cancel();
            Assert.False(first.Commit());
            Assert.Equal(1, surface.Opacity);
            Assert.True(content.IsFocused);
            Assert.Empty(requests);

            Assert.True(OverlayBackGesture.TryBegin(window, out var veto));
            Assert.True(veto.Update(.6f));
            Assert.True(veto.Commit());
            Assert.False(veto.Update(0));
            Assert.True(dialog.IsOpen);
            Assert.Equal(1, dialog.AppearanceProgress);
            Assert.Equal([DismissReason.Back], requests);

            accept = true;
            Assert.True(OverlayBackGesture.TryBegin(window, out var last));
            Assert.True(last.Update(.25f));
            var opacity = surface.Opacity;
            if (nativeCompletion) window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            else Assert.True(last.Commit());
            Assert.False(last.Commit());
            Assert.Equal([DismissReason.Back, DismissReason.Back], requests);
            Assert.False(dialog.IsOpen);
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            Advance(clock, window, 1);
            var exit = window.GetVisualDescendants().OfType<DialogSnapshot>().Single();
            Assert.Equal(opacity, exit.Opacity, 5);
            Advance(clock, window);
            Assert.False(dialog.IsPresented);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OneGestureOwnsTheEntireSynchronousDismissal()
    {
        using var clock = new MotionTestClockScope();
        var dialog = new Dialog { Content = new Button(), IsOpen = true };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            Advance(clock, window);
            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            Assert.Throws<ArgumentOutOfRangeException>(() => gesture.Update(.5f, true, double.NaN));
            Assert.True(gesture.Update(.5f, true, 90));
            var requests = 0;
            dialog.DismissRequested += (_, _) =>
            {
                requests++;
                Assert.False(gesture.Commit());
                Assert.False(gesture.Update(.8f, false, 120));
                Assert.False(OverlayBackGesture.TryBegin(window, out _));
            };
            Assert.True(gesture.Commit());
            Assert.Equal(1, requests);
            Assert.Equal(1, dialog.AppearanceProgress);
            Assert.True(OverlayBackGesture.TryBegin(window, out var next));
            next.Cancel();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OverlayBackNeverTransfersAcrossNestedHostsPolicyChangesOrReopen()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Options" };
        var menu = new DropdownMenuPopup { PlacementTarget = anchor,
            Items = { new Border { Width = 112, Height = 52 } } };
        var dialog = new Dialog { IsOpen = true, Content = new Grid { Children = { anchor, menu } } };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        var dismissed = 0;
        dialog.DismissRequested += (_, _) => dismissed++;
        menu.DismissRequested += (_, e) => { Assert.Equal(DismissReason.Back, e.Reason); menu.IsOpen = false; };
        try
        {
            Advance(clock, window);
            Assert.True(OverlayBackGesture.TryBegin(window, out var original));
            Assert.True(original.Update(.3f));
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.Equal(1, dialog.AppearanceProgress);
            Assert.False(original.Commit());
            var layer = menu.Presentation!;
            var pivot = layer.RenderTransformOrigin;
            Assert.True(OverlayBackGesture.TryBegin(window, out var nested));
            Assert.True(nested.Update(1));
            Assert.Equal(.8, layer.RenderTransform!.Value.M11, 5);
            Assert.Equal(pivot, layer.RenderTransformOrigin);
            Assert.Equal(1, layer.Opacity);
            menu.DismissOnBack = false;
            Assert.Equal(1, layer.RenderTransform.Value.M11, 5);
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            menu.DismissOnBack = true;
            Assert.False(nested.Commit());

            Assert.True(OverlayBackGesture.TryBegin(window, out var finish));
            Assert.True(finish.Update(.5f));
            var scale = layer.RenderTransform.Value.M11;
            Assert.True(finish.Commit());
            Assert.False(menu.IsOpen);
            Assert.Equal(scale, layer.RenderTransform.Value.M11);
            Advance(clock, window, 2);
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.Equal(1, layer.RenderTransform.Value.M11, 5);
            Assert.False(finish.Commit());
            menu.IsOpen = false;
            Advance(clock, window);

            Assert.True(OverlayBackGesture.TryBegin(window, out var closing));
            Assert.True(closing.Update(.2f));
            dialog.IsOpen = false;
            dialog.IsOpen = true;
            Advance(clock, window);
            Assert.False(closing.Commit());
            dialog.AnimateTransition = false;
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            dialog.AnimateTransition = true;
            dialog.DismissOnBack = false;
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            dialog.DismissOnBack = true;
            Assert.True(OverlayBackGesture.TryBegin(window, out var detached));
            Assert.True(detached.Update(.2f));
            window.Content = null;
            Advance(clock, window);
            Assert.False(detached.Update(.5f));
            Assert.False(detached.Commit());
            Assert.Equal(0, dismissed);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SimultaneousWindowPreviewsDoNotShareLifetimeOrBackRequests()
    {
        using var clock = new MotionTestClockScope();
        var first = new Dialog { Content = new Button { Content = "One" }, IsOpen = true };
        var second = new Dialog { Content = new Button { Content = "Two" }, IsOpen = true };
        var one = DialogTests.Show(new Grid { Children = { first } });
        var two = DialogTests.Show(new Grid { Children = { second } });
        var requests = new List<object?>();
        first.DismissRequested += (sender, _) => requests.Add(sender);
        second.DismissRequested += (sender, _) => requests.Add(sender);
        try
        {
            Advance(clock, one);
            Advance(clock, two);
            Assert.True(OverlayBackGesture.TryBegin(one, out var left));
            Assert.True(OverlayBackGesture.TryBegin(two, out var right));
            Assert.True(left.Update(1));
            Assert.True(right.Update(.5f));
            Assert.Equal(0, first.AppearanceProgress);
            Assert.True(second.AppearanceProgress > 0);
            left.Dispose();
            Assert.Equal(1, first.AppearanceProgress);
            Assert.False(left.Commit());
            Assert.True(right.Commit());
            Assert.Equal([second], requests);
        }
        finally { two.Close(); one.Close(); }
    }

    private static void Advance(MotionTestClockScope clock, Window window, int frames = 40)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
