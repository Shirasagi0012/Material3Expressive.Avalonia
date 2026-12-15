using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SmoothScroll.Avalonia.Controls;
using SmoothScroll.Avalonia.Interaction;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollViewerSmoothThemeTests
{
    [AvaloniaFact]
    public void OffsetIsPreservedWhenReattachedToVisualTree()
    {
        var marker = new Border
        {
            Width = 40,
            Height = 40,
            Background = Brushes.Red
        };
        Canvas.SetLeft(marker, 300);
        Canvas.SetTop(marker, 240);
        var content = new Canvas
        {
            Width = 1000,
            Height = 900,
            Children = { marker }
        };
        var view = new ScrollViewer
        {
            Width = 500,
            Height = 300,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = content
        };
        var navigationHost = new ContentControl { Content = view };
        var window = new Window
        {
            Width = 500,
            Height = 300,
            WindowDecorations = WindowDecorations.None,
            Content = navigationHost
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);
            var expectedOffset = new Vector(240, 180);
            presenter.ScrollTo(expectedOffset, isAnimated: false);
            Render(window);

            Assert.Equal(expectedOffset, view.Offset);
            Assert.Equal(expectedOffset, presenter.Offset);
            Assert.Same(marker, window.InputHitTest(new Point(70, 70)));

            using var expectedFrame = window.GetLastRenderedFrame()!;
            var expectedPixels = ReadPixels(expectedFrame);
            for (var i = 0; i < 3; i++)
            {
                navigationHost.Content = new Border();
                Render(window);
                navigationHost.Content = view;
                window.UpdateLayout();
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs(global::Avalonia.Threading.DispatcherPriority.Render);
                Assert.False(presenter.IsLoaded);
                Assert.Equal(expectedOffset, view.Offset);
                Assert.Equal(expectedOffset, presenter.Offset);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                using var firstFrame = window.GetLastRenderedFrame()!;
                Assert.Equal(expectedPixels, ReadPixels(firstFrame));
                Render(window);
            }

            Assert.Equal(expectedOffset, view.Offset);
            Assert.Equal(expectedOffset, presenter.Offset);
            Assert.Same(marker, window.InputHitTest(new Point(70, 70)));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PhysicalMaskAndParallaxFollowTheSameFrameAndRestoreAfterDisposal()
    {
        var content = new Border { Background = Brushes.Red };
        var mask = new Border { Width = 120, Height = 60, Child = content };
        var view = new ScrollViewer
        {
            Width = 100, Height = 60,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Canvas { Width = 220, Height = 60, Children = { mask } }
        };
        var window = new Window { Width = 100, Height = 60, WindowDecorations = WindowDecorations.None, Content = view };
        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);
            using var binding = presenter.TryBindScrollMask(mask, content,
                (position, scale) => (new Rect(position.X + 20, 0, 60, 60), new Vector(-position.X, 0)),
                (path, bounds) =>
                {
                    path.BeginFigure(bounds.TopLeft);
                    path.LineTo(bounds.TopRight);
                    path.LineTo(bounds.BottomRight);
                    path.LineTo(bounds.BottomLeft);
                    path.EndFigure(true);
                });
            Assert.NotNull(binding);
            AssertStrip(20, 80);
            presenter.ScrollTo(new(30, 0), isAnimated: false);
            // Moving 30 moves the viewport, and independently translates the child by -30.
            AssertStrip(20, 60);
            Assert.Equal(new Vector(30, 0), presenter.CompositionPosition);
            mask.Clip = new RectangleGeometry(new Rect(35, 0, 40, 60));
            AssertStrip(20, 60);
            Assert.NotSame(content, window.InputHitTest(new Point(50, 30)));
            Assert.Same(content, window.InputHitTest(new Point(30, 30)));
            binding.Dispose();
            AssertStrip(5, 45);
            mask.Clip = null;
            AssertStrip(0, 90);
        }
        finally { window.Close(); }

        void AssertStrip(int start, int end)
        {
            Render(window);
            using var frame = window.GetLastRenderedFrame()!;
            var pixels = ReadPixels(frame);
            var red = Enumerable.Range(0, 100).Where(x =>
            {
                var i = (30 * frame.PixelSize.Width + x) * 4;
                return pixels[i + 1] < 50 && (pixels[i] > 200 || pixels[i + 2] > 200);
            }).ToArray();
            Assert.Equal(Enumerable.Range(start, end - start), red);
        }
    }

    private static byte[] ReadPixels(WriteableBitmap bitmap)
    {
        using var framebuffer = bitmap.Lock();
        var pixels = new byte[framebuffer.RowBytes * framebuffer.Size.Height];
        Marshal.Copy(framebuffer.Address, pixels, 0, pixels.Length);
        return pixels;
    }

    [AvaloniaFact]
    public void FilterResetKeepsVirtualizedItemsInTheVisibleViewport()
    {
        var source = Enumerable.Range(0, 200).ToArray();
        var items = new ItemsControl
        {
            ItemsSource = source,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<int>((i, _) =>
                new Border { Height = 48, Background = i == 0 ? Brushes.Lime : Brushes.Blue })
        };
        var view = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
        var window = new Window { Width = 320, Height = 240, Content = view, Background = Brushes.Black };
        var viewport = default(Rect);
        items.EffectiveViewportChanged += (_, e) => viewport = e.EffectiveViewport;
        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);
            using var initial = window.GetLastRenderedFrame()!;
            var expectedPixels = ReadPixels(initial);
            view.Offset = new Vector(0, 4800);
            Render(window);
            Assert.Equal(view.Offset.Y, viewport.Y);
            Assert.Null(items.ContainerFromIndex(0));

            // Both layouts can run before the compositor acknowledges the smaller extent.
            items.ItemsSource = Array.Empty<int>();
            window.UpdateLayout();
            Assert.Equal(default, view.Offset);
            items.ItemsSource = source;
            window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame()!;

            Assert.Equal(default, view.Offset);
            Assert.Equal(view.Offset, presenter.Offset);
            Assert.Equal(view.Offset.Y, viewport.Y);
            Assert.NotNull(items.ContainerFromIndex(0));
            Assert.Equal(expectedPixels, ReadPixels(frame));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ScrollBarVisibilitySelectorsUpdatePresenterSemantics()
    {
        var view = new ScrollViewer
        {
            Width = 800,
            Height = 600,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border { Width = 1200, Height = 900 }
        };
        var window = new Window
        {
            Width = 800,
            Height = 600,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);

            Assert.True(presenter.IsHorizontalMeasureInfinite);
            Assert.Equal(ScrollMode.Enabled, presenter.HorizontalScrollMode);
            Assert.False(presenter.IsVerticalMeasureInfinite);
            Assert.Equal(ScrollMode.Disabled, presenter.VerticalScrollMode);

            view.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            view.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            Render(window);

            Assert.False(presenter.IsHorizontalMeasureInfinite);
            Assert.Equal(ScrollMode.Disabled, presenter.HorizontalScrollMode);
            Assert.True(presenter.IsVerticalMeasureInfinite);
            Assert.Equal(ScrollMode.Enabled, presenter.VerticalScrollMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HorizontalSnapPointContentAnimatesProgrammaticAndVerticalWheelScrolling()
    {
        using var host = new HorizontalSnapPointHost();
        var targetOffset = host.GetCardOffset(1);

        Assert.True(host.Presenter.IsHorizontalMeasureInfinite);
        Assert.False(host.Presenter.IsVerticalMeasureInfinite);
        Assert.Equal(ScrollMode.Enabled, host.Presenter.HorizontalScrollMode);
        Assert.Equal(ScrollMode.Disabled, host.Presenter.VerticalScrollMode);
        Assert.True(host.Presenter.CanHorizontallyScroll);
        Assert.True(host.Presenter.Extent.Width > host.Presenter.Viewport.Width);

        host.Presenter.ScrollTo(new Vector(targetOffset, 0), isAnimated: true);
        _ = host.CaptureOffsets(70);
        Assert.Equal(targetOffset, host.View.Offset.X, 3);

        host.Presenter.ScrollTo(default, isAnimated: false);
        Render(host.Window);
        host.Wheel(-1);
        var offsets = host.CaptureOffsets(100);

        Assert.Contains(offsets, value => value > 1 && value < targetOffset - 1);
        Assert.Equal(targetOffset, host.View.Offset.X, 3);
        Assert.Equal(0, host.View.Offset.Y, 3);
    }

    [AvaloniaFact]
    public void RepeatedWheelInputAdvancesAndReversesWhileSnapAnimationIsActive()
    {
        using var host = new HorizontalSnapPointHost();

        host.Wheel(-1);
        _ = host.CaptureOffsets(8);
        var offsetAfterFirstImpulse = host.View.Offset.X;
        host.Wheel(-1);
        _ = host.CaptureOffsets(8);
        var offsetAfterSecondImpulse = host.View.Offset.X;
        host.Wheel(-1);
        var forwardOffsets = host.CaptureOffsets(120);
        var forwardTarget = host.GetCardOffset(3);

        Assert.True(offsetAfterFirstImpulse > 0);
        Assert.True(offsetAfterSecondImpulse > offsetAfterFirstImpulse);
        Assert.Contains(forwardOffsets, value => value > offsetAfterSecondImpulse && value < forwardTarget - 1);
        Assert.Equal(forwardTarget, host.View.Offset.X, 3);

        host.Wheel(1);
        var reverseOffsets = host.CaptureOffsets(120);
        var reverseTarget = host.GetCardOffset(2);

        Assert.Contains(reverseOffsets, value => value < forwardTarget - 1 && value > reverseTarget + 1);
        Assert.Equal(reverseTarget, host.View.Offset.X, 3);
    }

    [AvaloniaFact]
    public void AutoWheelPrefersVerticalAxisWhenBothAxesAreEnabled()
    {
        var view = new ScrollViewer
        {
            Width = 700,
            Height = 500,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = new Border { Width = 1400, Height = 1000 }
        };
        var window = new Window
        {
            Width = 700,
            Height = 500,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);
            window.MouseWheel(new Point(350, 250), new Vector(0, -1));
            for (var i = 0; i < 20; i++)
            {
                Thread.Sleep(10);
                Render(window);
            }

            Assert.Equal(0, view.Offset.X, 3);
            Assert.True(view.Offset.Y > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AutoWheelUsesHorizontalAxisWhenOnlyItHasScrollRange()
    {
        var view = new ScrollViewer
        {
            Width = 700,
            Height = 500,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = new Border { Width = 1400, Height = 300 }
        };
        var outer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            IsScrollInertiaEnabled = false,
            Content = new StackPanel { Children = { view, new Border { Height = 500 } } }
        };
        var window = new Window
        {
            Width = 700,
            Height = 500,
            WindowDecorations = WindowDecorations.None,
            Content = outer
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);
            Assert.Equal(ScrollMode.Enabled, presenter.HorizontalScrollMode);
            Assert.Equal(ScrollMode.Enabled, presenter.VerticalScrollMode);

            window.MouseWheel(new Point(350, 250), new Vector(0, -1));
            for (var i = 0; i < 20; i++)
            {
                Thread.Sleep(10);
                Render(window);
            }

            Assert.True(view.Offset.X > 0);
            Assert.Equal(0, view.Offset.Y, 3);
            Assert.Equal(default, outer.Offset);

            // At the horizontal boundary the original vertical wheel belongs to the parent.
            view.Offset = view.ScrollBarMaximum;
            Render(window);
            window.MouseWheel(new Point(350, 250), new Vector(0, -1));
            Render(window);
            Assert.Equal(view.ScrollBarMaximum, view.Offset);
            Assert.True(outer.Offset.Y > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AutoScrollViewerMeasuresHorizontalStackPanelWithInfiniteWidth()
    {
        var items = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        for (var i = 0; i < 3; i++)
            items.Children.Add(new Border { Width = 240, Height = 80 });

        var view = new ScrollViewer
        {
            Width = 500,
            Height = 200,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = items
        };
        var window = new Window
        {
            Width = 500,
            Height = 200,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);

            Assert.True(presenter.IsHorizontalMeasureInfinite);
            Assert.True(items.DesiredSize.Width > presenter.Viewport.Width);
            Assert.True(presenter.Extent.Width > presenter.Viewport.Width);

            window.MouseWheel(new Point(250, 100), new Vector(0, -1));
            for (var i = 0; i < 20; i++)
            {
                Thread.Sleep(10);
                Render(window);
            }

            Assert.True(view.Offset.X > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UnderflowContentUsesScrollViewerAlignmentWithoutCreatingScrollRange()
    {
        var content = new Border { Width = 160, Height = 100 };
        var view = new ScrollViewer
        {
            Width = 800,
            Height = 600,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content
        };
        var window = new Window
        {
            Width = 800,
            Height = 600,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);

            Assert.Equal(default, view.Offset);
            Assert.Equal(content.Width, presenter.Extent.Width, 3);
            Assert.Equal(content.Height, presenter.Extent.Height, 3);
            Assert.Equal((presenter.Viewport.Width - content.Width) / 2, content.Bounds.X, 3);
            Assert.Equal((presenter.Viewport.Height - content.Height) / 2, content.Bounds.Y, 3);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ComposedContentTracksNativeAlignmentResizeAndMarginsOnBothAxes()
    {
        var content = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        var view = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content
        };
        var window = new Window
        {
            Width = 120, Height = 80, Background = Brushes.White,
            WindowDecorations = WindowDecorations.None, Content = view
        };

        try
        {
            window.Show();
            CheckFrame(new(40, 30));
            content.Width = 55;
            view.VerticalContentAlignment = VerticalAlignment.Bottom;
            CheckFrame(new(32, 60));
            view.HorizontalContentAlignment = HorizontalAlignment.Right;
            view.Padding = new Thickness(1, 2, 3, 4);
            content.Margin = new Thickness(2, 4, 6, 8);
            CheckFrame(new(56, 48));
            content.Margin = new Thickness(1, 1, 2, 3);
            CheckFrame(new(60, 53));
            content.Width = 240;
            Render(window);
            view.Offset = new Vector(40, 0);
            CheckFrame(new(-38, 53));
            content.Height = 140;
            Render(window);
            view.Offset = view.ScrollBarMaximum;
            CheckFrame(new(-125, -67));
            content.Height = 20;
            content.Width = 55;
            CheckFrame(new(60, 53));
            view.FlowDirection = FlowDirection.RightToLeft;
            CheckFrame(new(5, 53));
        }
        finally { window.Close(); }

        void CheckFrame(Point position)
        {
            Render(window);
            var expected = new Rect(position, content.Bounds.Size);
            var transform = content.TransformToVisual(window)!.Value;
            Assert.Equal(expected, new Rect(content.Bounds.Size).TransformToAABB(transform));
            using var frame = window.GetLastRenderedFrame()!;
            var pixels = ReadPixels(frame);
            for (var y = 0; y < frame.PixelSize.Height; y++)
            for (var x = 0; x < frame.PixelSize.Width; x++)
            {
                var point = new Point(x + .5, y + .5);
                var index = (y * frame.PixelSize.Width + x) * 4;
                var red = pixels[index + 1] < 50 && (pixels[index] > 200 || pixels[index + 2] > 200);
                if (expected.Contains(point) != red)
                    Assert.Fail($"Pixel ({x}, {y}), expected {expected}, red={red}");
            }
            var inside = expected.Intersect(new Rect(window.Bounds.Size)).Center;
            Assert.Same(content, window.InputHitTest(inside));
        }
    }

    [AvaloniaFact]
    public void PresenterOutsideTheThemeSelectorUsesScrollViewerFallbackBindings()
    {
        var nestedPresenter = new ScrollViewerPresenter
        {
            Content = new Border { Width = 1200, Height = 100 }
        };
        var view = new ScrollViewer
        {
            Width = 500,
            Height = 200,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Panel { Children = { nestedPresenter } }
        };
        var window = new Window
        {
            Width = 500,
            Height = 200,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);

            Assert.True(nestedPresenter.IsHorizontalMeasureInfinite);
            Assert.False(nestedPresenter.IsVerticalMeasureInfinite);
            Assert.Equal(ScrollMode.Enabled, nestedPresenter.HorizontalScrollMode);
            Assert.Equal(ScrollMode.Disabled, nestedPresenter.VerticalScrollMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LogicalScrollableContentUsesNativeStateDuringSmoothScrolling()
    {
        var content = new LogicalScrollableContent(new Size(900, 1600));
        var view = new ScrollViewer
        {
            Width = 500,
            Height = 300,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = content
        };
        var window = new Window
        {
            Width = 500,
            Height = 300,
            WindowDecorations = WindowDecorations.None,
            Content = view
        };

        try
        {
            window.Show();
            Render(window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(view.Presenter);

            Assert.True(double.IsFinite(content.LastMeasureConstraint.Width));
            Assert.True(double.IsFinite(content.LastMeasureConstraint.Height));
            Assert.Equal(content.Extent, presenter.Extent);
            Assert.Equal(content.Viewport, presenter.Viewport);
            Assert.True(content.CanHorizontallyScroll);
            Assert.True(content.CanVerticallyScroll);

            content.Offset = new Vector(0, 180);
            Render(window);
            Assert.Equal(content.Offset, view.Offset);

            var expectedOffset = content.Offset;
            for (var i = 0; i < 3; i++)
            {
                window.Content = new Border();
                Render(window);
                window.Content = view;
                window.UpdateLayout();
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs(global::Avalonia.Threading.DispatcherPriority.Render);
                Assert.False(presenter.IsLoaded);
                Assert.Equal(expectedOffset, content.Offset);
                Assert.Equal(expectedOffset, presenter.Offset);
                Assert.Equal(expectedOffset, view.Offset);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Render(window);
                Assert.Equal(expectedOffset, content.Offset);
                Assert.Equal(expectedOffset, presenter.Offset);
                Assert.Equal(expectedOffset, view.Offset);
            }

            content.Offset = default;
            Render(window);
            window.MouseWheel(new Point(250, 150), new Vector(0, -1));
            var offsets = new List<double>();
            for (var i = 0; i < 80; i++)
            {
                Thread.Sleep(10);
                Render(window);
                offsets.Add(content.Offset.Y);
                Assert.Equal(view.Offset.Y, content.Offset.Y, 3);
            }

            Assert.Contains(offsets, offset => offset > 1);
            Assert.Contains(offsets, offset => offset > 1 && offset < content.Offset.Y - 1);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Render(Window window)
    {
        for (var i = 0; i < 4; i++)
            window.CaptureRenderedFrame()?.Dispose();
    }

    private sealed class HorizontalSnapPointHost : IDisposable
    {
        public HorizontalSnapPointHost()
        {
            Items = new StackPanel
            {
                Margin = new Thickness(24, 0),
                Orientation = Orientation.Horizontal,
                Spacing = 24,
                AreHorizontalSnapPointsRegular = true
            };
            for (var i = 0; i < 5; i++)
                Items.Children.Add(new Border { Width = 520, Height = 336 });

            View = new ScrollViewer
            {
                Width = 1200,
                Height = 600,
                VerticalContentAlignment = VerticalAlignment.Top,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalSnapPointsType = SnapPointsType.Mandatory,
                HorizontalSnapPointsAlignment = SnapPointsAlignment.Center,
                Content = Items
            };
            Window = new Window
            {
                Width = 1200,
                Height = 600,
                WindowDecorations = WindowDecorations.None,
                Content = View
            };
            Window.Show();
            Render(Window);
            Presenter = Assert.IsType<ScrollViewerPresenter>(View.Presenter);
        }

        public StackPanel Items { get; }

        public ScrollViewerPresenter Presenter { get; }

        public ScrollViewer View { get; }

        public Window Window { get; }

        public IReadOnlyList<double> CaptureOffsets(int count)
        {
            var result = new List<double>(count);
            for (var i = 0; i < count; i++)
            {
                Thread.Sleep(10);
                Render(Window);
                result.Add(View.Offset.X);
            }

            return result;
        }

        public double GetCardOffset(int index) => Math.Clamp(
            Items.Children[index].Bounds.Center.X - (Presenter.Viewport.Width * 0.5),
            0,
            Presenter.Extent.Width - Presenter.Viewport.Width);

        public void Wheel(double delta) =>
            Window.MouseWheel(new Point(600, 300), new Vector(0, delta));

        public void Dispose() => Window.Close();
    }

    private sealed class LogicalScrollableContent(Size extent) : Control, ILogicalScrollable
    {
        private Vector _offset;
        private Size _viewport;

        public bool CanHorizontallyScroll { get; set; }

        public bool CanVerticallyScroll { get; set; }

        public bool IsLogicalScrollEnabled => true;

        public Size ScrollSize => new(10, 50);

        public Size PageScrollSize => new(100, 100);

        public Size Extent { get; } = extent;

        public Vector Offset
        {
            get => _offset;
            set
            {
                var maximum = new Vector(
                    Math.Max(Extent.Width - Viewport.Width, 0),
                    Math.Max(Extent.Height - Viewport.Height, 0));
                var coerced = new Vector(
                    Math.Clamp(value.X, 0, maximum.X),
                    Math.Clamp(value.Y, 0, maximum.Y));
                if (_offset == coerced)
                    return;

                _offset = coerced;
                RaiseScrollInvalidated(EventArgs.Empty);
            }
        }

        public Size Viewport => _viewport;

        public Size LastMeasureConstraint { get; private set; }

        public event EventHandler? ScrollInvalidated;

        public bool BringIntoView(Control target, Rect targetRect) => false;

        public Control? GetControlInDirection(NavigationDirection direction, Control? from) => null;

        public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);

        protected override Size MeasureOverride(Size availableSize)
        {
            LastMeasureConstraint = availableSize;
            var viewport = new Size(
                double.IsFinite(availableSize.Width) ? availableSize.Width : Extent.Width,
                double.IsFinite(availableSize.Height) ? availableSize.Height : Extent.Height);
            if (_viewport != viewport)
            {
                _viewport = viewport;
                RaiseScrollInvalidated(EventArgs.Empty);
            }

            return viewport;
        }
    }
}
