using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Styles;
using SkiaSharp;
using Xunit;
using Path = Avalonia.Controls.Shapes.Path;

namespace Material3Expressive.Tests;

public sealed class NativePathIconThemeTests
{
    private const string Rectangle = "M 0.25,0.5 H 1.25 V 1 H 0.25 Z";

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void MaterialOnly_PaintsCenteredGeometryAndUpdatesDataAndInheritedColor(double scale)
    {
        var icon = new PathIcon { Data = Geometry.Parse(Rectangle) };
        var window = Show(icon, scale);
        try
        {
            var light = window.Foreground;
            using (var frame = Capture(window))
            {
                Assert.Equal(PixelColor(light), Pixel(frame, icon, window, 19, 15));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 12, 3));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 12, 21));
            }
            Assert.Equal(new Size(24, 24), icon.DesiredSize);
            Assert.Equal(new Size(24, 24), icon.Bounds.Size);
            Assert.False(icon.Focusable);
            var path = Assert.Single(icon.GetVisualDescendants().OfType<Path>());
            Assert.Same(icon.Data, path.Data);
            Assert.Same(icon.Foreground, path.Fill);

            window.RequestedThemeVariant = ThemeVariant.Dark;
            using (var frame = Capture(window))
            {
                Assert.NotEqual(PixelColor(light), PixelColor(window.Foreground));
                Assert.Equal(PixelColor(window.Foreground), Pixel(frame, icon, window, 19, 15));
            }

            // Keep the same geometry size to exercise repaint without a change in layout size.
            icon.Data = Geometry.Parse("M -0.5,0.125 H 0.5 L -0.5,0.625 Z");
            using (var frame = Capture(window))
            {
                Assert.Same(path, Assert.Single(icon.GetVisualDescendants().OfType<Path>()));
                Assert.Same(icon.Data, path.Data);
                Assert.Equal(PixelColor(window.Foreground), Pixel(frame, icon, window, 5, 9));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 19, 15));
            }

            icon.Foreground = Brushes.Lime;
            using (var frame = Capture(window))
                Assert.Equal(PixelColor(Brushes.Lime), Pixel(frame, icon, window, 5, 9));

            foreach (var data in new Geometry?[] { null, new StreamGeometry() })
            {
                icon.Data = data;
                using var frame = Capture(window);
                Assert.Equal(new Size(24, 24), icon.DesiredSize);
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 5, 9));
            }

            icon.Data = Geometry.Parse(Rectangle);
            icon.ClearValue(PathIcon.ForegroundProperty);
            using (var frame = Capture(window))
                Assert.Equal(PixelColor(window.Foreground), Pixel(frame, icon, window, 19, 15));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LocalWidthAndHeightOverrideTheirAxesAndKeepUniformFit()
    {
        var icon = new PathIcon { Data = Geometry.Parse(Rectangle), Width = 40 };
        var window = Show(icon);
        try
        {
            Assert.Equal(new Size(40, 24), icon.DesiredSize);
            using (var frame = Capture(window))
            {
                Assert.Equal(PixelColor(icon.Foreground), Pixel(frame, icon, window, 5, 12));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 20, 0));
            }

            icon.ClearValue(PathIcon.WidthProperty);
            icon.Height = 32;
            using (var frame = Capture(window))
            {
                Assert.Equal(new Size(24, 32), icon.DesiredSize);
                Assert.Equal(PixelColor(icon.Foreground), Pixel(frame, icon, window, 12, 16));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 12, 8));
                Assert.Equal(PixelColor(window.Background), Pixel(frame, icon, window, 12, 24));
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ButtonContent_PaintsWithButtonForegroundAndAllowsClickThroughTheGlyph()
    {
        var icon = new PathIcon { Data = Geometry.Parse(Rectangle) };
        var button = new Button { Content = icon, Foreground = Brushes.Lime };
        var clicks = 0;
        button.Click += (_, _) => clicks++;
        var window = Show(button);
        try
        {
            using var frame = Capture(window);
            Assert.Equal(PixelColor(button.Foreground), Pixel(frame, icon, window, 12, 12));
            var center = icon.TranslatePoint(new Point(12, 12), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal(1, clicks);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void MixedThemeOrder_UsesLastImplicitThemeAndRespectsExplicitTheme(bool materialLast, double expectedSize)
    {
        var implicitIcon = new PathIcon { Data = Geometry.Parse(Rectangle) };
        var explicitIcon = new PathIcon { Data = Geometry.Parse(Rectangle) };
        var fluent = new FluentTheme();
        Assert.True(fluent.TryGetResource(typeof(PathIcon), ThemeVariant.Light, out var resource));
        explicitIcon.Theme = Assert.IsType<ControlTheme>(resource);
        var material = new MaterialTheme();
        var stack = new StackPanel { Children = { implicitIcon, explicitIcon } };
        var window = Show(stack, 1, materialLast ? [fluent, material] : [material, fluent]);
        try
        {
            Assert.Equal(new Size(expectedSize, expectedSize), implicitIcon.DesiredSize);
            Assert.Equal(new Size(20, 20), explicitIcon.DesiredSize);
            Assert.Equal(!materialLast, ReferenceEquals(implicitIcon.Template, explicitIcon.Template));
        }
        finally
        {
            window.Close();
        }
    }

    private static Window Show(Control content, double scale = 1, IStyle[]? themes = null)
    {
        var window = new MotionTestWindow { Width = 120, Height = 100, RequestedThemeVariant = ThemeVariant.Light };
        foreach (var theme in themes ?? [new MaterialTheme()])
            window.Styles.Add(theme);
        window.Content = content;
        window.SetRenderScaling(scale);
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static SKBitmap Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static SKColor Pixel(SKBitmap frame, Control control, Window window, double x, double y)
    {
        var point = control.TranslatePoint(new Point(x, y), window)!.Value;
        return frame.GetPixel((int)(point.X * window.RenderScaling), (int)(point.Y * window.RenderScaling));
    }

    private static SKColor PixelColor(IBrush? brush)
    {
        var color = Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
        return new SKColor(color.R, color.G, color.B, color.A);
    }
}
