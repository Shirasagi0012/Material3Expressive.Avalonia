using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using SmoothScroll.Avalonia.Controls;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class MultiAspectCarouselTests
{
    [Theory]
    [InlineData(100, 100, -40, 30, 100, 10, 75)]
    [InlineData(100, 100, 240, 0, 70, -10, 75)]
    [InlineData(100, 100, 100, 0, 100, 0, 75)]
    [InlineData(200, 100, -100, 50, 200, 50, 100)]
    [InlineData(50, 100, -20, 15, 50, 5, 37.5)]
    public void MaskAndParallax_PreserveAspectBranches(float main, float cross, float offset,
        float start, float end, float parallax, float minimum)
    {
        var info = MultiAspectCarouselItemDrawInfo.Calculate(0, 300, offset, main, cross);
        Assert.Equal(start, info.MaskStart); Assert.Equal(end, info.MaskEnd);
        Assert.Equal(parallax, info.Parallax); Assert.Equal(minimum, info.MinSize);
        Assert.Equal(end - start, info.Size);
    }

    [Fact]
    public void DrawInfo_ClampsSizeAndIncludesProgressInValueEquality()
    {
        var info = new MultiAspectCarouselItemDrawInfo(80, 20, 75, 100, 15, Orientation.Horizontal);
        Assert.Equal(0, info.Size);
        Assert.Equal(0, info.MaskProgress);
        var masked = info with { MaskProgress = .4f };
        Assert.NotEqual(info, masked);
        var (start, end, minimum, maximum, parallax, orientation) = masked;
        Assert.Equal((80f, 20f, 75f, 100f, 15f, Orientation.Horizontal),
            (start, end, minimum, maximum, parallax, orientation));
    }

    [Theory]
    [InlineData(-100, 1)]
    [InlineData(-20, .4f)]
    [InlineData(20, 0)]
    [InlineData(220, 0)]
    [InlineData(260, .4f)]
    [InlineData(330, 1)]
    public void MaskProgress_UsesDistanceBeyondEitherViewportEdge(float offset, float progress)
    {
        var info = MultiAspectCarouselItemDrawInfo.Calculate(20, 320, offset, 100, 100);
        Assert.Equal(progress, info.MaskProgress);
    }

    [Fact]
    public void ExactRatioBoundaries_KeepFixedUpstreamDiscontinuities()
    {
        Assert.Equal(120, MultiAspectCarouselItemDrawInfo.Calculate(0, 300, 0, 160, 90).MinSize);
        Assert.Equal(75, MultiAspectCarouselItemDrawInfo.Calculate(0, 300, 0, 100, 100).MinSize);
        Assert.True(MultiAspectCarouselItemDrawInfo.Calculate(0, 300, 0, 160.01f, 90).MinSize < 81);
        Assert.True(MultiAspectCarouselItemDrawInfo.Calculate(0, 300, 0, 99.99f, 100).MinSize < 67);
    }

    [Fact]
    public void OffscreenAndOversizedItems_KeepStartBranchPrecedenceAndBoundedInterpolation()
    {
        var hidden = MultiAspectCarouselItemDrawInfo.Calculate(0, 300, 400, 100, 100, false);
        Assert.Equal(0, hidden.Size); Assert.Equal(0, hidden.Parallax);
        Assert.Equal(0, hidden.MaskProgress);
        var zero = MultiAspectCarouselItemDrawInfo.Calculate(0, 300, -10, 0, 0);
        Assert.Equal(0, zero.Size); Assert.Equal(0, zero.MaskProgress);
        var oversized = MultiAspectCarouselItemDrawInfo.Calculate(0, 100, -50, 200, 100);
        Assert.Equal(25, oversized.MaskStart); Assert.Equal(200, oversized.MaskEnd);
        Assert.Equal(.25f, oversized.MaskProgress);
        var beyond = MultiAspectCarouselItemDrawInfo.Calculate(0, 100, -400, 200, 100);
        Assert.Equal(100, beyond.MaskStart); Assert.Equal(100, beyond.Parallax);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeScrolling_UpdatesMaskWithoutChangingItemLayout(bool vertical)
    {
        var item = new MultiAspectCarouselItem { Width = 100, Height = 100, Content = new Border { Background = Brushes.Blue },
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, CornerRadius = new(12) };
        var stack = new StackPanel { Orientation = item.Orientation, Children = { item, new Border { Width = 400, Height = 400 } } };
        var viewer = Viewer(stack, vertical); var window = Show(viewer);
        try
        {
            Assert.False(item.ClipToBounds); // Only the content mask clips; cached border sampling may extend past the item.
            Assert.Equal(100, item.ActualDrawInfo.Size);
            viewer.Offset = vertical ? new Vector(0, 40) : new Vector(40, 0); Flush(window);
            Assert.Equal(new Size(100, 100), item.Bounds.Size);
            Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            Assert.Equal(10, item.ActualDrawInfo.Parallax);
            Assert.Equal(.4f, item.ActualDrawInfo.MaskProgress);
            Assert.Equal(70, item.ActualDrawInfo.Size);
            Assert.NotNull(item.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "PART_Mask").Clip);
            viewer.Offset = default; Flush(window); Assert.Equal(100, item.ActualDrawInfo.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitDrawInfo_OverridesViewportAndPreservesContentTransform()
    {
        var transform = new RotateTransform(15);
        var child = new Border { Width = 100, Height = 80, RenderTransform = transform };
        var item = new MultiAspectCarouselItem { Content = child,
            DrawInfo = MultiAspectCarouselItemDrawInfo.Calculate(0, 200, -40, 100, 100) };
        var window = Show(item);
        try
        {
            Assert.Same(transform, child.RenderTransform);
            Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            var changes = 0;
            item.PropertyChanged += (_, e) => { if (e.Property == MultiAspectCarouselItem.ActualDrawInfoProperty) changes++; };
            item.DrawInfo = item.ActualDrawInfo with { MaskProgress = .7f };
            Assert.Equal(.7f, item.ActualDrawInfo.MaskProgress);
            Assert.Equal(1, changes);
            Assert.Equal(new Size(100, 80), item.DesiredSize);
            item.Content = new Border { Width = 40, Height = 20 }; item.DrawInfo = null; Flush(window);
            Assert.Equal(new Size(40, 20), item.DesiredSize);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ViewportChangesAndReparenting_ReconnectWithoutStaleScrollSubscription()
    {
        var item = new MultiAspectCarouselItem { Width = 100, Height = 100 };
        var firstStack = new StackPanel { Orientation = Orientation.Horizontal, Children = { item, new Border { Width = 400, Height = 100 } } };
        var first = Viewer(firstStack, false); var window = Show(first);
        try
        {
            first.Offset = new(40, 0); Flush(window); Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            firstStack.Children.Remove(item);
            var secondStack = new StackPanel { Orientation = Orientation.Horizontal, Children = { item, new Border { Width = 400, Height = 100 } } };
            window.Content = Viewer(secondStack, false); Flush(window);
            Assert.Equal(0, item.ActualDrawInfo.MaskStart);
            first.Offset = new(80, 0); Flush(window); Assert.Equal(0, item.ActualDrawInfo.MaskStart);
        }
        finally { window.Close(); }
    }

    internal static ScrollViewer Viewer(Control content, bool vertical) => new()
    {
        Content = content, Width = vertical ? 100 : 300, Height = vertical ? 300 : 100,
        HorizontalScrollBarVisibility = vertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden,
        VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled,
        Template = new FuncControlTemplate<ScrollViewer>((owner, scope) => new ScrollContentPresenter
        {
            Name = "PART_ContentPresenter", Content = owner.Content,
            CanHorizontallyScroll = !vertical, CanVerticallyScroll = vertical,
            [!ScrollContentPresenter.OffsetProperty] = owner[!ScrollViewer.OffsetProperty],
        }.RegisterInNameScope(scope)),
    };

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void VisibleRangeIncludesTrailingSpacingUntilTheNextItemStarts(bool grid)
    {
        var item = new MultiAspectCarouselItem { Width = 100, Height = 100, UseItemCrossAxisSize = grid };
        var rest = new Border { Width = 420, Height = 100 };
        Grid.SetColumn(rest, 1);
        Panel panel = grid
            ? new Grid { ColumnDefinitions = new ColumnDefinitions("100,420"), ColumnSpacing = 8 }
            : new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(item);
        panel.Children.Add(rest);
        var viewer = Viewer(panel, false);
        var window = Show(viewer);
        try
        {
            viewer.Offset = new(107, 0);
            Flush(window);
            Assert.Equal(75, item.ActualDrawInfo.MaskStart);
            Assert.Equal(25, item.ActualDrawInfo.Size);
            Assert.Equal(25, item.ActualDrawInfo.Parallax);
            viewer.Offset = new(108, 0);
            Flush(window);
            Assert.Equal(0, item.ActualDrawInfo.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, "plain")]
    [InlineData(true, false, "plain")]
    [InlineData(false, true, "cut")]
    [InlineData(true, true, "polygon")]
    [InlineData(true, true, "polygon-flat")]
    [InlineData(false, false, "rounded")]
    [InlineData(false, false, "gradient")]
    [InlineData(false, false, "nonuniform")]
    [InlineData(true, false, "custom")]
    public void SmoothScrollingMatchesNativeMaskContentAndBorder(bool vertical, bool rtl, string shape)
    {
        var marker = new Border
        {
            Background = Brushes.Navy, Width = 20, Height = 20,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var item = new MultiAspectCarouselItem
        {
            Width = 100, Height = 100, Background = Brushes.Coral, Content = marker,
            BorderBrush = shape == "gradient"
                ? new LinearGradientBrush { GradientStops = [new(Colors.Black, 0), new(Colors.Blue, 1)] }
                : Brushes.Black,
            BorderThickness = shape == "nonuniform" ? new(2, 5) : new(shape == "polygon-flat" ? 0 : 2),
            CornerRadius = new(12),
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
            Shape = shape switch
            {
                "custom" => new ExternalShape(),
                "cut" => new CutCornerShape(12) { TopStart = new(.35, RelativeUnit.Relative) },
                "polygon" or "polygon-flat" => new RoundedPolygonShape(MaterialShapes.MaterialShapeCatalog.Fan),
                "rounded" => new RoundedCornerShape(new RelativeScalar(.35, RelativeUnit.Relative)),
                _ => null
            }
        };
        var panel = new StackPanel
        {
            Orientation = item.Orientation, Children = { item, new Border { Width = 450, Height = 450 } }
        };
        var viewer = Viewer(panel, vertical);
        viewer.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = Show(viewer);
        try
        {
            var offset = vertical ? new Vector(0, 40) : new Vector(40, 0);
            // BorderCache reuses an earlier larger bitmap. Give each presenter
            // the same unmasked first draw, including after the detach below.
            viewer.Offset = default;
            Pixels();
            viewer.Offset = offset;
            var expected = Pixels();
            var info = item.ActualDrawInfo;
            Assert.Equal(30, info.MaskStart);
            // The fixture's native template directly owns the panel. Release
            // that visual before allowing the theme presenter to attach it.
            Assert.IsType<ScrollContentPresenter>(viewer.Presenter).Content = null;
            Flush(window);
            viewer.ClearValue(ScrollViewer.TemplateProperty);
            Flush(window);
            Assert.IsType<ScrollViewerPresenter>(viewer.Presenter);
            viewer.Offset = default;
            Pixels();
            viewer.Offset = offset;
            var actual = Pixels();
            Assert.Equal(info, item.ActualDrawInfo);
            var content = item.GetVisualDescendants().OfType<ContentPresenter>().First();
            var translation = Assert.IsType<TranslateTransform>(content.RenderTransform);
            var uiOnly = shape is "gradient" or "nonuniform" or "custom";
            Assert.Equal(uiOnly && !vertical ? info.Parallax : 0, translation.X);
            Assert.Equal(uiOnly && vertical ? info.Parallax : 0, translation.Y);
            Assert.Equal(expected, actual);

            item.DrawInfo = new(0, 70, 75, 100, -10, item.Orientation);
            Pixels();
            Assert.Equal(-10, vertical ? translation.Y : translation.X);
            item.DrawInfo = null;
            Assert.Equal(actual, Pixels());
            viewer.Offset = default;
            Pixels();
            window.Content = null;
            Flush(window);
            window.Content = viewer;
            Pixels();
            viewer.Offset = offset;
            Assert.Equal(actual, Pixels());
        }
        finally { window.Close(); }

        byte[] Pixels()
        {
            for (var i = 0; i < 4; i++)
            {
                Flush(window);
                using var capture = window.CaptureRenderedFrame();
            }
            using var frame = window.GetLastRenderedFrame()!;
            using var buffer = frame.Lock();
            var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
            Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
            return pixels;
        }
    }

    private sealed class ExternalShape : MaterialShape
    {
        public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density)
        {
            Dispatcher.UIThread.VerifyAccess();
            return new CutCornerShape(10).CreateOutline(size, layoutDirection, density);
        }
    }

    [AvaloniaFact]
    public void GridItems_UseTheirOwnCrossAxisAndPublishChangingDrawInfo()
    {
        var viewport = new Canvas { Width = 300, Height = 240, ClipToBounds = true };
        var item = new MultiAspectCarouselItem { Width = 120, Height = 90, Viewport = viewport };
        Canvas.SetLeft(item, -40); viewport.Children.Add(item);
        var notifications = 0;
        item.PropertyChanged += (_, e) => { if (e.Property == MultiAspectCarouselItem.ActualDrawInfoProperty) notifications++; };
        var window = Show(viewport);
        try
        {
            Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            item.UseItemCrossAxisSize = true; Flush(window);
            var grid = MultiAspectCarouselItemDrawInfo.Calculate(0, 300, -40, 120, 90);
            Assert.Equal(grid, item.ActualDrawInfo);
            Assert.NotEqual(30, item.ActualDrawInfo.MaskStart);
            Assert.True(notifications >= 2);
            Canvas.SetLeft(item, 40); Flush(window);
            Assert.Equal(0, item.ActualDrawInfo.Parallax);
            Assert.Equal(120, item.ActualDrawInfo.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitViewport_UpdatesAfterAncestorMovesAndCanBeReplaced()
    {
        var root = new Canvas { Width = 320, Height = 100, ClipToBounds = true };
        var inner = new Canvas { Width = 200, Height = 100 };
        Canvas.SetLeft(inner, 80); root.Children.Add(inner);
        var item = new MultiAspectCarouselItem { Width = 100, Height = 100, Viewport = inner };
        Canvas.SetLeft(item, -40); inner.Children.Add(item);
        var window = Show(root);
        try
        {
            Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            item.Viewport = root; Flush(window); Assert.Equal(0, item.ActualDrawInfo.MaskStart);
            Canvas.SetLeft(inner, 0); Flush(window); Assert.Equal(30, item.ActualDrawInfo.MaskStart);
            item.DrawInfo = new(0, 50, 25, 100, -20, Orientation.Vertical); Flush(window);
            var presenter = item.GetVisualDescendants().OfType<ContentPresenter>().Single(x => x.Name == "PART_ContentPresenter");
            var translation = Assert.IsType<TranslateTransform>(presenter.RenderTransform);
            Assert.Equal(0, translation.X); Assert.Equal(-20, translation.Y);
        }
        finally { window.Close(); }
    }

    private static Window Show(Control content)
    {
        content.HorizontalAlignment = HorizontalAlignment.Left; content.VerticalAlignment = VerticalAlignment.Top;
        var window = new MotionTestWindow { Width = 500, Height = 500 };
        window.Styles.Add(new MaterialTheme());
        window.Content = content; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
}
