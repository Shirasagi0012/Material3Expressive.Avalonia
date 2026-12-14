using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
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
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.True(menu.IsPresented);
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
