using Avalonia.VisualTree;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;

namespace ComposeAnimation.Test;

public class FlightGeometryTest
{
    [Fact]
    public void LerpExtrapolatesForSpringOvershootAndClampsNegativeDimensions()
    {
        var a = new Rect(10, 20, 100, 50);
        var b = new Rect(110, 120, 200, 150);

        var mid = Flight.Lerp(a, b, 0.5);
        AssertRectClose(new Rect(60, 70, 150, 100), mid);

        var over = Flight.Lerp(a, b, 1.1);
        AssertRectClose(new Rect(120, 130, 210, 160), over);

        var negativeWidth = Flight.Lerp(new Rect(0, 0, 100, 100), new Rect(50, 50, 10, 10), 2.0);
        Assert.Equal(0, negativeWidth.Width, 6);
        Assert.Equal(0, negativeWidth.Height, 6);
    }

    [Fact]
    public Task ViewboxAncestorScalingMapsLocalSizeToHostBoundsWithoutJitter() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };

        // Inner canvas is 100x100 placed inside a 200x200 Viewbox -> 2x scale in host coordinates.
        var innerCanvas = new Canvas { Width = 100, Height = 100 };
        var a = new Border { Width = 30, Height = 20, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 15);
        innerCanvas.Children.Add(a);

        var viewbox = new Viewbox { Width = 200, Height = 200, Stretch = Stretch.Uniform, Child = innerCanvas };
        Canvas.SetLeft(viewbox, 40);
        Canvas.SetTop(viewbox, 50);
        host.Children.Add(viewbox);

        var b = new Border { Width = 120, Height = 80, Background = Brushes.Blue };
        Canvas.SetLeft(b, 250);
        Canvas.SetTop(b, 180);
        host.Children.Add(b);

        using var win = CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        Rect recordedBoundsA = default;
        Size recordedSizeA = default;
        flight.Connect(a, b, f =>
        {
            recordedBoundsA = f.A.Bounds;
            recordedSizeA = f.A.Size;
            f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            f.B.Opacity = 0;
        });

        await flight.PrepareAsync();

        // Local size is 30x20; host bounds are 2x scaled at (40 + 10*2, 50 + 15*2, 30*2, 20*2) = (60, 80, 60, 40).
        Assert.Equal(new Size(30, 20), recordedSizeA);
        AssertRectClose(new Rect(60, 80, 60, 40), recordedBoundsA);

        // At progress 0, Place(f.A.Bounds) must land back on resting bounds -> RenderTransform == Identity.
        var rt0 = Assert.IsAssignableFrom<Transform>(a.RenderTransform).Value;
        AssertMatrixClose(Matrix.Identity, rt0);

        // At progress 1, local corners (0,0) and (30,20) must land on b's host rect (250, 180, 120, 80).
        flight.Seek(1.0);
        var actualA = VisualRectInHost(a, host);
        AssertRectClose(new Rect(250, 180, 120, 80), actualA);
    });

    [Fact]
    public Task ScrollViewerOffsetReflectedInBoundsAndLivePlacement() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };

        var stack = new StackPanel
        {
            Width = 120,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
        };
        var spacer = new Border { Height = 150 };
        var a = new Border { Width = 100, Height = 60, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, Background = Brushes.Green };
        var tail = new Border { Height = 300 };
        stack.Children.Add(spacer);
        stack.Children.Add(a);
        stack.Children.Add(tail);

        var scroll = new ScrollViewer { Width = 140, Height = 120, Content = stack };
        Canvas.SetLeft(scroll, 20);
        Canvas.SetTop(scroll, 30);
        host.Children.Add(scroll);

        var b = new Border { Width = 160, Height = 100, Background = Brushes.Orange };
        Canvas.SetLeft(b, 200);
        Canvas.SetTop(b, 100);
        host.Children.Add(b);

        using var win = CreateWindow(frames, host);
        scroll.Offset = new Vector(0, 100);
        win.UpdateLayout();

        using var flight = Flight.Create(host);
        Rect boundsA = default;
        flight.Connect(a, b, f =>
        {
            boundsA = f.A.Bounds;
            f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            f.B.Opacity = 0;
        });

        await flight.PrepareAsync();

        // Scroll offset 100 shifts y from 30 + 150 = 180 to 80.
        AssertRectClose(new Rect(20, 80, 100, 60), boundsA);

        flight.Seek(0.5);
        AssertRectClose(new Rect(110, 90, 130, 80), VisualRectInHost(a, host));
    });

    [Fact]
    public Task Live3DPerspectiveMatrixPreservesHomogeneousProjection() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 500, Height = 400 };

        var container = new Canvas { Width = 300, Height = 300 };
        Canvas.SetLeft(container, 50);
        Canvas.SetTop(container, 40);
        var a = new Border { Width = 100, Height = 80, Background = Brushes.Purple };
        Canvas.SetLeft(a, 30);
        Canvas.SetTop(a, 20);
        container.Children.Add(a);
        host.Children.Add(container);

        var b = new Border { Width = 200, Height = 160, Background = Brushes.Teal };
        Canvas.SetLeft(b, 220);
        Canvas.SetTop(b, 150);
        host.Children.Add(b);

        using var win = CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        Matrix expectedHostMatrix = default;
        flight.Connect(a, b, f =>
        {
            var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);
            var rot = new Rotate3DTransform(0, 45 * f.Progress, 0, 0, 0, 0, 500).Value;
            var sx = rect.Width / f.A.Size.Width;
            var sy = rect.Height / f.A.Size.Height;
            expectedHostMatrix =
                Matrix.CreateTranslation(-f.A.Size.Width / 2, -f.A.Size.Height / 2) *
                Matrix.CreateScale(sx, sy) *
                rot *
                Matrix.CreateTranslation(rect.Center.X, rect.Center.Y);
            f.A.Transform = expectedHostMatrix;
            f.B.Opacity = 0;
        });

        await flight.PrepareAsync();
        flight.Seek(0.6);

        // Verify the non-affine perspective components survive round-trip into host space.
        Assert.NotEqual(0, expectedHostMatrix.M13, 6);
        var actualLocalToHost = a.TransformToVisual(host)!.Value;
        AssertMatrixClose(expectedHostMatrix, actualLocalToHost, tolerance: 1e-4);

        // Check all 4 projected corners match point-for-point.
        Point[] corners = [new(0, 0), new(100, 0), new(100, 80), new(0, 80)];
        foreach (var corner in corners)
        {
            var expectedPt = corner.Transform(expectedHostMatrix);
            var actualPt = corner.Transform(actualLocalToHost);
            Assert.Equal(expectedPt.X, actualPt.X, 3);
            Assert.Equal(expectedPt.Y, actualPt.Y, 3);
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task SnapshotSizeRemainsFixedWhenItsEndpointIsResized(bool snapshotAtA) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var source = new Border { Width = 40, Height = 40 };
        var other = new Border { Width = 80, Height = 80 };
        var plane = new Panel { Width = 400, Height = 300 };
        Canvas.SetLeft(other, 220);
        host.Children.Add(source);
        host.Children.Add(other);
        host.Children.Add(plane);
        using var win = CreateWindow(frames, host);
        using var flight = Flight.Create(host, plane);
        FlightLayer? captured = null;
        void Sample(FlightFrame frame)
        {
            captured = snapshotAtA ? frame.A : frame.B;
            var target = snapshotAtA ? frame.B : frame.A;
            target.Opacity = 0;
            if (frame.Progress == 1) captured.Place(target.Bounds);
        }
        if (snapshotAtA) flight.Connect(Flight.Snapshot(source), other, Sample);
        else flight.Connect(other, Flight.Snapshot(source), Sample);
        await flight.PrepareAsync();
        var snapshot = Assert.Single(plane.GetVisualDescendants().OfType<FlightSnapshotVisual>());
        var bitmap = snapshot.Bitmap;
        source.Width = 80;
        win.UpdateLayout();
        flight.Seek(0);
        Assert.Equal(new Size(40, 40), captured!.Size);
        AssertRectClose(new Rect(0, 0, 80, 40), captured.Bounds);
        AssertRectClose(captured.Bounds, VisualRectInHost(snapshot, host));
        flight.RefreshBounds();
        flight.Seek(1);
        flight.RefreshBounds();
        AssertRectClose(new Rect(220, 0, 80, 80), VisualRectInHost(snapshot, host));
        Assert.Same(bitmap, snapshot.Bitmap);
    });

    [Fact]
    public Task RefreshBoundsExcludesFlightTransformAndDoesNotAccumulate() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };

        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 20);
        var b = new Border { Width = 120, Height = 100, Background = Brushes.Blue };
        Canvas.SetLeft(b, 200);
        Canvas.SetTop(b, 120);
        host.Children.Add(a);
        host.Children.Add(b);

        using var win = CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        Rect lastBoundsA = default;
        Rect lastBoundsB = default;
        flight.Connect(a, b, f =>
        {
            lastBoundsA = f.A.Bounds;
            lastBoundsB = f.B.Bounds;
            f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            f.B.Opacity = 0;
        });

        await flight.PrepareAsync();
        flight.Seek(0.5);
        AssertRectClose(new Rect(10, 20, 60, 60), lastBoundsA);

        // Repeated RefreshBounds while A has a large Flight RenderTransform must never accumulate.
        for (var i = 0; i < 5; i++)
        {
            flight.RefreshBounds();
            AssertRectClose(new Rect(10, 20, 60, 60), lastBoundsA);
            AssertRectClose(new Rect(200, 120, 120, 100), lastBoundsB);
        }

        // Now genuinely move B in layout -> dirty refresh picks up the new resting bounds cleanly.
        Canvas.SetLeft(b, 260);
        Canvas.SetTop(b, 160);
        win.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        flight.Seek(1.0);
        AssertRectClose(new Rect(260, 160, 120, 100), lastBoundsB);
        AssertRectClose(new Rect(260, 160, 120, 100), VisualRectInHost(a, host));
    });

    [Fact]
    public Task ContextMeasureBoundsReadsChildControlsExcludingFlightTransform() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };

        var innerTitle = new Border { Width = 80, Height = 20, Margin = new Thickness(10, 15, 0, 0), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
        var cardA = new Border { Width = 120, Height = 80, Child = innerTitle };
        Canvas.SetLeft(cardA, 30);
        Canvas.SetTop(cardA, 40);

        var cardB = new Border { Width = 200, Height = 160 };
        Canvas.SetLeft(cardB, 180);
        Canvas.SetTop(cardB, 100);
        host.Children.Add(cardA);
        host.Children.Add(cardB);

        using var win = CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        Rect measuredAtSetup = default;
        Rect measuredDuringFlight = default;
        flight.Connect(cardA, cardB, Shuttles.Create(ctx =>
        {
            measuredAtSetup = ctx.MeasureBounds(innerTitle);
            return f =>
            {
                f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
                measuredDuringFlight = ctx.MeasureBounds(innerTitle);
            };
        }));

        await flight.PrepareAsync();
        flight.Seek(0.75);

        AssertRectClose(new Rect(40, 55, 80, 20), measuredAtSetup);
        AssertRectClose(new Rect(40, 55, 80, 20), measuredDuringFlight);
    });

    internal static TestWindowHandle CreateWindow(ManualFrameSource frames, Control content, double width = 500, double height = 400)
    {
        var window = new AnimationTestWindow(frames) { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return new TestWindowHandle(window);
    }

    internal static Rect VisualRectInHost(Visual visual, Visual host)
    {
        var m = visual.TransformToVisual(host) ?? throw new InvalidOperationException("Visual cannot map to host.");
        return new Rect(visual.Bounds.Size).TransformToAABB(m);
    }

    internal static void AssertRectClose(Rect expected, Rect actual, double tolerance = 1e-2)
    {
        Assert.InRange(Math.Abs(expected.X - actual.X), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Y - actual.Y), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Width - actual.Width), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Height - actual.Height), 0, tolerance);
    }

    internal static void AssertMatrixClose(Matrix expected, Matrix actual, double tolerance = 1e-4)
    {
        Assert.InRange(Math.Abs(expected.M11 - actual.M11), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M12 - actual.M12), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M13 - actual.M13), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M21 - actual.M21), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M22 - actual.M22), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M23 - actual.M23), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M31 - actual.M31), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M32 - actual.M32), 0, tolerance);
        Assert.InRange(Math.Abs(expected.M33 - actual.M33), 0, tolerance);
    }

    internal sealed class TestWindowHandle(AnimationTestWindow window) : IDisposable
    {
        internal AnimationTestWindow Window => window;
        internal void UpdateLayout()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        public void Dispose()
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
