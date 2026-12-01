using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Baseline;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeSplitViewThemeTests
{
    [AvaloniaTheory]
    [InlineData(false, SplitViewPanePlacement.Left, false)]
    [InlineData(false, SplitViewPanePlacement.Right, false)]
    [InlineData(false, SplitViewPanePlacement.Left, true)]
    [InlineData(false, SplitViewPanePlacement.Right, true)]
    [InlineData(false, SplitViewPanePlacement.Top, false)]
    [InlineData(false, SplitViewPanePlacement.Bottom, false)]
    [InlineData(true, SplitViewPanePlacement.Left, false)]
    [InlineData(true, SplitViewPanePlacement.Right, false)]
    [InlineData(true, SplitViewPanePlacement.Left, true)]
    [InlineData(true, SplitViewPanePlacement.Right, true)]
    [InlineData(true, SplitViewPanePlacement.Top, false)]
    [InlineData(true, SplitViewPanePlacement.Bottom, false)]
    public async Task PaneAndBodyReserveTheNativeLengths(bool fluent, SplitViewPanePlacement placement, bool rtl)
    {
        var pane = new Border();
        var body = new Border();
        var split = new SplitView
        {
            PanePlacement = placement,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            CompactPaneLength = 44,
            OpenPaneLength = 140,
            Pane = pane,
            Content = body,
        };
        var window = Show(split, fluent);
        try
        {
            Assert.Null(split.Theme);
            var paneRoot = Part<Panel>(split, "PART_PaneRoot");
            Assert.Same(pane, Part<ContentPresenter>(split, "PART_PanePresenter").Child);
            Assert.Same(body, Part<ContentPresenter>(split, "PART_ContentPresenter").Child);
            Assert.True(paneRoot.ClipToBounds);
            var horizontal = placement is SplitViewPanePlacement.Left or SplitViewPanePlacement.Right;
            var lengthProperty = horizontal ? Layoutable.WidthProperty : Layoutable.HeightProperty;
            var observedLengths = new List<double>();
            paneRoot.PropertyChanged += (_, change) =>
            {
                if (change.Property == lengthProperty)
                    observedLengths.Add(paneRoot.GetValue(lengthProperty));
            };
            var leading = horizontal ? (placement == SplitViewPanePlacement.Left) != rtl
                : placement == SplitViewPanePlacement.Top;
            var length = horizontal ? split.Bounds.Width : split.Bounds.Height;
            foreach (var mode in Enum.GetValues<SplitViewDisplayMode>())
            {
                split.DisplayMode = mode;
                var compact = mode is SplitViewDisplayMode.CompactInline or SplitViewDisplayMode.CompactOverlay;
                var inline = mode is SplitViewDisplayMode.Inline or SplitViewDisplayMode.CompactInline;
                var closedLength = compact ? split.CompactPaneLength : 0;
                await WaitForLength(closedLength);
                AssertGeometry(closedLength, closedLength);

                observedLengths.Clear();
                split.IsPaneOpen = true;
                AssertTransition(200);
                await WaitForLength(split.OpenPaneLength);
                AssertGeometry(split.OpenPaneLength, inline ? split.OpenPaneLength : closedLength);
                Assert.Contains(observedLengths, IsBetweenClosedAndOpen);

                observedLengths.Clear();
                split.IsPaneOpen = false;
                AssertTransition(100);
                await WaitForLength(closedLength);
                AssertGeometry(closedLength, closedLength);
                Assert.Contains(observedLengths, IsBetweenClosedAndOpen);

                bool IsBetweenClosedAndOpen(double value) => value > closedLength && value < split.OpenPaneLength;
            }

            split.DisplayMode = SplitViewDisplayMode.CompactOverlay;
            split.CompactPaneLength = 56;
            await WaitForLength(56);
            AssertGeometry(56, 56);
            split.IsPaneOpen = true;
            split.OpenPaneLength = 164;
            await WaitForLength(164);
            AssertGeometry(164, 56);
            split.DisplayMode = SplitViewDisplayMode.CompactInline;
            Layout(window);
            AssertGeometry(164, 164);

            void AssertTransition(int milliseconds)
            {
                Layout(window);
                var transition = Assert.IsType<DoubleTransition>(Assert.Single(paneRoot.Transitions!));
                Assert.Same(lengthProperty, transition.Property);
                Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), transition.Duration);
            }

            async Task WaitForLength(double expected)
            {
                for (var attempt = 0; attempt < 40; attempt++)
                {
                    Layout(window);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    if (Math.Abs((horizontal ? paneRoot.Bounds.Width : paneRoot.Bounds.Height) - expected) < 0.001)
                        break;
                    await Task.Delay(20);
                }
                Layout(window);
            }

            void AssertGeometry(double paneLength, double reserved)
            {
                var paneBounds = BoundsIn(paneRoot, window);
                var bodyBounds = BoundsIn(body, window);
                Assert.Equal(paneLength, horizontal ? paneBounds.Width : paneBounds.Height, 3);
                Assert.Equal(length - reserved, horizontal ? bodyBounds.Width : bodyBounds.Height, 3);
                Assert.Equal(leading ? 0 : length - paneLength, horizontal ? paneBounds.X : paneBounds.Y, 3);
                Assert.Equal(leading ? reserved : 0, horizontal ? bodyBounds.X : bodyBounds.Y, 3);
                Assert.Same(paneRoot, Part<Panel>(split, "PART_PaneRoot"));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, SplitViewDisplayMode.Overlay)]
    [InlineData(false, SplitViewDisplayMode.CompactOverlay)]
    [InlineData(false, SplitViewDisplayMode.Inline)]
    [InlineData(false, SplitViewDisplayMode.CompactInline)]
    [InlineData(true, SplitViewDisplayMode.Overlay)]
    [InlineData(true, SplitViewDisplayMode.CompactOverlay)]
    [InlineData(true, SplitViewDisplayMode.Inline)]
    [InlineData(true, SplitViewDisplayMode.CompactInline)]
    public void PointerAndEscapeFollowNativeDismissalAndCancellation(bool fluent, SplitViewDisplayMode mode)
    {
        var paneButton = new Button
        {
            Content = "Pane",
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var bodyButton = new Button
        {
            Content = "Body",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var split = new SplitView
        {
            DisplayMode = mode, OpenPaneLength = 140,
            UseLightDismissOverlayMode = false, Pane = paneButton, Content = bodyButton,
        };
        var overlay = mode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;
        var window = Show(split, fluent);
        try
        {
            // Keep this input check independent of the pane animation exercised in the geometry test.
            Part<Panel>(split, "PART_PaneRoot").Transitions = null;
            var lightDismiss = Part<Rectangle>(split, "LightDismissLayer");
            var events = new List<string>();
            var cancelOpen = true;
            var cancelClose = true;
            split.PaneOpening += (_, e) => { events.Add("opening"); e.Cancel = cancelOpen; };
            split.PaneOpened += (_, _) => events.Add("opened");
            split.PaneClosing += (_, e) => { events.Add("closing"); e.Cancel = cancelClose; };
            split.PaneClosed += (_, _) => events.Add("closed");
            var paneClicks = 0;
            var bodyClicks = 0;
            paneButton.Click += (_, _) => paneClicks++;
            bodyButton.Click += (_, _) => bodyClicks++;
            Assert.True(bodyButton.Focus(NavigationMethod.Tab));
            split.IsPaneOpen = true;
            Assert.False(split.IsPaneOpen);
            Assert.Equal(["opening"], events);
            cancelOpen = false;
            split.IsPaneOpen = true;
            Layout(window);
            Assert.Equal(["opening", "opening", "opened"], events);
            Assert.Same(bodyButton, window.FocusManager!.GetFocusedElement());
            Assert.Equal(overlay, lightDismiss.IsVisible);

            Click(window, paneButton);
            Assert.True(split.IsPaneOpen);
            Assert.Equal(1, paneClicks);
            Assert.True(paneButton.Focus(NavigationMethod.Tab));

            Click(window, bodyButton);
            Assert.True(split.IsPaneOpen);
            Assert.Equal(overlay ? 0 : 1, bodyClicks);
            Assert.Equal(overlay ? "closing" : "opened", events[^1]);
            cancelClose = false;

            Assert.True(paneButton.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Layout(window);
            Assert.Equal(!overlay, split.IsPaneOpen);
            Assert.Same(paneButton, window.FocusManager.GetFocusedElement());
            if (overlay)
            {
                Assert.False(lightDismiss.IsVisible);
                Assert.Equal(["opening", "opening", "opened", "closing", "closing", "closed"], events);
                split.IsPaneOpen = true;
                Click(window, bodyButton);
                Assert.False(split.IsPaneOpen);
                Assert.Equal(0, bodyClicks);
                Click(window, bodyButton);
                Assert.Equal(1, bodyClicks);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingTemplatesAndMovingPaneReparentsContent(bool fluent)
    {
        var split = new SplitView
        {
            DisplayMode = SplitViewDisplayMode.CompactInline, IsPaneOpen = true,
            Pane = "First", PaneTemplate = new FuncDataTemplate<string>((_, _) => new TextBlock(), supportsRecycling: true),
            Content = "Body", ContentTemplate = new FuncDataTemplate<string>((_, _) => new Border()),
        };
        var window = Show(split, fluent);
        try
        {
            var presenter = Part<ContentPresenter>(split, "PART_PanePresenter");
            var first = Assert.IsType<TextBlock>(presenter.Child);
            Assert.IsType<Border>(Part<ContentPresenter>(split, "PART_ContentPresenter").Child);
            split.Pane = "Second";
            Layout(window);
            Assert.Same(first, presenter.Child);
            Assert.Equal("Second", first.DataContext);

            var replacement = new Border();
            split.PaneTemplate = null!;
            split.Pane = replacement;
            var body = new TextBlock();
            split.ContentTemplate = null;
            split.Content = body;
            Layout(window);
            Assert.Null(first.GetVisualParent());
            Assert.Same(replacement, presenter.Child);
            split.PanePlacement = SplitViewPanePlacement.Right;
            Layout(window);
            var moved = Part<ContentPresenter>(split, "PART_PanePresenter");
            Assert.NotSame(presenter, moved);
            Assert.False(presenter.IsAttachedToVisualTree());
            Assert.Same(moved, replacement.GetVisualParent());
            Assert.Same(Part<ContentPresenter>(split, "PART_ContentPresenter"), body.GetVisualParent());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MaterialColorsRenderAndRespectLocalBrushes()
    {
        var split = new SplitView
        {
            IsPaneOpen = true, UseLightDismissOverlayMode = true, OpenPaneLength = 140,
            Pane = new Border(), Content = new Border(),
        };
        var window = Show(split, fluent: false);
        try
        {
            var pane = Part<Panel>(split, "PART_PaneRoot");
            var dismiss = Part<Rectangle>(split, "LightDismissLayer");
            var scheme = new ColorScheme();
            SKColor? previousPane = null;
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                Layout(window);
                Assert.True(scheme.TryGetToken(MaterialTokens.Sys.Color.SurfaceContainer, variant, out var color));
                var expected = Assert.IsType<Color>(color);
                var panePixel = Pixel(50);
                Assert.Equal(new SKColor(expected.R, expected.G, expected.B, expected.A), panePixel);
                Assert.NotEqual(previousPane, panePixel);
                previousPane = panePixel;
                Assert.True(dismiss.IsVisible);
                var dimmed = Pixel(300);
                split.UseLightDismissOverlayMode = false;
                Layout(window);
                Assert.True(dismiss.IsVisible);
                Assert.NotEqual(dimmed, Pixel(300));
                split.UseLightDismissOverlayMode = true;
            }

            split.PaneBackground = Brushes.Orange;
            split.Background = Brushes.Blue;
            split.UseLightDismissOverlayMode = false;
            Layout(window);
            Assert.Same(Brushes.Orange, pane.Background);
            Assert.Equal(SKColors.Orange, Pixel(50));
            Assert.Equal(SKColors.Blue, Pixel(300));

            SKColor Pixel(int x)
            {
                using var frame = window.CaptureRenderedFrame()!;
                using var stream = new MemoryStream();
                frame.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);
                return bitmap.GetPixel(x, 150);
            }
        }
        finally { window.Close(); }
    }

    private static T Part<T>(SplitView split, string name) where T : Control =>
        Assert.Single(split.GetVisualDescendants().OfType<T>(),
            part => part.Name == name && part.TemplatedParent == split);

    private static Rect BoundsIn(Visual visual, Visual relativeTo) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(relativeTo)!.Value);

    private static void Click(Window window, Control control)
    {
        using var frame = window.CaptureRenderedFrame();
        var point = BoundsIn(control, window).Center;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static Window Show(SplitView split, bool fluent)
    {
        var window = new MotionTestWindow { Width = 400, Height = 250, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(fluent ? new FluentTheme() : new MaterialTheme());
        window.Content = split;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }
}
