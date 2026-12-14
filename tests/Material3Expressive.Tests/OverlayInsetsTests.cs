using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;
using Xunit;

namespace Material3Expressive.Tests;

public class OverlayInsetsTests
{
    [AvaloniaFact]
    public void KeyboardUsesTheDockedOcclusionIncludingTheNavigationBar()
    {
        var size = new Size(400, 700);
        var bars = new Thickness(0, 20, 0, 40);
        Thickness Read(Rect rect, InputPaneState state = InputPaneState.Open) =>
            PlatformWindowInsets.KeyboardInsets(size, bars, state, rect, 2);
        Assert.Equal(new Thickness(0, 0, 0, 300), Read(new Rect(0, 400, 400, 260)));
        Assert.Equal(new Thickness(0, 0, 0, 300), Read(new Rect(-120, 400, 680, 400)));
        Assert.Equal(default, Read(new Rect(0, 400, 400, 260), InputPaneState.Closed));
        Assert.Equal(default, Read(new Rect(60, 330, 280, 120)));
        Assert.Equal(default, Read(new Rect(410, 400, 400, 300)));
        Assert.Equal(default, Read(default));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DialogUnionsInsetsAfterSelectingTheClientWidthClassAndKeepsTheFullScrim(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var content = new Border { Width = 660, Height = 64 };
        var dialog = new Dialog { Content = content, AnimateTransition = false,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var page = new Grid { Children = { dialog } };
        MaterialWindowInsets.SetConsumePadding(page, new Thickness(88));
        var window = DialogTests.Show(page, height: 620, width: 700);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(18, 80, 42, 12));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 204));
            dialog.IsOpen = true;
            Flush(window);
            var surface = window.GetVisualDescendants().OfType<DialogLayout>().Single();
            var scrim = window.GetVisualDescendants().OfType<DialogScrim>().Single();
            Assert.Equal(window.ClientSize, scrim.Bounds.Size);
            Assert.Equal(new Rect(48, 216, 580, 64), Physical(surface, window));
            Assert.Equal(new Thickness(18, 80, 42, 204), content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            dialog.UseSoftwareKeyboardInset = false;
            Flush(window);
            Assert.Equal(new Rect(48, 312, 580, 64), Physical(surface, window));
            dialog.UsePlatformInsets = false;
            Flush(window);
            Assert.Equal(new Rect(60, 278, 580, 64), Physical(surface, window));
            dialog.UseSoftwareKeyboardInset = true;
            Flush(window);
            Assert.Equal(new Rect(60, 176, 580, 64), Physical(surface, window));
            dialog.UsePlatformDefaultWidth = false;
            dialog.UsePlatformInsets = true;
            Flush(window);
            Assert.Equal(new Rect(18, 216, 640, 64), Physical(surface, window));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, null);
            MaterialWindowInsets.SetSystemBarsOverride(window, null);
            Flush(window);
            Assert.Equal(new Rect(20, 278, 660, 64), Physical(surface, window));
            Assert.Equal(default, content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            dialog.IsOpen = false;
            Flush(window);
            Assert.Equal(new Thickness(88), dialog.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1d)]
    [InlineData(1.25d)]
    [InlineData(2d)]
    public void DialogUsesIntegerCentersForTheLiveAndFrozenLayers(double scale)
    {
        using var clock = new MotionTestClockScope();
        var dialog = new Dialog { Width = 100, Height = 60, Content = new Border { Background = Brushes.Blue } };
        var window = DialogTests.Show(new Grid { Children = { dialog } }, height: 301, width: 521);
        try
        {
            window.SetRenderScaling(scale);
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(12, 16, 32, 8));
            dialog.IsOpen = true;
            Advance(24);
            var surface = window.GetVisualDescendants().OfType<DialogLayout>().Single();
            var expected = Position();
            Assert.Equal(expected, surface.Bounds.Position);
            dialog.IsOpen = false;
            Advance(1);
            var snapshot = window.GetVisualDescendants().OfType<DialogSnapshot>().Single();
            Assert.Equal(expected, snapshot.Bounds.Position);
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 88));
            Advance(1);
            Assert.Equal(Position(88), snapshot.Bounds.Position);
            // Layoutable.ArrangeCore rounds both dimensions of the overlay up
            // to whole device pixels, including a fractional final pixel.
            Assert.Equal(new Size(Math.Ceiling(window.ClientSize.Width * scale) / scale,
                    Math.Ceiling(window.ClientSize.Height * scale) / scale),
                window.GetVisualDescendants().OfType<DialogScrim>().Single(x => x.IsVisible).Bounds.Size);
            Advance(18);
            Assert.False(dialog.IsPresented);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);

            Point Position(int bottom = 8) => new(
                12 + (((int)Math.Ceiling(window.ClientSize.Width * scale) - (int)(44 * scale)) / 2 - (int)(100 * scale) / 2) / scale,
                16 + (((int)Math.Ceiling(window.ClientSize.Height * scale) - (int)((16 + bottom) * scale)) / 2 - (int)(60 * scale) / 2) / scale);
        }
        finally { window.Close(); }

        void Advance(int frames)
        {
            for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
        }
    }

    [AvaloniaFact]
    public void ClientResizeRecomputesWidthClassEvenWhenKeyboardLeavesTheSameViewport()
    {
        using var clock = new MotionTestClockScope();
        var dialog = new Dialog { Content = new Border { Width = 650, Height = 64 }, AnimateTransition = false };
        var window = DialogTests.Show(new Grid { Children = { dialog } }, height: 620, width: 700);
        try
        {
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 220));
            dialog.IsOpen = true;
            Flush(window);
            var surface = window.GetVisualDescendants().OfType<DialogLayout>().Single();
            Assert.Equal(580, surface.Bounds.Width);
            window.Height = 580;
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 180));
            Flush(window);
            Assert.Equal(440, surface.Bounds.Width);
            dialog.UsePlatformDefaultWidth = false;
            Flush(window);
            Assert.Equal(650, surface.Bounds.Width);
        }
        finally { window.Close(); }
    }

    private static Rect Physical(Control control, Window window) =>
        new(control.PhysicalOriginIn(window)!.Value, control.Bounds.Size);

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
