using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ComposeAnimation.TestSupport;

namespace ComposeAnimation.Test;

public class FlightSnapshotSkiaTest
{
    private static readonly Color SolidRed = Color.FromArgb(255, 220, 40, 40);
    private static readonly Color SolidBlue = Color.FromArgb(255, 30, 136, 229);
    private static readonly Color SolidGreen = Color.FromArgb(255, 46, 184, 92);
    private static readonly Color SolidYellow = Color.FromArgb(255, 245, 200, 30);

    [Fact]
    public Task TransparentParentAllowsOpaqueSnapshotCaptureOfTargetB() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 300, Height = 200, Background = Brushes.White };

        var a = new Border { Width = 60, Height = 60, Background = new SolidColorBrush(SolidRed) };
        Canvas.SetLeft(a, 20);
        Canvas.SetTop(a, 20);

        // B sits inside a pre-hidden transparent outer wrapper (Opacity = 0) while B itself stays opaque.
        var b = new Border { Width = 80, Height = 80, Background = new SolidColorBrush(SolidBlue) };
        var bHost = new Panel { Width = 80, Height = 80, Opacity = 0 };
        bHost.Children.Add(b);
        Canvas.SetLeft(bHost, 160);
        Canvas.SetTop(bHost, 60);

        host.Children.Add(a);
        host.Children.Add(bHost);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 300, 200);

        // Before PrepareAsync, B is invisible on screen (white background at B's center).
        AssertColorClose(Colors.White, SampleRenderedPixel(host, 200, 100));

        // Capture B directly through FlightSnapshot while its parent bHost.Opacity == 0.
        using var snap = FlightSnapshot.Capture(b, win.Window, rasterScaleOverride: 1.0);
        var centerInSnap = SampleBitmapPixel(snap.Bitmap!, 40, 40);
        AssertColorClose(SolidBlue, centerInSnap);

        // Full Flight with Snapshot(b) renders opaque blue at A's rect when placed via MoveB!
        using var flight = Flight.Create(host);
        flight.Connect(a, Flight.Snapshot(b), Shuttles.MoveB());
        await flight.PrepareAsync();

        // Render the whole window (including AdornerLayer) and verify frame 0 shows blue snapshot at A's position (50, 50).
        var frame0 = SampleRenderedPixel(win.Window, 50, 50);
        AssertColorClose(SolidBlue, frame0);
    });

    [Fact]
    public Task SnapshotEscapesScrollViewerClipAndHandoffHasNoGhostOrBlankFrame() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 360, Height = 220, Background = Brushes.White };

        var tile = new Border { Width = 60, Height = 60, Background = new SolidColorBrush(SolidGreen) };
        var scroll = new ScrollViewer { Width = 80, Height = 80, ClipToBounds = true, Content = tile };
        Canvas.SetLeft(scroll, 20);
        Canvas.SetTop(scroll, 20);

        var target = new Border { Width = 100, Height = 100, Background = new SolidColorBrush(SolidBlue) };
        var targetHost = new Border { Width = 100, Height = 100, Opacity = 0, Child = target };
        Canvas.SetLeft(targetHost, 200);
        Canvas.SetTop(targetHost, 80);

        host.Children.Add(scroll);
        host.Children.Add(targetHost);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 360, 220);

        // Before flight: green inside ScrollViewer (50, 50), white at target (250, 130).
        AssertColorClose(SolidGreen, SampleRenderedPixel(win.Window, 50, 50));
        AssertColorClose(Colors.White, SampleRenderedPixel(win.Window, 250, 130));

        using (var flight = Flight.Create(host))
        {
            flight.Connect(Flight.Snapshot(tile), target, f =>
            {
                var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);
                var showTarget = f.Progress >= 0.5;
                f.A.Opacity = showTarget ? 0 : 1;
                f.B.Opacity = showTarget ? 1 : 0;
                (showTarget ? f.B : f.A).Place(rect);
            });

            await flight.PrepareAsync();
            targetHost.Opacity = 1;

            // Frame 0: green snapshot aligned at (50, 50); target area still white (no flash of full B!).
            AssertColorClose(SolidGreen, SampleRenderedPixel(win.Window, 50, 50));
            AssertColorClose(Colors.White, SampleRenderedPixel(win.Window, 250, 130));

            // At t = 0.45: green snapshot has escaped ScrollViewer's (20..100, 20..100) clip!
            flight.Seek(0.45);
            var midRect = Flight.Lerp(new Rect(20, 20, 60, 60), new Rect(200, 80, 100, 100), 0.45);
            AssertColorClose(SolidGreen, SampleRenderedPixel(win.Window, (int)midRect.Center.X, (int)midRect.Center.Y));
            // Original tile position is empty (hidden in place while snapshot flies).
            AssertColorClose(Colors.White, SampleRenderedPixel(win.Window, 35, 35));

            // At t = 1.0: Live target B is at (250, 130), green snapshot hidden.
            flight.Seek(1.0);
            AssertColorClose(SolidBlue, SampleRenderedPixel(win.Window, 250, 130));
        }

        AssertColorClose(SolidBlue, SampleRenderedPixel(win.Window, 250, 130));
        AssertColorClose(SolidGreen, SampleRenderedPixel(win.Window, 50, 50));
    });

    [Fact]
    public Task ExplicitOverlaySandwichesSnapshotBelowSiblingTopBarWhereasAdornerDrawsAbove() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Grid { Width = 300, Height = 200, Background = Brushes.White };

        var contentLayer = new Canvas();
        var a = new Border { Width = 60, Height = 60, Background = new SolidColorBrush(SolidRed) };
        Canvas.SetLeft(a, 20); Canvas.SetTop(a, 100);
        var b = new Border { Width = 60, Height = 60, Background = new SolidColorBrush(SolidBlue) };
        Canvas.SetLeft(b, 120); Canvas.SetTop(b, 10);
        contentLayer.Children.Add(a);
        contentLayer.Children.Add(b);

        var sandwichedOverlay = new Panel { IsHitTestVisible = false };
        var topBar = new Border
        {
            Height = 50,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Background = new SolidColorBrush(SolidYellow),
        };

        host.Children.Add(contentLayer);
        host.Children.Add(sandwichedOverlay);
        host.Children.Add(topBar);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 300, 200);

        // 1. Explicit overlay sandwiched below topBar: moving red snapshot under topBar stays yellow at (150, 25).
        using (var sandwichedFlight = Flight.Create(host, sandwichedOverlay))
        {
            sandwichedFlight.Connect(Flight.Snapshot(a), b, Shuttles.MoveA());
            await sandwichedFlight.PrepareAsync();
            sandwichedFlight.Seek(1.0);
            AssertColorClose(SolidYellow, SampleRenderedPixel(win.Window, 150, 25));
            // Lower part of snapshot (y = 55..70) peeks out below topBar (height 50) as red.
            AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 150, 60));
        }

        // 2. Default AdornerLayer draws above topBar: pixel at (150, 25) is now red.
        using (var adornerFlight = Flight.Create(host))
        {
            adornerFlight.Connect(Flight.Snapshot(a), b, Shuttles.MoveA());
            await adornerFlight.PrepareAsync();
            adornerFlight.Seek(1.0);
            AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 150, 25));
        }
    });

    [Fact]
    public Task SnapshotRespectsRasterScaleOverrideAndClampsMaxPixelEdge() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 600, Height = 200 };
        var small = new Border { Width = 50, Height = 40, Background = Brushes.Red };
        var huge = new Border { Width = 5000, Height = 100, Background = Brushes.Blue };
        host.Children.Add(small);
        host.Children.Add(huge);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 600, 200);

        using var scaled = FlightSnapshot.Capture(small, win.Window, rasterScaleOverride: 2.0);
        Assert.Equal(new PixelSize(100, 80), scaled.Bitmap!.PixelSize);
        Assert.Equal(new Size(50, 40), scaled.LogicalSize);

        using var clamped = FlightSnapshot.Capture(huge, win.Window, rasterScaleOverride: 2.0);
        Assert.Equal(FlightSnapshot.MaxPixelEdge, clamped.Bitmap!.PixelSize.Width);
        Assert.InRange(clamped.Bitmap.PixelSize.Height, 1, FlightSnapshot.MaxPixelEdge);
        Assert.Equal(new Size(5000, 100), clamped.LogicalSize);
    });

    [Fact]
    public Task OverlayZIndexDynamicallyReordersOverlappingSnapshots() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 240, Height = 160, Background = Brushes.White };
        var a = new Border { Width = 80, Height = 80, Background = new SolidColorBrush(SolidRed) };
        Canvas.SetLeft(a, 20); Canvas.SetTop(a, 40);
        var b = new Border { Width = 80, Height = 80, Background = new SolidColorBrush(SolidBlue) };
        Canvas.SetLeft(b, 140); Canvas.SetTop(b, 40);
        host.Children.Add(a);
        host.Children.Add(b);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 240, 160);
        using var flight = Flight.Create(host);
        flight.Connect(Flight.Snapshot(a), Flight.Snapshot(b), f =>
        {
            var centerRect = new Rect(80, 40, 80, 80);
            f.A.Place(centerRect);
            f.B.Place(centerRect);
            // Swap overlay Z-order across midpoint: A on top before 0.5, B on top at/after 0.5.
            f.A.ZIndex = f.Progress < 0.5 ? 2 : 1;
            f.B.ZIndex = f.Progress < 0.5 ? 1 : 2;
        });

        await flight.PrepareAsync();

        flight.Seek(0.25);
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 120, 80));

        flight.Seek(0.75);
        AssertColorClose(SolidBlue, SampleRenderedPixel(win.Window, 120, 80));

        // Seeking back restores A on top (pure-function ZIndex reset).
        flight.Seek(0.25);
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 120, 80));
    });

    [Theory]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public Task HighDpiSnapshotDrawsFullCardWithoutCroppingToTopLeftQuadrant(double rasterScale) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 300, Height = 200, Background = Brushes.White };

        // 4 distinct quadrants so any DPI sourceRect crop is immediately caught at the other 3 quadrants.
        var card = new Grid
        {
            Width = 80,
            Height = 80,
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*,*"),
        };
        var tl = new Border { Background = new SolidColorBrush(SolidRed) };
        var tr = new Border { Background = new SolidColorBrush(SolidGreen) };
        var bl = new Border { Background = new SolidColorBrush(SolidBlue) };
        var br = new Border { Background = new SolidColorBrush(SolidYellow) };
        Grid.SetColumn(tr, 1);
        Grid.SetRow(bl, 1);
        Grid.SetRow(br, 1); Grid.SetColumn(br, 1);
        card.Children.Add(tl);
        card.Children.Add(tr);
        card.Children.Add(bl);
        card.Children.Add(br);
        Canvas.SetLeft(card, 20);
        Canvas.SetTop(card, 20);

        var target = new Border { Width = 80, Height = 80, Opacity = 0 };
        Canvas.SetLeft(target, 160);
        Canvas.SetTop(target, 60);

        host.Children.Add(card);
        host.Children.Add(target);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 300, 200);
        using var flight = Flight.Create(host);
        flight.Connect(Flight.Snapshot(card, rasterScale: rasterScale), target, Shuttles.MoveA());

        await flight.PrepareAsync();
        flight.Seek(1.0);

        // Snapshot rendered at target (160..240, 60..140) must show all 4 quadrants uncropped.
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 180, 80));
        AssertColorClose(SolidGreen, SampleRenderedPixel(win.Window, 220, 80));
        AssertColorClose(SolidBlue, SampleRenderedPixel(win.Window, 180, 120));
        AssertColorClose(SolidYellow, SampleRenderedPixel(win.Window, 220, 120));
    });

    [Theory]
    [InlineData("render")]
    [InlineData("mount")]
    [InlineData("dispose")]
    public Task PreparationFailureReleasesEvenUnmountedSnapshots(string failure) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 300, Height = 200 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new CaptureProbe { Width = 40, Height = 40 };
        var c = new Border { Width = 40, Height = 40 };
        var d = new Border { Width = 40, Height = 40 };
        var plane = new Panel { Width = 300, Height = 200 };
        host.Children.AddRange([a, b, c, d, plane]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host, plane);
        flight.Connect(Flight.Snapshot(a), Flight.Snapshot(b), Shuttles.MoveA());
        flight.Connect(Flight.Snapshot(c), d, Shuttles.MoveB());

        // Observe creation before any snapshots have been mounted, including the last one.
        var snapshots = new List<FlightSnapshotVisual>();
        var otherParent = new Panel();
        using var watch = Control.IsHitTestVisibleProperty.Changed.AddClassHandler<FlightSnapshotVisual>((snapshot, _) =>
        {
            snapshots.Add(snapshot);
            if (failure == "mount" && snapshots.Count == 2)
                otherParent.Children.Add(snapshot);
        });
        if (failure == "dispose")
            b.OnCapture = flight.Dispose;
        if (failure == "render")
            b.OnCapture = () => throw new InvalidOperationException("capture failed");

        if (failure == "dispose")
            await Assert.ThrowsAsync<ObjectDisposedException>(() => flight.PrepareAsync());
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => flight.PrepareAsync());
            if (failure == "render") Assert.Equal("capture failed", error.InnerException?.Message);
            else Assert.Contains("already attached", error.Message);
        }

        Assert.Equal(failure switch { "render" => 1, "dispose" => 2, _ => 3 }, snapshots.Count);
        Assert.All(snapshots, snapshot => Assert.Null(snapshot.Bitmap));
        Assert.Empty(plane.Children);
        Assert.Equal(1, a.Opacity);
        Assert.Equal(1, b.Opacity);
        Assert.Equal(1, c.Opacity);
    });

    private sealed class CaptureProbe : Control
    {
        public Action? OnCapture { get; set; }
        public override void Render(DrawingContext context) => OnCapture?.Invoke();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ResizedSnapshotFillsRestingAndDestinationRects(bool snapshotAtA) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 300, Height = 200, Background = Brushes.White };
        var source = new Border { Width = 40, Height = 40, Background = new SolidColorBrush(SolidRed) };
        var other = new Border { Width = 80, Height = 80 };
        Canvas.SetLeft(other, 160);
        host.Children.AddRange([source, other]);
        using var win = FlightGeometryTest.CreateWindow(frames, host, 300, 200);
        using var flight = Flight.Create(host);
        void Sample(FlightFrame f)
        {
            var layer = snapshotAtA ? f.A : f.B;
            if (f.Progress == 1) layer.Place((snapshotAtA ? f.B : f.A).Bounds);
            if (f.Progress == 0.5) layer.Transform = Matrix.CreateTranslation(90, 0);
        }
        if (snapshotAtA) flight.Connect(Flight.Snapshot(source), other, Sample);
        else flight.Connect(other, Flight.Snapshot(source), Sample);
        await flight.PrepareAsync();
        source.Width = 80;
        source.Background = Brushes.Blue;
        win.UpdateLayout();
        flight.Seek(0);
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 75, 35));
        flight.Seek(0.5);
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 125, 35));
        AssertColorClose(Colors.White, SampleRenderedPixel(win.Window, 135, 35));
        flight.Seek(1);
        AssertColorClose(SolidRed, SampleRenderedPixel(win.Window, 235, 75));
        AssertColorClose(Colors.White, SampleRenderedPixel(win.Window, 245, 75));
    });

    private static Color SampleRenderedPixel(Visual root, int x, int y)
    {
        Dispatcher.UIThread.RunJobs();
        if (root is Layoutable layoutable) layoutable.UpdateLayout();

        var size = root.Bounds.Size;
        var pixelSize = new PixelSize(Math.Max(1, (int)Math.Ceiling(size.Width)), Math.Max(1, (int)Math.Ceiling(size.Height)));
        using var rtb = new RenderTargetBitmap(pixelSize, new Vector(96, 96));
        rtb.Render(root);
        return SampleBitmapPixel(rtb, x, y);
    }

    private static Color SampleBitmapPixel(RenderTargetBitmap bitmap, int x, int y)
    {
        var stride = bitmap.PixelSize.Width * 4;
        var buffer = new byte[stride * bitmap.PixelSize.Height];
        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(
                new PixelRect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height),
                handle.AddrOfPinnedObject(),
                buffer.Length,
                stride);
        }
        finally
        {
            handle.Free();
        }

        // Avalonia Skia RenderTargetBitmap stores premultiplied BGRA8888 by default on Linux/Windows.
        var offset = y * stride + x * 4;
        var b = buffer[offset];
        var g = buffer[offset + 1];
        var r = buffer[offset + 2];
        var a = buffer[offset + 3];
        return Color.FromArgb(a, r, g, b);
    }

    private static void AssertColorClose(Color expected, Color actual, int tolerance = 3)
    {
        Assert.InRange(Math.Abs(expected.A - actual.A), 0, tolerance);
        Assert.InRange(Math.Abs(expected.R - actual.R), 0, tolerance);
        Assert.InRange(Math.Abs(expected.G - actual.G), 0, tolerance);
        Assert.InRange(Math.Abs(expected.B - actual.B), 0, tolerance);
    }
}
