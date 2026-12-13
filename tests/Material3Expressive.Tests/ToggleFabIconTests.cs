using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;
using static Material3Expressive.Tests.RenderedPixels;

namespace Material3Expressive.Tests;

public class ToggleFabIconTests
{
    [AvaloniaTheory]
    [InlineData(FloatingActionButtonSize.Default, 24)]
    [InlineData(FloatingActionButtonSize.Medium, 28)]
    [InlineData(FloatingActionButtonSize.Large, 36)]
    public void DefaultSizeAndTint_FollowTheContainingToggle(FloatingActionButtonSize size, double expected)
    {
        using var clock = new MotionTestClockScope();
        var icon = new ToggleFloatingActionButtonIcon { Source = Image() };
        var toggle = new ToggleFloatingActionButton { Size = size, Icon = icon };
        var window = Show(toggle);
        try
        {
            Assert.Equal(new Size(expected, expected), icon.Bounds.Size);
            Assert.Equal(toggle.IconColor, ((ISolidColorBrush)icon.Foreground!).Color);
            toggle.IsChecked = true;
            Frames(clock, window, 6);
            Assert.InRange(toggle.CheckedProgress, .01f, .99f);
            Assert.Equal(new Size(toggle.IconSize, toggle.IconSize), icon.Bounds.Size);
            Assert.Equal(toggle.IconColor, ((ISolidColorBrush)icon.Foreground!).Color);
            Frames(clock, window, 70);
            Assert.Equal(1, toggle.CheckedProgress);
            Assert.Equal(new Size(20, 20), icon.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomFunctions_UseUnclampedProgressAndPhysicalPixelRounding()
    {
        using var clock = new MotionTestClockScope();
        float observed = -1;
        var icon = new ToggleFloatingActionButtonIcon
        {
            // Dp uses Float: this converts to 25.25f before roundToPx at density 2.
            Source = Image(), Size = p => { observed = p; return 25.2499999 + 8 * p; },
            Color = p => p > .5f ? Colors.Gold : Color.FromArgb(128, 10, 20, 30)
        };
        var toggle = new ToggleFloatingActionButton { Content = icon };
        var window = Show(toggle);
        try
        {
            window.SetRenderScaling(2); window.UpdateLayout();
            Assert.Equal(new Size(25.5, 25.5), icon.Bounds.Size);
            Assert.Equal(0, observed);
            toggle.IsChecked = true; Frames(clock, window, 75);
            Assert.Equal(1, observed);
            Assert.Equal(new Size(33.5, 33.5), icon.Bounds.Size);
            Assert.Equal(Colors.Gold, ((ISolidColorBrush)icon.Foreground!).Color);
            icon.Size = null; icon.Color = null; window.UpdateLayout();
            Assert.Equal(new Size(20, 20), icon.Bounds.Size);
            Assert.Equal(toggle.IconColor, ((ISolidColorBrush)icon.Foreground!).Color);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DetachRestoresCallerValues_AndReparentUsesTheNewToggle()
    {
        using var clock = new MotionTestClockScope();
        var icon = new ToggleFloatingActionButtonIcon { Source = Image(), Width = 9, Height = 7, Foreground = Brushes.Red, IsTintEnabled = false };
        var first = new ToggleFloatingActionButton { Size = FloatingActionButtonSize.Large, Content = icon };
        var second = new ToggleFloatingActionButton { IsChecked = true };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { first, second } };
        var window = Show(row);
        try
        {
            Assert.Equal(36, icon.Width); Assert.True(icon.IsTintEnabled);
            first.Content = null; window.UpdateLayout();
            Assert.Equal(9, icon.Width); Assert.Equal(7, icon.Height);
            Assert.Same(Brushes.Red, icon.Foreground); Assert.False(icon.IsTintEnabled);
            second.Icon = icon; window.UpdateLayout();
            Assert.Equal(20, icon.Width);
            Assert.Equal(new Size(20, 20), icon.Bounds.Size);
            first.IsChecked = true; Frames(clock, window, 5);
            Assert.Equal(second.IconColor, ((ISolidColorBrush)icon.Foreground!).Color);
            second.Icon = null; window.UpdateLayout();
            Frames(clock, window, 70);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DrawingImageReplacementAndDescription_RetainImageSemantics()
    {
        using var clock = new MotionTestClockScope();
        var image = Image();
        var icon = new ToggleFloatingActionButtonIcon { Source = image, ContentDescription = "More actions" };
        var toggle = new ToggleFloatingActionButton { Content = icon };
        var window = Show(toggle);
        try
        {
            image.Drawing = new GeometryDrawing { Brush = Brushes.Blue, Geometry = new RectangleGeometry(new Rect(0, 0, 80, 30)) };
            window.UpdateLayout();
            Assert.Equal(new Size(24, 24), icon.Bounds.Size);
            var peer = ControlAutomationPeer.CreatePeerForElement(icon)!;
            Assert.Equal("More actions", peer.GetName());
            Assert.Equal(AutomationControlType.Image, peer.GetAutomationControlType());
            Assert.False(icon.Focusable);
            icon.Source = null; window.UpdateLayout();
            Assert.Equal(new Size(24, 24), icon.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(255, 1, 63, 127)]
    [InlineData(128, 1, 159, 191)]
    [InlineData(255, .5, 159, 191)]
    [InlineData(0, 1, 255, 255)]
    public void LiveArtworkTintsTheCombinedAlphaAndRepaintsOnlyChangedDescendants(
        byte tintAlpha, double ambientOpacity, int combined, int single)
    {
        using var clock = new MotionTestClockScope();
        var red = new Border { Background = new SolidColorBrush(Color.FromArgb(128, 255, 0, 0)) };
        var blue = new Border { Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 255)) };
        var art = new Grid { ZIndex = int.MaxValue, Children = { red, blue } };
        var icon = new ToggleFloatingActionButtonIcon
        {
            Child = art, Source = Image(), ContentDescription = "Ink",
            Color = _ => Color.FromArgb(tintAlpha, 0, 0, 0),
        };
        var parent = new Border { Child = icon, Opacity = ambientOpacity };
        var toggle = new ToggleFloatingActionButton { Content = parent, ContainerColor = _ => Colors.White };
        var window = Show(toggle);
        try
        {
            Assert.Equal(new Size(24, 24), art.Bounds.Size);
            var center = icon.TranslatePoint(new Point(12, 12), window)!.Value;
            Assert.Equal("Ink", ControlAutomationPeer.CreatePeerForElement(icon)!.GetName());
            AssertTone(combined);
            red.Background = Brushes.Transparent;
            AssertTone(single);
            blue.IsVisible = false;
            AssertTone(255);
            red.Background = Brushes.Lime;
            icon.Color = _ => Colors.Blue;
            using var frame = window.CaptureRenderedFrame()!;
            var (r, g, b) = PixelAt(frame, (int)center.X, (int)center.Y);
            Assert.InRange(r, (int)(255 * (1 - ambientOpacity)) - 1, (int)(255 * (1 - ambientOpacity)) + 1);
            Assert.Equal(r, g);
            Assert.Equal(255, b);

            void AssertTone(int expected)
            {
                using var capture = window.CaptureRenderedFrame()!;
                var (r, g, b) = PixelAt(capture, (int)center.X, (int)center.Y);
                Assert.InRange(r, expected - 1, expected + 1);
                Assert.Equal((r, r), (g, b));
                Assert.Equal((255, 255, 255), PixelAt(capture, (int)center.X + 16, (int)center.Y));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void RenderTargetBitmapCapturesTintAndLeavesTheSurroundingsUntouched(bool? fullOpacity)
    {
        using var clock = new MotionTestClockScope();
        var icon = new ToggleFloatingActionButtonIcon
        {
            Child = new Border { Background = Brushes.Red },
            Color = _ => Colors.Blue,
        };
        var toggle = new ToggleFloatingActionButton { Icon = icon, ContainerColor = _ => Colors.White };
        RenderOptions.SetRequiresFullOpacityHandling(toggle, fullOpacity);
        var window = Show(toggle);
        try
        {
            var center = icon.TranslatePoint(new Point(12, 12), window)!.Value;
            using (var live = window.CaptureRenderedFrame()!)
            {
                Assert.Equal((255, 255, 255), PixelAt(live, (int)center.X + 16, (int)center.Y));
                Assert.Equal((0, 0, 255), PixelAt(live, (int)center.X, (int)center.Y));
            }
            var size = PixelSize.FromSize(toggle.Bounds.Size, 1);
            using var image = new RenderTargetBitmap(size);
            image.Render(toggle);
            using var copy = new WriteableBitmap(size, image.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
            using (var pixels = copy.Lock()) image.CopyPixels(pixels);
            Assert.Equal((255, 255, 255), PixelAt(copy, 9, 28));
            Assert.Equal((0, 0, 255), PixelAt(copy, 28, 28));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChildReplacementRestoresConstraintsAndClearingRevealsImageSource()
    {
        using var clock = new MotionTestClockScope();
        var first = new Border { Width = 80, Height = 5, MaxHeight = 10, Background = Brushes.Red };
        var next = new Border { MinWidth = 64, Background = Brushes.Transparent };
        var icon = new ToggleFloatingActionButtonIcon
        {
            Size = _ => 25.25, Color = _ => Colors.Black, Source = Image(), Child = first,
        };
        var toggle = new ToggleFloatingActionButton { Icon = icon, ContainerColor = _ => Colors.White };
        var window = Show(toggle);
        try
        {
            window.SetRenderScaling(2);
            window.UpdateLayout();
            Assert.Equal(new Size(25.5, 25.5), first.Bounds.Size);
            toggle.DataContext = new object();
            Assert.Same(toggle.DataContext, first.DataContext);
            icon.Child = next;
            window.UpdateLayout();
            Assert.Null(first.Parent);
            Assert.Equal((80, 5, 10), (first.Width, first.Height, first.MaxHeight));
            Assert.Equal(new Size(25.5, 25.5), next.Bounds.Size);
            var center = icon.TranslatePoint(new Point(12, 12), window)!.Value * 2;
            using (var empty = window.CaptureRenderedFrame()!)
                Assert.Equal((255, 255, 255), PixelAt(empty, (int)center.X, (int)center.Y));
            icon.Child = null;
            window.UpdateLayout();
            Assert.Null(next.Parent);
            Assert.Equal(64, next.MinWidth);
            using var restored = window.CaptureRenderedFrame()!;
            Assert.Equal((0, 0, 0), PixelAt(restored, (int)center.X, (int)center.Y));
        }
        finally { window.Close(); }
    }

    private static DrawingImage Image() => new(new GeometryDrawing
    { Brush = Brushes.Blue, Geometry = new RectangleGeometry(new Rect(0, 0, 32, 16)) });

    private static void Frames(MotionTestClockScope clock, Window window, int count)
    { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); } }

    private static MotionTestWindow Show(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Center; control.VerticalAlignment = VerticalAlignment.Center;
        var window = new MotionTestWindow { Width = 240, Height = 200 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { control } }; window.Show(); window.UpdateLayout(); return window;
    }
}
