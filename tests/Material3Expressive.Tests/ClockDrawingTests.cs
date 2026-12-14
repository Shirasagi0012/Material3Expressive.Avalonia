using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Tests;

public class ClockDrawingTests
{
    [AvaloniaTheory]
    [InlineData(1, 1, 0)]
    [InlineData(.5, 1, 127)]
    [InlineData(1, .5, 127)]
    [InlineData(.5, .5, 191)]
    public void SelectorTrackHonorsBrushAndAncestorOpacity(double brushOpacity, double parentOpacity, int expected)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var parent = new Border { Background = Brushes.White, Child = picker, Opacity = parentOpacity };
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = parent }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White; dial.SelectorBrush = new SolidColorBrush(Colors.Black, brushOpacity);
            Assert.Equal((expected, expected, expected), Pixel(window, dial, new Point(128, 90)));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void IdleSelectorRepaintsForMutableBrushReplacementAndTrackWidth()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var brush = new SolidColorBrush(Colors.Black); dial.DialBrush = Brushes.White; dial.SelectorBrush = brush;
            Assert.Equal((0, 0, 0), Pixel(window, dial, new Point(128, 90)));
            brush.Opacity = .5;
            Assert.Equal((127, 127, 127), Pixel(window, dial, new Point(128, 90)));
            brush.Color = Colors.Red;
            Assert.Equal((255, 127, 127), Pixel(window, dial, new Point(128, 90)));
            dial.SelectorBrush = Brushes.Blue;
            Assert.Equal((0, 0, 255), Pixel(window, dial, new Point(128, 90)));
            Assert.Equal((255, 255, 255), Pixel(window, dial, new Point(131, 90)));
            dial.TrackWidth = 8;
            Assert.Equal((0, 0, 255), Pixel(window, dial, new Point(131, 90)));
            dial.SelectorBrush = Brushes.Transparent; dial.SelectedTextBrush = Brushes.Lime;
            Assert.Equal((0, 255, 0), Pixel(window, dial, new Point(140, 27)));
            dial.SelectedTextBrush = Brushes.Blue;
            Assert.Equal((0, 0, 255), Pixel(window, dial, new Point(140, 27)));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void ResourceGradientSpansTheDialAndMutableStopsRepaintWhileIdle(double scale)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var brush = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft, EndPoint = new(0, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)]
        };
        picker.Resources[Comp.TimePicker.ClockDialSelectorHandleContainerColor] = brush;
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            window.SetRenderScaling(scale);
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White;
            dial.TrackWidth = 8;
            Assert.Same(brush, dial.SelectorBrush);
            var handle = Pixel(window, dial, new(140, 27));
            var track = Pixel(window, dial, new(128, 90));
            var dot = Pixel(window, dial, new(128, 130));
            Assert.InRange(handle.R, 225, 230);
            Assert.InRange(track.R, 162, 167);
            Assert.InRange(dot.R, 122, 128);
            Assert.Equal((255, 255, 255), Pixel(window, dial, new(142, 90)));
            brush.GradientStops[0].Color = Colors.Blue;
            Assert.Equal((0, 0, 255), Pixel(window, dial, new(128, 90)));
            brush.GradientStops[1] = new GradientStop(Colors.Lime, .25);
            Assert.Equal((0, 255, 0), Pixel(window, dial, new(128, 90)));
            brush.Opacity = .5;
            var faded = Pixel(window, dial, new(128, 90));
            Assert.InRange(faded.R, 127, 128);
            Assert.Equal(255, faded.G);
            Assert.Equal(faded.R, faded.B);
            picker.Resources[Comp.TimePicker.ClockDialSelectorHandleContainerColor] = Colors.Red;
            Assert.Equal((255, 0, 0), Pixel(window, dial, new(128, 90)));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SelectedTextGradientFillsOnlyTheClearedHandleBehindTheTrack()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var brush = new RadialGradientBrush
        {
            GradientStops = [new GradientStop(Colors.Lime, 0), new GradientStop(Colors.Lime, 1)]
        };
        picker.Resources[Comp.TimePicker.ClockDialSelectedLabelTextColor] = brush;
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White;
            dial.SelectorBrush = Brushes.Transparent;
            Assert.Same(brush, dial.SelectedTextBrush);
            Assert.Equal((0, 255, 0), Pixel(window, dial, new(140, 27)));
            Assert.Equal((255, 255, 255), Pixel(window, dial, new(128, 90)));
            brush.GradientStops = [new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Blue, 1)];
            Assert.Equal((0, 0, 255), Pixel(window, dial, new(140, 27)));
            dial.SelectorBrush = Brushes.Red;
            Assert.Equal((255, 0, 0), Pixel(window, dial, new(140, 27)));
            Assert.Equal((255, 0, 0), Pixel(window, dial, new(128, 90)));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FlatGradientsPreserveBothTheHandleInkAndTheNumberCutout()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.SelectorBrush = Brushes.Black;
            dial.SelectedTextBrush = Brushes.Red;
            var expected = Interior();
            Assert.Contains(expected, p => p.R == 0);
            Assert.Contains(expected, p => p.R > 240);
            dial.SelectorBrush = Pattern(Colors.Black);
            dial.SelectedTextBrush = Pattern(Colors.Red);
            Assert.Equal(expected, Interior());

            (int R, int G, int B)[] Interior()
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var origin = dial.TranslatePoint(new Point(116, 18), window)!.Value;
                using var frame = window.CaptureRenderedFrame()!;
                return Enumerable.Range(0, 24 * 20).Select(i =>
                    RenderedPixels.PixelAt(frame, (int)origin.X + i % 24, (int)origin.Y + i / 24)).ToArray();
            }
        }
        finally { window.Close(); }

        static LinearGradientBrush Pattern(Color color) => new()
        {
            GradientStops = [new GradientStop(color, 0), new GradientStop(color, 1)]
        };
    }

    [AvaloniaFact]
    public void ChangingTheBrushSourceRerecordsTheIdleDial()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White;
            var brush = new DrawingBrush(Swatch(Brushes.Red));
            dial.SelectorBrush = brush;
            Assert.Equal((255, 0, 0), Pixel(window, dial, new(128, 90)));
            brush.Drawing = Swatch(Brushes.Blue);
            Assert.Equal((0, 0, 255), Pixel(window, dial, new(128, 90)));
            brush.Opacity = .5;
            Assert.InRange(Pixel(window, dial, new(128, 90)).R, 127, 128);
            dial.SelectorBrush = Brushes.Lime;
            brush.Drawing = Swatch(Brushes.Red);
            Assert.Equal((0, 255, 0), Pixel(window, dial, new(128, 90)));
        }
        finally { window.Close(); }

        static GeometryDrawing Swatch(IBrush fill) => new()
        {
            Brush = fill, Geometry = new RectangleGeometry(new Rect(0, 0, 24, 24))
        };
    }

    [AvaloniaFact]
    public void ImageAndVisualBrushesUseTheCurrentSourceOnly()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        using var image = new RenderTargetBitmap(new(8, 8));
        using (var paint = image.CreateDrawingContext())
            paint.FillRectangle(Brushes.Blue, new Rect(image.Size));
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = picker }, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White;
            dial.SelectorBrush = new ImageBrush(image);
            Assert.Equal((0, 0, 255), Pixel(window, dial, new(128, 90)));
            var brush = new VisualBrush(new Border { Width = 20, Height = 20, Background = Brushes.Lime });
            dial.SelectorBrush = brush;
            Assert.Equal((0, 255, 0), Pixel(window, dial, new(128, 90)));
            brush.Visual = new Border { Width = 20, Height = 20, Background = Brushes.Red };
            Assert.Equal((255, 0, 0), Pixel(window, dial, new(128, 90)));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PatternedTrackAppliesTheParentOpacityOnce(bool grouped)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = false };
        var pattern = new LinearGradientBrush
        {
            GradientStops = [new GradientStop(Colors.Black, 0), new GradientStop(Colors.Black, 1)]
        };
        // Compare against an ordinary native fill in the very same opacity group.
        var swatch = new Border
        {
            Background = pattern, Width = 16, Height = 16,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top
        };
        Grid.SetColumn(swatch, 1);
        var parent = new Grid
        {
            Background = Brushes.White, Children = { picker, swatch }, Opacity = .5,
            ColumnDefinitions = new ColumnDefinitions("*,32")
        };
        var host = new Border { Background = Brushes.White, Child = parent };
        RenderOptions.SetRequiresFullOpacityHandling(host, grouped);
        var window = DialogTests.Show(host, 600);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            dial.DialBrush = Brushes.White;
            dial.SelectorBrush = pattern;
            var reference = Pixel(window, swatch, new(8, 8));
            var ink = Pixel(window, dial, new(128, 90));
            Assert.Equal(reference, ink);
            Assert.Equal(grouped ? 126 : 128, reference.R);
            Assert.Equal(ink.R, ink.G);
            Assert.Equal(ink.R, ink.B);
        }
        finally { window.Close(); }
    }

    private static (int R, int G, int B) Pixel(Window window, Control dial, Point local)
    {
        Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
        var point = dial.TranslatePoint(local, window)!.Value;
        var scale = window.RenderScaling;
        using var frame = window.CaptureRenderedFrame()!;
        return RenderedPixels.PixelAt(frame, (int)(point.X * scale), (int)(point.Y * scale));
    }
}
