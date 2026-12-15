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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuUsesPhysicalSafeAreaForItsProviderAndClipsOnlyAfterThePivot(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var content = new Border { Width = 112, Height = 52 };
        var anchor = new Border { Width = 24, Height = 24 };
        Canvas.SetLeft(anchor, 12);
        Canvas.SetTop(anchor, 80);
        var provider = new OutsidePosition();
        var menu = new DropdownMenuPopup
        {
            PlacementTarget = anchor, PositionProvider = provider, Items = { content },
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        var page = new Canvas { Children = { anchor, menu } };
        MaterialWindowInsets.SetConsumePadding(page, new Thickness(88));
        var window = DialogTests.Show(page, height: 300, width: 520);
        try
        {
            window.SetRenderScaling(2);
            var bars = new Thickness(16, 20, 32, 12);
            MaterialWindowInsets.SetSystemBarsOverride(window, bars);
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 180));
            menu.IsOpen = true;
            Advance();
            Assert.Equal(new MenuPositionScope(new(-8, 120, 48, 48), new(944, 536), new(224, 104), rtl), provider.Scope);
            Assert.Equal(new Rect(16, 236, 112, 52), Physical(content, window));
            Assert.Equal(new Point(rtl ? .75 : .25, .5), menu.Presentation!.RenderTransformOrigin.Point);
            Assert.Equal(bars, content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            menu.ClippingEnabled = false;
            Flush(window);
            Assert.Equal(new Rect(11, 320, 112, 52), Physical(content, window));
            menu.ClippingEnabled = true;
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(38, 10, 14, 44));
            Flush(window);
            Assert.Equal(new Rect(38, 204, 112, 52), Physical(content, window));
            menu.UsePlatformInsets = false;
            Flush(window);
            Assert.Equal(new Rect(0, 248, 112, 52), Physical(content, window));
            Assert.Equal(new PixelSize(1040, 600), provider.Scope.WindowSize);
            Assert.Equal(default, content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            menu.IsOpen = false;
            Advance();
            Assert.False(menu.IsPresented);
            Assert.Equal(new Thickness(88), menu.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }

        void Advance()
        {
            for (var i = 0; i < 60; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TooltipProviderUsesSafeAreaButCaretUsesScreenCoordinates(bool label, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var tip = new PlainTooltip { Content = new Border { Width = 64, Height = 8 }, CaretSize = TooltipDefaults.CaretSize };
        ContentControl owner = label
            ? new TooltipLabel { Label = tip, IsPersistent = true }
            : new TooltipBox { Tooltip = tip, State = new(initialIsVisible: true, mutatorMutex: new()) };
        owner.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        owner.Content = new Border { Width = 24, Height = 24 };
        Canvas.SetLeft(owner, 40);
        Canvas.SetTop(owner, 42);
        var page = new Canvas { Children = { owner } };
        MaterialWindowInsets.SetConsumePadding(page, new Thickness(88));
        var window = DialogTests.Show(page, height: 300, width: 520);
        try
        {
            Assert.Equal(new Rect(12, 14, 80, 24), Physical(tip, window));
            window.SetRenderScaling(2);
            var bars = new Thickness(30, 32, 14, 16);
            MaterialWindowInsets.SetSystemBarsOverride(window, bars);
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 248));
            Flush(window);
            Assert.Equal(new Rect(30, 70, 80, 24), Physical(tip, window));
            var presenter = tip.GetVisualAncestors().OfType<TooltipPresenter>().Single();
            Assert.Equal(new TooltipCaretPlacement(new(80, 84, 48, 48), new(1040, 600), new(60, 140),
                TooltipAnchorPosition.Above, rtl, 2), presenter.GetValue(TooltipCaret.PlacementProperty));
            Assert.Equal(bars, tip.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Equal(new Thickness(88), owner.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));

            var replacement = new PlainTooltip { Content = new Border { Width = 96, Height = 8 } };
            if (owner is TooltipLabel persistent) persistent.Label = replacement;
            else ((TooltipBox)owner).Tooltip = replacement;
            Flush(window);
            Assert.Equal(bars, replacement.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.NotEqual(bars, tip.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            MaterialWindowInsets.SetSystemBarsOverride(window, null);
            Flush(window);
            Assert.Equal(new Rect(0, 14, 112, 24), Physical(replacement, window));
            Assert.Equal(default, replacement.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TooltipUsesCapturedContainerSizeOnlyForTheDirectionalProvider()
    {
        using var clock = new MotionTestClockScope();
        var tip = new PlainTooltip { Content = new Border { Width = 64, Height = 8 } };
        var owner = new TooltipBox
        {
            Tooltip = tip, Content = new Border { Width = 24, Height = 24 },
            State = new(initialIsVisible: true, mutatorMutex: new())
        };
        Canvas.SetLeft(owner, 324);
        Canvas.SetTop(owner, 80);
        var window = DialogTests.Show(new Canvas { Children = { owner } }, height: 260, width: 360);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(15, 20, 31, 12));
            Flush(window);
            // Full-width clamp at 280, then the physical left inset. Core
            // deliberately does not clip BasicTooltipBox's result a second time.
            Assert.Equal(new Rect(295, 52, 80, 24), Physical(tip, window));
            owner.PositionProvider = TooltipDefaults.CreateLegacyPositionProvider(LegacyTooltipPlacement.Rich);
            Flush(window);
            Assert.Equal(new Rect(268, 52, 80, 24), Physical(tip, window));
            var provider = new CheckedTooltipProvider();
            owner.PositionProvider = provider;
            Flush(window);
            Assert.Equal(new Rect(13, 15, 80, 24), Physical(tip, window));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    private sealed class CheckedTooltipProvider : ITooltipPositionProvider
    {
        public PixelPoint CalculatePosition(PixelRect anchorBounds, PixelSize windowSize, bool rightToLeft, PixelSize tooltipSize)
        {
            Assert.Equal(new PixelRect(309, 60, 24, 24), anchorBounds);
            Assert.Equal(new PixelSize(314, 228), windowSize);
            return new(-2, -5);
        }
    }

    private sealed class OutsidePosition : IDropdownMenuPositionProvider
    {
        public MenuPositionScope Scope { get; private set; }
        public RelativePoint TransformOrigin => new(.25, .5, RelativeUnit.Relative);
        public PixelPoint CalculatePosition(PixelRect anchorBounds, PixelSize windowSize, bool rightToLeft, PixelSize menuSize)
        {
            Scope = new(anchorBounds, windowSize, menuSize, rightToLeft);
            return new(-10, 600);
        }
    }

    [AvaloniaFact]
    public void ExposedMenuLimitsAnchorWidthAndFullWindowGapByTheCurrentViewport()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Border { Width = 480, Height = 56 };
        Canvas.SetTop(anchor, 80);
        var menu = new ExposedDropdownMenu { PlacementTarget = anchor };
        for (var i = 0; i < 6; i++) menu.Items.Add(new DropdownMenuItem { Content = new Border { Width = 40, Height = 16 } });
        var window = DialogTests.Show(new Canvas { Children = { anchor, menu } }, height: 300, width: 520);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(32, 16, 48, 48));
            menu.IsOpen = true;
            for (var i = 0; i < 5; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            // The exposed anchor's gap comes from the whole window. The scene
            // bounds constrain that result once, even under an explicit min.
            Assert.Equal(new Size(440, 116), menu.Presentation!.Bounds.Size);
            menu.MinHeight = 140;
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(16, 20, 32, 190));
            Flush(window);
            Assert.Equal(new Size(472, 90), menu.Presentation.Bounds.Size);
            menu.UsePlatformInsets = false;
            Flush(window);
            Assert.Equal(new Size(480, 140), menu.Presentation.Bounds.Size);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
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
