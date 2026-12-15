using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Baseline;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using MaterialSkiaShadow;
using Xunit;
using static Material3Expressive.Tests.RenderedPixels;

namespace Material3Expressive.Tests;

/// <summary>
/// Pixel-level probes for MaterialSurface's own paint. The headless app renders through the real
/// Skia backend (UseHeadlessDrawing = false), so these exercise Render — the shadow draw op and
/// the state-layer overlay exist nowhere else. The window is 160×160 white; the probe surface is
/// 100×50 centered, so it occupies x 30..130, y 55..105.
/// </summary>
public class MaterialSurfaceRenderTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenericOutline_FollowsBackgroundAndClipBeforeAnyResize(bool fillWithChild)
    {
        var surface = ProbeSurface();
        surface.Shape = new CutCornerShape { TopStart = new(24, RelativeUnit.Absolute) };
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(6);
        surface.Background = fillWithChild ? Brushes.Lime : Brushes.Blue;
        if (fillWithChild) surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        try
        {
            foreach (var rtl in new[] { false, true, false })
            {
                window.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                window.UpdateLayout();
                Assert.Equal(new Size(100, 50), surface.Bounds.Size);
                using var frame = window.CaptureRenderedFrame()!;
                int X(int x) => rtl ? 159 - x : x;
                // TopStart is cut along x+y=24 in surface coordinates. The diagonal
                // stroke moves with it, while TopEnd remains square.
                Assert.Equal((255, 255, 255), PixelAt(frame, X(32), 57));
                Assert.Equal((255, 0, 0), PixelAt(frame, X(43), 68));
                Assert.Equal((0, 0, 255), PixelAt(frame, X(116), 68));
                Assert.Equal((255, 0, 0), PixelAt(frame, X(127), 57));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitHairlineDrawsOnePixelAtZeroWidthAndSkipsNegativeWidths()
    {
        var outline = new SurfaceOutline
        {
            Width = 100, Height = 50, UseHairline = true, BorderBrush = Brushes.Red
        };
        var window = Show(outline);
        window.SetRenderScaling(2);
        window.UpdateLayout();
        try
        {
            using var zero = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 0, 0), PixelAt(zero, 160, 110));
            Assert.Equal((255, 255, 255), PixelAt(zero, 160, 111));
            outline.BorderThickness = new Thickness(-.1);
            using var negative = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 255, 255), PixelAt(negative, 160, 110));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OffsetOutline_TracksMutableGradientStopsOpacityAndReplacement()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft, EndPoint = new(1, 0, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Red, 1)]
        };
        var outline = new SurfaceOutline
        {
            Width = 100, Height = 50, BorderBrush = brush, BorderThickness = new Thickness(5),
            ShapePath = PathGeometry.Parse("M 10,5 L 90,5 L 90,45 L 10,45 Z")
        };
        var window = Show(outline);
        try
        {
            (int, int, int) Ink()
            {
                using var frame = window.CaptureRenderedFrame()!;
                return PixelAt(frame, 80, 62);
            }
            Assert.Equal((255, 0, 0), Ink());
            foreach (var stop in brush.GradientStops) stop.Color = Colors.Blue;
            Assert.Equal((0, 0, 255), Ink());
            brush.GradientStops = [new GradientStop(Colors.Lime, 0), new GradientStop(Colors.Lime, 1)];
            Assert.Equal((0, 255, 0), Ink());
            brush.Opacity = .5;
            var (r, g, b) = Ink();
            Assert.Equal(255, g);
            Assert.InRange(r, 127, 128);
            Assert.Equal(r, b);
            brush.Opacity = 1;
            brush.GradientStops.Insert(1, new GradientStop(Colors.Blue, 0.5));
            Assert.True(Ink().Item3 > 100);
            brush.GradientStops[1].Color = Colors.Red;
            Assert.True(Ink().Item1 > 100);
            brush.GradientStops.RemoveAt(1);
            Assert.Equal((0, 255, 0), Ink());
            var translation = new TranslateTransform();
            brush.Transform = translation;
            brush.GradientStops[0].Color = Colors.Blue;
            Assert.True(Ink().Item2 > 90);
            translation.X = 80;
            Assert.Equal((0, 0, 255), Ink());
            outline.BorderBrush = Brushes.Black;
            brush.Opacity = 0;
            Assert.Equal((0, 0, 0), Ink());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PhysicalPolygonBorder_KeepsItsRasterAcrossLayoutDirectionChanges()
    {
        var surface = ProbeSurface();
        surface.Width = 120;
        surface.Height = 64;
        surface.Shape = new RoundedPolygonShape(MaterialShapes.MaterialShapeCatalog.Fan, -25);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(1.1);
        var window = Show(surface);
        window.SetRenderScaling(4);
        try
        {
            byte[] Capture(FlowDirection direction)
            {
                window.FlowDirection = direction;
                window.UpdateLayout();
                using var frame = window.CaptureRenderedFrame()!;
                using var buffer = frame.Lock();
                var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
                Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
                return pixels;
            }
            var ltr = Capture(FlowDirection.LeftToRight);
            Assert.Contains((byte)0, ltr);
            Assert.Equal(ltr, Capture(FlowDirection.RightToLeft));
            Assert.Equal(ltr, Capture(FlowDirection.LeftToRight));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StaticAsymmetricCorners_NormalizeAgainstEachNewSize()
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(80, 40, 0, 0);
        var window = Show(surface);
        try
        {
            Assert.Equal(new CornerRadius(50, 40, 0, 0), surface.EffectiveCornerRadius);
            surface.Height = 30;
            window.UpdateLayout();
            Assert.Equal(new CornerRadius(30, 30, 0, 0), surface.EffectiveCornerRadius);
            surface.Height = 90;
            window.UpdateLayout();
            Assert.Equal(new CornerRadius(80, 40, 0, 0), surface.EffectiveCornerRadius);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void UniformOutline_RoundsUpPhysicalStrokeWithoutMovingContent()
    {
        var child = new Border();
        var surface = ProbeSurface();
        surface.Background = Brushes.White;
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(1.1);
        surface.CornerRadius = new CornerRadius(8);
        surface.Child = child;
        var window = Show(surface);
        window.SetRenderScaling(2);
        window.UpdateLayout();
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            // ceil(1.1dp * 2) = 3 physical pixels, entirely inside the outer rectangle.
            for (var y = 110; y < 113; y++) Assert.Equal((255, 0, 0), PixelAt(frame, 160, y));
            Assert.Equal((255, 255, 255), PixelAt(frame, 160, 113));
            Assert.Equal(new Size(100, 50), child.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(20)]
    [InlineData(21)]
    public void GenericBorderUsesPathBoundsForStrokeLimitAndFill(double layoutHeight)
    {
        var surface = ProbeSurface();
        surface.Shape = new OversizedShape();
        surface.Height = layoutHeight;
        surface.BorderThickness = new Thickness(13);
        surface.BorderBrush = Brushes.Red;
        var window = Show(surface);
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            var top = (int)surface.TranslatePoint(default, window)!.Value.Y;
            // Using the layout height instead would clamp to 10 px or fill the entire path.
            Assert.Equal((255, 0, 0), PixelAt(frame, 80, top + 12));
            Assert.Equal((255, 255, 255), PixelAt(frame, 80, top + 13));
        }
        finally { window.Close(); }
    }

    private sealed class OversizedShape : MaterialShape
    {
        public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density) =>
            PathGeometry.Parse("M8,0 L92,0 L92,50 L8,50 Z");
    }

    [AvaloniaFact]
    public void GenericBorderCacheGrowsWithCeiledPathBoundsAndReusesTheLargerBitmap()
    {
        using var cache = new PathBorderMask();
        PixelSize Draw(Rect bounds)
        {
            using var path = Material3Expressive.Foundation.Rendering.RoundedRectangleGeometry.ToSkiaPath(bounds, default, 1);
            var image = cache.Rasterize(path, 2);
            return new PixelSize(image.Width, image.Height);
        }
        var small = new Rect(10, 2, 20, 8);
        Assert.Equal(new PixelSize(20, 8), Draw(small));
        var expanded = Draw(new Rect(10, 2, 30.25, 11.5));
        Assert.Equal(new PixelSize(31, 12), expanded);
        Assert.Equal(expanded, Draw(small));
    }

    [AvaloniaFact]
    public void AsymmetricOutline_InsetsEachCornerAndKeepsContentSize()
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(24, 8, 0, 16);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(6);
        surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        window.SetRenderScaling(2);
        window.UpdateLayout();
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            Assert.Equal(new Size(100, 50), surface.Child.Bounds.Size);
            // Different outer corner cuts and a full-stroke inset, including a sharp corner.
            Assert.Equal((255, 255, 255), PixelAt(frame, 66, 116));
            Assert.Equal((255, 0, 0), PixelAt(frame, 254, 116));
            Assert.Equal((255, 0, 0), PixelAt(frame, 254, 204));
            Assert.Equal((255, 255, 255), PixelAt(frame, 66, 204));
            Assert.Equal((255, 0, 0), PixelAt(frame, 80, 130));
            Assert.Equal((0, 0, 255), PixelAt(frame, 86, 136));
            Assert.Equal((255, 0, 0), PixelAt(frame, 160, 121));
            Assert.Equal((0, 0, 255), PixelAt(frame, 160, 123));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModulatedPaintRepaintsAfterMutableBrushEdits(bool scrim)
    {
        var brush = new SolidColorBrush(Colors.Red);
        var surface = ProbeSurface();
        surface.StateLayerBrush = brush;
        ButtonSurfaceState.SetCheckedOverlayOpacity(surface, 0.5);
        ButtonSurfaceState.SetIsChecked(surface, true);
        var window = Show(scrim ? new DialogScrim { Background = brush, PaintOpacity = .5f } : surface);
        try
        {
            using var before = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 127, 127), PixelAt(before, 80, 80));
            brush.Color = Colors.Blue;
            using var after = window.CaptureRenderedFrame()!;
            Assert.Equal((127, 127, 255), PixelAt(after, 80, 80));
            brush.Opacity = .5;
            using var dim = window.CaptureRenderedFrame()!;
            Assert.Equal((191, 191, 255), PixelAt(dim, 80, 80));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AsymmetricRing_RasterFallbackRetainsInsetAndPhysicalStroke()
    {
        using var ring = new RoundedBorderDrawing(new Size(50, 24), new CornerRadius(16, 2, 8, 0),
            1.5f, 2, 1, Colors.Red, .5);
        using var image = ring.Rasterize();
        Assert.Equal(new Size(75, 36), image.Size);
        using var copy = new WriteableBitmap(image.PixelSize, image.Dpi,
            Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using var buffer = copy.Lock();
        image.CopyPixels(buffer);
        byte Alpha(int x, int y) => Marshal.ReadByte(buffer.Address + y * buffer.RowBytes + x * 4 + 3);
        Assert.Equal(0, Alpha(37, 0));
        Assert.Equal(127, Alpha(37, 1));
        Assert.Equal(127, Alpha(37, 2));
        Assert.Equal(0, Alpha(37, 3));
        Assert.Equal(0, Alpha(2, 2));
        Assert.Equal(127, Alpha(2, 33));
    }

    [AvaloniaFact]
    public void AsymmetricOutline_TracksMutableInkAndParentOpacityAtFractionalScale()
    {
        var brush = new SolidColorBrush(Colors.Red, 0.5);
        var outline = new SurfaceOutline
        {
            Width = 100, Height = 48,
            CornerRadius = new CornerRadius(20, 4, 8, 0),
            BorderThickness = new Thickness(1.1), BorderBrush = brush
        };
        var parent = new Grid { Opacity = 0.5, Children = { outline } };
        var window = Show(parent);
        window.SetRenderScaling(1.5);
        window.UpdateLayout();
        try
        {
            // The top edge starts at y=84 and covers ceil(1.1 * 1.5) pixels.
            using var translucent = window.CaptureRenderedFrame()!;
            for (var y = 84; y < 86; y++)
            {
                var (r, g, b) = PixelAt(translucent, 120, y);
                Assert.Equal(255, r);
                Assert.InRange(g, 190, 193);
                Assert.Equal(b, g);
            }
            Assert.Equal((255, 255, 255), PixelAt(translucent, 120, 86));
            brush.Color = Colors.Blue;
            brush.Opacity = 1;
            parent.Opacity = 1;
            using var opaque = window.CaptureRenderedFrame()!;
            Assert.Equal((0, 0, 255), PixelAt(opaque, 120, 85));
            Assert.Equal((255, 255, 255), PixelAt(opaque, 120, 86));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AsymmetricOutline_FillsShapeWhenStrokeConsumesInterior()
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(24, 8, 0, 16);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(30);
        surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 0, 0), PixelAt(frame, 80, 80));
            Assert.Equal((255, 0, 0), PixelAt(frame, 127, 102));
            Assert.Equal((255, 255, 255), PixelAt(frame, 33, 58));
            Assert.Equal(new Size(100, 50), surface.Child.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AsymmetricOutline_FollowsSurfaceDirectionIncludingNativeFallback(bool nonuniform)
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(24, 8, 0, 16);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = nonuniform ? new Thickness(6, 5, 7, 6) : new Thickness(6);
        surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        window.SetRenderScaling(2);
        try
        {
            foreach (var rtl in new[] { false, true, false })
            {
                window.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                window.UpdateLayout();
                using var frame = window.CaptureRenderedFrame()!;
                int X(int x) => rtl ? 319 - x : x;
                Assert.Equal((255, 255, 255), PixelAt(frame, X(66), 116));
                Assert.Equal((255, 0, 0), PixelAt(frame, X(250), 116));
                Assert.Equal((255, 0, 0), PixelAt(frame, X(254), 204));
                Assert.Equal((255, 255, 255), PixelAt(frame, X(66), 204));
                Assert.Equal((0, 0, 255), PixelAt(frame, X(160), 130));
                Assert.Equal(new Size(100, 50), surface.Child.Bounds.Size);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AsymmetricFeedback_FollowsSurfaceDirection(bool selectedOverlay)
    {
        using var clock = new MotionTestClockScope();
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(24, 0, 0, 0);
        surface.StateLayerBrush = Brushes.Red;
        surface.HoverStateLayerOpacity = 1;
        var button = new Button
        {
            Width = 100, Height = 50,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Template = new FuncControlTemplate<Button>((_, _) => surface),
        };
        MaterialInteraction.SetIsInteractive(button, true);
        var window = Show(button);
        try
        {
            if (selectedOverlay)
            {
                ButtonSurfaceState.SetCheckedOverlayOpacity(surface, 1);
                ButtonSurfaceState.SetIsChecked(surface, true);
            }
            else
            {
                var source = new MaterialInteractionSource();
                MaterialInteraction.GetOrCreate(button).ConnectSource(source);
                source.Emit(new MaterialInteractionEvent.HoverEnter());
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
            }
            foreach (var rtl in new[] { false, true, false })
            {
                window.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                window.UpdateLayout();
                using var frame = window.CaptureRenderedFrame()!;
                int X(int x) => rtl ? 159 - x : x;
                Assert.Equal((255, 255, 255), PixelAt(frame, X(33), 58));
                Assert.Equal((255, 0, 0), PixelAt(frame, X(126), 58));
                Assert.Equal((255, 0, 0), PixelAt(frame, 80, 80));
            }
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    // ToggleButton.kt drops non-positive animated widths before Foundation.border.
    // The fixed reference in toggle-button.static.stroke.zero confirms no hairline.
    [InlineData(0, true, 0)]
    [InlineData(0.25, true, 1)]
    [InlineData(0, false, 0)]
    [InlineData(1.1, true, 3)]
    public void AnimatedOutline_UsesRawWidthAndRadiusWithPhysicalStroke(double width, bool animated, int pixels)
    {
        using var clock = new MotionTestClockScope();
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(8);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(width);
        surface.Child = new Border { Background = Brushes.Blue };
        ButtonSurfaceState.SetAnimateBorder(surface, animated);
        var button = new Button
        {
            Width = 100, Height = 50,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Template = new FuncControlTemplate<Button>((_, _) => surface),
        };
        MaterialInteraction.SetIsInteractive(button, true);
        var window = Show(button);
        window.SetRenderScaling(2);
        window.UpdateLayout();
        try
        {
            var outline = surface.GetVisualChildren().OfType<SurfaceOutline>().Single();
            Assert.Equal(surface.EffectiveCornerRadius, outline.CornerRadius);
            Assert.Equal(animated ? (double)(float)width : width, outline.BorderThickness.Top);
            using var frame = window.CaptureRenderedFrame()!;
            for (var y = 110; y < 110 + pixels; y++) Assert.Equal((255, 0, 0), PixelAt(frame, 160, y));
            Assert.Equal((0, 0, 255), PixelAt(frame, 160, 110 + pixels));
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void AsymmetricOutline_OverlappingCornersFollowTheBackgroundContour()
    {
        var surface = ProbeSurface();
        surface.Width = 50;
        surface.CornerRadius = new CornerRadius(40, 40, 0, 0);
        surface.BorderBrush = Brushes.Red;
        surface.BorderThickness = new Thickness(6);
        surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            // Skia fits the two top radii to 25, so both background and border use that contour.
            Assert.Equal((255, 0, 0), PixelAt(frame, 63, 63));
            Assert.Equal((255, 255, 255), PixelAt(frame, 58, 58));
            Assert.Equal((0, 0, 255), PixelAt(frame, 80, 80));
            Assert.Equal((255, 0, 0), PixelAt(frame, 58, 102));
        }
        finally { window.Close(); }
    }

    private static Window Show(Control surface)
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(new MaterialResource
        {
            Children = { new ColorScheme(), new StateTokenSource(), new MotionTokenSource() },
        });
        var window = new MotionTestWindow()
        {
            Width = 160,
            Height = 160,
            Resources = resources,
            RequestedThemeVariant = ThemeVariant.Light,
            Background = Brushes.White,
        };
        window.Styles.Add(ComponentStyles.Load("Components/Surface/Surface.axaml"));
        window.Content = surface;
        window.Show();
        return window;
    }

    private static MaterialSurface ProbeSurface() => new()
    {
        Background = null, // Paint probes deliberately choose an empty fill over the themed default.
        Width = 100,
        Height = 50,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    [AvaloniaFact]
    public void Elevation_PaintsShadowBelowSurface()
    {
        var surface = ProbeSurface();
        surface.ShadowElevation = 12;
        surface.CornerRadius = new CornerRadius(8);
        surface.Background = Brushes.White;
        var window = Show(surface);

        using var frame = window.CaptureRenderedFrame()!;

        // The spot shadow is a ~1.03× copy of the occluder (light at top-center), so its hard
        // edge lands only a few px below the surface at elevation 12 — scan a strip just below
        // the bottom edge and take the darkest pixel.
        var darkest = Enumerable.Range(105, 10).Select(y => PixelAt(frame, 80, y).R).Min();
        Assert.True(darkest < 245, $"expected shadow darkening just below the surface, got R={darkest}");

        // Well outside the shadow's support (~48px at elevation 12), the window stays white.
        var away = PixelAt(frame, 8, 8);
        Assert.True(away.R > 245, $"expected white away from the shadow, got {away}");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedShadow_UpdatesLightingWhenOnlyTheViewportChanges(bool changeScale)
    {
        var surface = ProbeSurface();
        surface.Background = Brushes.White;
        var window = Show(new Border
        {
            Child = surface, Width = 160, Height = 160,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
        });
        try
        {
            surface.ShadowElevation = 24;
            using var first = window.CaptureRenderedFrame()!;
            var bounds = surface.Bounds;
            if (changeScale)
                window.SetRenderScaling(2);
            else
                window.Width = 720;
            window.UpdateLayout();
            using var resized = window.CaptureRenderedFrame()!;
            Assert.Equal(bounds, surface.Bounds);

            surface.InvalidateVisual();
            using var fresh = window.CaptureRenderedFrame()!;
            var scale = changeScale ? 2 : 1;
            var changed = false;
            for (var x = 8; x < 152; x++)
            {
                var expected = PixelAt(fresh, scale * x, scale * 110);
                changed |= PixelAt(first, x, 110) != expected;
                Assert.Equal(expected, PixelAt(resized, scale * x, scale * 110));
            }
            if (!changeScale) Assert.True(changed);
        }
        finally { window.Close(); }
    }

    private sealed class ViewportProbe : Control
    {
        public int Draws { get; private set; }
        public override void Render(DrawingContext context) => Draws++;
    }

    [AvaloniaFact]
    public void RetainedShadow_WatchesOnlyActiveTransformsAndReleasesTheOldWindowOnDetach()
    {
        var probe = new ViewportProbe { Width = 16, Height = 16 };
        Assert.Null(ComposeShadowRenderer.ObserveViewport(probe));
        var scale = new ScaleTransform(1, 1);
        var parent = new Border { Child = probe, RenderTransform = scale };
        var first = Show(parent);
        var second = Show(new Border());
        try
        {
            using var subscription = ComposeShadowRenderer.ObserveViewport(probe);
            Assert.NotNull(subscription);
            using var initial = first.CaptureRenderedFrame()!;
            var count = probe.Draws;
            scale.ScaleY = .25;
            using var resized = first.CaptureRenderedFrame()!;
            Assert.True(probe.Draws > count);

            var translation = new TranslateTransform();
            parent.RenderTransform = translation;
            using var replaced = first.CaptureRenderedFrame()!;
            count = probe.Draws;
            scale.ScaleY = .125;
            translation.X = 4;
            using var moved = first.CaptureRenderedFrame()!;
            Assert.Equal(count, probe.Draws);

            parent.Child = null;
            second.Content = probe;
            using var attached = second.CaptureRenderedFrame()!;
            count = probe.Draws;
            first.Width = 240;
            parent.RenderTransform = scale;
            using var changed = first.CaptureRenderedFrame()!;
            using var current = second.CaptureRenderedFrame()!;
            Assert.Equal(count, probe.Draws);
        }
        finally { first.Close(); second.Close(); }
    }

    [AvaloniaFact]
    public void RetainedShadow_ClearsProjectedPixelsNearTheBottomOfATallWindow()
    {
        var surface = ProbeSurface();
        surface.Background = Brushes.White;
        surface.ShadowElevation = 6;
        surface.VerticalAlignment = VerticalAlignment.Bottom;
        surface.Margin = new Thickness(0, 0, 0, 80);
        var window = Show(surface);
        try
        {
            window.Height = 1800;
            window.UpdateLayout();
            using var drawn = window.CaptureRenderedFrame()!;
            // At y=1720 the projected spot reaches beyond the old 4 * elevation limit.
            var y = (int)surface.Bounds.Bottom + 26;
            Assert.True(PixelAt(drawn, 80, y).R < 250);
            surface.ShadowElevation = 0;
            using var cleared = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 255, 255), PixelAt(cleared, 80, y));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedShadow_ClearsDeviceBlurUnderAScaledParent(bool changeAfterDraw)
    {
        var surface = ProbeSurface();
        surface.Background = Brushes.White;
        surface.ShadowElevation = 6;
        var transform = new ScaleTransform(.25, .25);
        var parent = new Border { Child = surface, RenderTransform = changeAfterDraw ? null : transform };
        var window = Show(parent);
        try
        {
            if (changeAfterDraw)
            {
                using var first = window.CaptureRenderedFrame()!;
                parent.RenderTransform = transform;
            }
            using var drawn = window.CaptureRenderedFrame()!;
            Assert.True(PixelAt(drawn, 80, 94).R < 255);
            surface.ShadowElevation = 0;
            using var cleared = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 255, 255), PixelAt(cleared, 80, 94));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ElevationZero_PaintsNoShadow()
    {
        var surface = ProbeSurface();
        surface.Background = Brushes.White;
        var window = Show(surface);

        using var frame = window.CaptureRenderedFrame()!;

        var below = PixelAt(frame, 80, 120);
        Assert.True(below.R > 245, $"expected no shadow at elevation 0, got {below}");
    }

    [AvaloniaFact]
    public void RoundedClip_ClipsChildContent()
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(25);
        surface.Child = new Border { Background = Brushes.Red };
        // No surface background: where the child is clipped away, the white window shows through.
        var window = Show(surface);

        using var frame = window.CaptureRenderedFrame()!;

        // Surface-local (3,3) sits deep inside the 25px corner cut.
        var corner = PixelAt(frame, 33, 58);
        Assert.True(corner.R > 240 && corner.G > 240 && corner.B > 240,
            $"expected the clipped corner to show the window, got {corner}");

        var center = PixelAt(frame, 80, 80);
        Assert.True(center.R > 200 && center.G < 60 && center.B < 60,
            $"expected the child to fill the center, got {center}");
    }

    [AvaloniaFact]
    public void Border_PaintsAboveFullSizeContentAndKeepsRoundedClip()
    {
        var surface = ProbeSurface();
        surface.CornerRadius = new CornerRadius(25);
        surface.BorderThickness = new Thickness(6);
        surface.BorderBrush = Brushes.Red;
        surface.Child = new Border { Background = Brushes.Blue };
        var window = Show(surface);
        try
        {
            using (var rounded = window.CaptureRenderedFrame()!)
            {
                Assert.Equal(new Size(100, 50), surface.Child.Bounds.Size);
                Assert.Equal((255, 0, 0), PixelAt(rounded, 80, 57));
                Assert.Equal((0, 0, 255), PixelAt(rounded, 80, 62));
                Assert.Equal((255, 255, 255), PixelAt(rounded, 33, 58));
                Assert.Equal((255, 255, 255), PixelAt(rounded, 80, 54));
            }

            surface.CornerRadius = default;
            surface.BorderBrush = Brushes.Lime;
            using var square = window.CaptureRenderedFrame()!;
            Assert.Equal((0, 255, 0), PixelAt(square, 33, 58));
            Assert.Equal((0, 255, 0), PixelAt(square, 80, 57));
            Assert.Equal((0, 0, 255), PixelAt(square, 80, 62));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ElevatedButton_HoverPaintsStateLayer()
    {
        using var clock = new MotionTestClockScope();
        var styles = new MaterialTheme();
        // The variant themes live in Button.axaml's own Styles.Resources, not in MaterialTheme's.
        var buttonStyles = ComponentStyles.Load("Components/Button/Button.axaml");
        var window = new MotionTestWindow()
        {
            Width = 200,
            Height = 140,
            RequestedThemeVariant = ThemeVariant.Light,
            Background = Brushes.White,
        };
        window.Styles.Add(styles);

        var button = new Button
        {
            Content = "OK",
            Theme = Assert.IsType<ControlTheme>(buttonStyles.Resources["MaterialElevatedButtonTheme"]),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        window.Content = button;
        window.Show();
        clock.SendFrame(TimeSpan.Zero);

        using var rest = window.CaptureRenderedFrame()!;

        var origin = button.TranslatePoint(default, window)!.Value;
        var cx = (int)(origin.X + button.Bounds.Width / 2);
        var cy = (int)(origin.Y + button.Bounds.Height / 2);

        var restCenter = PixelAt(rest, cx, cy);

        window.MouseMove(new Point(cx, cy), RawInputModifiers.None);
        Assert.True(button.IsPointerOver);
        // Drawing does not advance animation time. Give hover its first frame and let the
        // state-layer tween finish, instead of depending on wall time during a full test run.
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(200));
        using var hover = window.CaptureRenderedFrame()!;
        var hoverCenter = PixelAt(hover, cx, cy);

        // The hover state layer (content color at 0.08) darkens the container. The elevation
        // 1→2 shadow change is below pixel quantization at 100% scaling; the shadow render path
        // itself is pinned by the standalone-surface probes above.
        Assert.True(hoverCenter.R < restCenter.R,
            $"expected the hover state layer over the container: rest {restCenter} vs hover {hoverCenter}");
    }
}
