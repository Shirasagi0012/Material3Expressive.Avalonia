using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Platform;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Styles;
using SkiaSharp;
using Xunit;
using Path = Avalonia.Controls.Shapes.Path;

namespace Material3Expressive.Tests;

public class NativeWindowDrawnDecorationsThemeTests
{
    private const PlatformRequestedDrawnDecoration AllParts = PlatformRequestedDrawnDecoration.TitleBar |
        PlatformRequestedDrawnDecoration.Border | PlatformRequestedDrawnDecoration.Shadow |
        PlatformRequestedDrawnDecoration.ResizeGrips;

    [AvaloniaFact]
    public void PlatformRequest_UsesMaterialLayersAndRetainsTheSystemFramePath()
    {
        var window = Show(out var platform);
        try
        {
            var host = window.GetVisualParent()!;
            var clientTemplate = window.Template;
            Assert.Empty(Decorations(host));
            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);

            platform.Request(AllParts);
            Layout(window);

            var chrome = Assert.Single(Decorations(host));
            var content = Assert.IsType<WindowDrawnDecorationsContent>(chrome.Content);
            var underlay = Assert.IsAssignableFrom<Control>(content.Underlay);
            var overlay = Assert.IsAssignableFrom<Control>(content.Overlay);
            var titleBar = underlay.GetVisualDescendants().OfType<Panel>()
                .Single(visual => visual.Name == "PART_TitleBar");
            var title = Assert.Single(overlay.GetVisualDescendants().OfType<TextBlock>());
            var border = underlay.GetVisualDescendants().OfType<Border>()
                .Single(visual => visual.Name == "PART_WindowBorder");

            Assert.Equal(30, chrome.TitleBarHeight);
            Assert.Equal(new Thickness(1), border.BorderThickness);
            Assert.Equal(new Thickness(8), platform.ShadowExtents);
            Assert.Equal(1, border.BoxShadow.Count);
            Assert.Equal(new Point(9, 39), window.Bounds.TopLeft);
            Assert.Equal(WindowDecorationsElementRole.TitleBar, platform.HitTest(Center(titleBar, host)));
            Assert.Equal(WindowDecorationsElementRole.ResizeNW, platform.HitTest(new Point(2, 2)));

            window.Title = "Updated title";
            window.ExtendClientAreaTitleBarHeightHint = 42;
            Layout(window);
            Assert.Equal(window.Title, title.Text);
            Assert.Equal(42, titleBar.Bounds.Height);
            Assert.Equal(30, Caption(overlay, "Close").Bounds.Height);

            var active = Assert.IsAssignableFrom<ISolidColorBrush>(titleBar.Background).Color;
            platform.Deactivate();
            Layout(window);
            Assert.NotEqual(active, Assert.IsAssignableFrom<ISolidColorBrush>(titleBar.Background).Color);
            var inactive = Assert.IsAssignableFrom<ISolidColorBrush>(titleBar.Background).Color;
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(inactive, Assert.IsAssignableFrom<ISolidColorBrush>(titleBar.Background).Color);

            window.WindowDecorations = WindowDecorations.BorderOnly;
            Layout(window);
            Assert.False(titleBar.IsEffectivelyVisible);
            Assert.False(Caption(overlay, "Close").IsEffectivelyVisible);
            Assert.Equal(new Point(9, 9), window.Bounds.TopLeft);

            platform.Request(null);
            Layout(window);
            Assert.Empty(Decorations(host));
            Assert.Equal(default, window.Bounds.TopLeft);
            Assert.Same(clientTemplate, window.Template);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FrameKeepsTransparentClientAndHonorsAnExplicitDecorationsTheme()
    {
        var window = Show(out var platform);
        try
        {
            window.Background = Brushes.Transparent;
            window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
            platform.NotifyTransparencyChanged();
            Assert.True(window.TryFindResource(typeof(WindowDrawnDecorations), out var resource));
            var theme = new ControlTheme(typeof(WindowDrawnDecorations))
            {
                BasedOn = Assert.IsType<ControlTheme>(resource),
                Setters = { new Setter(WindowDrawnDecorations.DefaultTitleBarHeightProperty, 34d) },
            };
            window.WindowDecorationsTheme = theme;
            platform.Request(AllParts);
            Layout(window);

            var host = window.GetVisualParent()!;
            var chrome = Assert.Single(Decorations(host));
            Assert.Same(theme, chrome.Theme);
            Assert.Equal(34, chrome.TitleBarHeight);
            using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(host.Bounds.Size, 1));
            bitmap.Render(host);
            using var png = new MemoryStream();
            bitmap.Save(png, new PngBitmapEncoderOptions());
            png.Position = 0;
            using var frame = SKBitmap.Decode(png);
            Assert.Equal(0, frame.GetPixel(210, 140).Alpha);      // Clear client
            Assert.InRange(frame.GetPixel(4, 140).Alpha, 1, 254); // Shadow outside the frame
            Assert.Equal(255, frame.GetPixel(8, 140).Alpha);      // Frame stroke
            Assert.Equal(255, frame.GetPixel(210, 20).Alpha);     // Titlebar
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CaptionButtons_UseNativeCapabilitiesAndPointerActions()
    {
        var window = Show(out var platform);
        try
        {
            platform.Request(AllParts);
            Layout(window);
            var host = window.GetVisualParent()!;
            var chrome = Assert.Single(Decorations(host));
            var overlay = chrome.Content!.Overlay!;
            var popover = chrome.Content.FullscreenPopover!;
            var max = Caption(overlay, "Maximize");
            var min = Caption(overlay, "Minimize");
            var glyph = Assert.IsType<Path>(max.Content);
            var maximize = glyph.Data;
            Assert.NotNull(glyph.Fill);

            platform.SetAllowedActions(PlatformAllowedWindowActions.Maximize);
            Assert.False(min.IsEffectivelyVisible);
            Assert.False(Caption(overlay, "FullScreen").IsEffectivelyVisible);
            platform.SetAllowedActions(PlatformAllowedWindowActions.All);
            window.CanMaximize = false;
            Assert.True(max.IsEffectivelyVisible);
            Assert.False(max.IsEnabled);
            window.CanMaximize = true;

            Click(max);
            Assert.Equal(WindowState.Maximized, window.WindowState);
            Assert.NotSame(maximize, glyph.Data);
            Assert.Equal(default, chrome.FrameThickness);
            Assert.Equal(default, platform.ShadowExtents);
            Click(max);
            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.Same(maximize, glyph.Data);

            Click(min);
            Assert.Equal(WindowState.Minimized, window.WindowState);
            window.WindowState = WindowState.Normal;
            Layout(window);

            Click(Caption(overlay, "FullScreen"));
            Assert.Equal(WindowState.FullScreen, window.WindowState);
            Assert.False(overlay.IsEffectivelyVisible);
            Assert.False(popover.IsEffectivelyVisible);
            platform.MovePointer(new Point(120, 0.5));
            Layout(window);
            Assert.True(popover.IsEffectivelyVisible);
            Click(Caption(popover, "PopoverFullScreen"));
            Assert.Equal(WindowState.Normal, window.WindowState);

            var closed = false;
            window.Closed += (_, _) => closed = true;
            Click(Caption(overlay, "Close"));
            Assert.True(closed);

            void Click(Button button)
            {
                Assert.True(button.IsEffectivelyVisible);
                platform.Click(Center(button, host));
                if (window.PlatformImpl != null)
                    Layout(window);
            }
        }
        finally { if (window.PlatformImpl != null) window.Close(); }
    }

    private static Window Show(out DrawnDecorationsPlatform platform)
    {
        var headless = AvaloniaLocator.Current.GetRequiredService<IWindowingPlatform>().CreateWindow();
        var window = new Window(DrawnDecorationsPlatform.Wrap(headless, out platform))
        {
            Width = 420,
            Height = 280,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Styles.Add(new MaterialTheme());
        window.Show();
        Layout(window);
        return window;
    }

    private static IEnumerable<WindowDrawnDecorations> Decorations(Visual host) =>
        ((ILogical)host).LogicalChildren.OfType<WindowDrawnDecorations>();

    private static Button Caption(Control layer, string name) =>
        layer.GetVisualDescendants().OfType<Button>().Single(button => button.Name == $"PART_{name}Button");

    private static Point Center(Control control, Visual host) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), host)!.Value;

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
