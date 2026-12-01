using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Baseline;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeContentPageThemeTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void InsetsAffectOnlyTheBodyAndUpdateOncePerEdge(bool automaticallyApply)
    {
        var body = new Border();
        var page = new ContentPage
        {
            Content = body,
            TopCommandBar = new Border { Height = 28 },
            BottomCommandBar = new Border { Height = 36 },
            SafeAreaPadding = new Thickness(11, 17, 23, 31),
            Padding = new Thickness(3, 19, 7, 33),
            AutomaticallyApplySafeAreaPadding = automaticallyApply,
        };
        var window = Show(page);
        try
        {
            Assert.Null(page.Theme);
            var top = Part(page, "PART_TopCommandBar");
            var bottom = Part(page, "PART_BottomCommandBar");
            var presenter = Part(page, "PART_ContentPresenter");
            var width = page.Bounds.Width;
            var height = page.Bounds.Height;

            CheckLayout(automaticallyApply ? new Thickness(11, 19, 23, 33) : page.Padding);

            page.SafeAreaPadding = new Thickness(41, 5, 2, 37);
            CheckLayout(automaticallyApply ? new Thickness(41, 19, 7, 37) : page.Padding);

            page.AutomaticallyApplySafeAreaPadding = !automaticallyApply;
            CheckLayout(automaticallyApply ? page.Padding : new Thickness(41, 19, 7, 37));

            page.Padding = new Thickness(13, 7, 29, 9);
            CheckLayout(automaticallyApply ? page.Padding : new Thickness(41, 7, 29, 37));

            page.AutomaticallyApplySafeAreaPadding = true;
            CheckLayout(new Thickness(41, 7, 29, 37));
            page.SafeAreaPadding = default;
            CheckLayout(page.Padding);

            void CheckLayout(Thickness expected)
            {
                Layout(window);
                Assert.Same(body, presenter.Child);
                Assert.Equal(expected, presenter.Padding);
                Assert.Equal(default, top.Padding);
                Assert.Equal(default, bottom.Padding);
                Assert.Equal(new Rect(0, 0, width, 28), BoundsIn(top, page));
                Assert.Equal(new Rect(0, height - 36, width, 36), BoundsIn(bottom, page));
                Assert.Equal(new Rect(0, 28, width, height - 64), BoundsIn(presenter, page));
                Assert.Equal(new Rect(expected.Left, 28 + expected.Top,
                    width - expected.Left - expected.Right,
                    height - 64 - expected.Top - expected.Bottom), BoundsIn(body, page));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ContentTemplateAlignmentAndLocalThemeCanChange()
    {
        var page = new ContentPage
        {
            Content = "Riverside",
            ContentTemplate = new FuncDataTemplate<string>((stop, _) => new TextBlock { Text = stop }),
            HorizontalContentAlignment = HorizontalAlignment.Right,
            VerticalContentAlignment = VerticalAlignment.Bottom,
            Padding = new Thickness(9, 7, 11, 13),
        };
        var window = Show(page);
        try
        {
            var presenter = Part(page, "PART_ContentPresenter");
            Assert.Same(page.ContentTemplate, presenter.ContentTemplate);
            var text = Assert.IsType<TextBlock>(presenter.Child);
            Assert.Equal("Riverside", text.Text);
            Assert.Equal(page.Bounds.Width - 11, BoundsIn(text, page).Right);
            Assert.Equal(page.Bounds.Height - 13, BoundsIn(text, page).Bottom);

            page.ContentTemplate = new FuncDataTemplate<string>((stop, _) => new TextBlock { Text = $"Next stop: {stop}" });
            page.Content = "West End";
            Layout(window);
            Assert.Null(text.GetVisualParent());
            Assert.Equal("Next stop: West End", Assert.IsType<TextBlock>(presenter.Child).Text);

            page.ContentTemplate = null;
            var body = new Border();
            page.Content = body;
            page.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            page.VerticalContentAlignment = VerticalAlignment.Stretch;
            Layout(window);
            Assert.Same(body, presenter.Child);
            Assert.Equal(new Rect(page.Bounds.Size).Deflate(page.Padding), BoundsIn(body, page));
            Assert.False(Part(page, "PART_TopCommandBar").IsVisible);
            Assert.False(Part(page, "PART_BottomCommandBar").IsVisible);

            var localPresenter = new ContentPresenter { Name = "PART_ContentPresenter" };
            var theme = new ControlTheme(typeof(ContentPage));
            theme.Setters.Add(new Setter(ContentPage.TemplateProperty,
                new FuncControlTemplate<ContentPage>((_, scope) =>
                {
                    scope.Register("PART_ContentPresenter", localPresenter);
                    localPresenter.Bind(ContentPresenter.ContentProperty, new TemplateBinding(ContentPage.ContentProperty));
                    return localPresenter;
                })));
            page.Theme = theme;
            Layout(window);
            Assert.False(presenter.IsAttachedToVisualTree());
            Assert.Same(localPresenter, Part(page, "PART_ContentPresenter"));
            Assert.Same(body, localPresenter.Child);
            Assert.Equal(page.Padding, localPresenter.Padding);

            page.ClearValue(ContentPage.ThemeProperty);
            Layout(window);
            Assert.False(localPresenter.IsAttachedToVisualTree());
            var restored = Part(page, "PART_ContentPresenter");
            Assert.NotSame(presenter, restored);
            Assert.Same(body, restored.Child);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CommandBarsAndBodyButtonsReceiveInputAfterSlotChanges()
    {
        var topAction = new CommandBarToggleButton { Label = "Platform" };
        var topBar = new CommandBar();
        topBar.PrimaryCommands.Add(topAction);
        var bottomAction = new CommandBarButton { Label = "Save" };
        var bottomBar = new CommandBar();
        bottomBar.PrimaryCommands.Add(bottomAction);
        var body = new Button { Content = "Swap stops", HorizontalAlignment = HorizontalAlignment.Left };
        var bodyClicks = 0;
        body.Click += (_, _) => bodyClicks++;
        var bottomClicks = 0;
        bottomAction.Click += (_, _) => bottomClicks++;
        var page = new ContentPage { Content = body, Padding = new Thickness(16) };
        var window = Show(page);
        try
        {
            var top = Part(page, "PART_TopCommandBar");
            var bottom = Part(page, "PART_BottomCommandBar");
            var presenter = Part(page, "PART_ContentPresenter");
            Assert.False(top.IsVisible);
            Assert.False(bottom.IsVisible);
            Assert.Equal(new Rect(page.Bounds.Size), BoundsIn(presenter, page));

            page.TopCommandBar = topBar;
            page.BottomCommandBar = bottomBar;
            Layout(window);
            Assert.Same(topBar, top.Child);
            Assert.Same(bottomBar, bottom.Child);
            Assert.True(top.IsVisible);
            Assert.True(bottom.IsVisible);
            Assert.Equal(0, BoundsIn(topBar, page).Y);
            Assert.Equal(page.Bounds.Height, BoundsIn(bottomBar, page).Bottom);
            Assert.Equal(BoundsIn(topBar, page).Bottom, BoundsIn(presenter, page).Y);
            Assert.Equal(BoundsIn(bottomBar, page).Y, BoundsIn(presenter, page).Bottom);

            Click(window, topAction);
            Assert.True(topAction.IsChecked);
            Assert.True(topAction.IsFocused);
            Press(window, Key.Space, PhysicalKey.Space);
            Assert.False(topAction.IsChecked);

            Click(window, body);
            Assert.Equal(1, bodyClicks);
            Press(window, Key.Space, PhysicalKey.Space);
            Assert.Equal(2, bodyClicks);
            Click(window, bottomAction);
            Assert.Equal(1, bottomClicks);

            var replacementAction = new CommandBarToggleButton { Label = "Time" };
            var replacementBar = new CommandBar();
            replacementBar.PrimaryCommands.Add(replacementAction);
            page.TopCommandBar = replacementBar;
            page.BottomCommandBar = null;
            Layout(window);
            Assert.Null(topBar.GetVisualParent());
            Assert.Null(bottomBar.GetVisualParent());
            Assert.Same(replacementBar, top.Child);
            Assert.Null(bottom.Child);
            Assert.False(bottom.IsVisible);
            Assert.Equal(page.Bounds.Height, BoundsIn(presenter, page).Bottom);
            Click(window, replacementAction);
            Assert.True(replacementAction.IsChecked);

            page.TopCommandBar = null;
            Layout(window);
            Assert.Null(replacementBar.GetVisualParent());
            Assert.False(top.IsVisible);
            Assert.Equal(new Rect(page.Bounds.Size), BoundsIn(presenter, page));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MaterialColorsRenderInBothVariantsAndRespectLocalProperties()
    {
        var body = new TextBlock { Text = "Riverside" };
        var page = new ContentPage { Content = body, Padding = new Thickness(16) };
        var window = Show(page);
        window.Background = Brushes.Fuchsia;
        try
        {
            var presenter = Part(page, "PART_ContentPresenter");
            var scheme = new ColorScheme();
            SKColor? previous = null;
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                Layout(window);
                Assert.True(scheme.TryGetToken(MaterialTokens.Sys.Color.Surface, variant, out var surface));
                Assert.True(scheme.TryGetToken(MaterialTokens.Sys.Color.OnSurface, variant, out var onSurface));
                Assert.Equal(Assert.IsType<Color>(onSurface), Assert.IsAssignableFrom<ISolidColorBrush>(body.Foreground).Color);
                Assert.Same(page.Background, presenter.Background);
                var background = Assert.IsType<Color>(surface);
                var pixel = PixelAt(new Point(10, 80));
                Assert.Equal(new SKColor(background.R, background.G, background.B, background.A), pixel);
                Assert.NotEqual(previous, pixel);
                previous = pixel;
            }

            page.Background = Brushes.Blue;
            page.Foreground = Brushes.Orange;
            page.BorderBrush = Brushes.Green;
            page.BorderThickness = new Thickness(3);
            page.CornerRadius = new CornerRadius(8);
            Layout(window);
            Assert.Same(Brushes.Blue, presenter.Background);
            Assert.Same(Brushes.Orange, body.Foreground);
            Assert.Same(Brushes.Green, presenter.BorderBrush);
            Assert.Equal(page.BorderThickness, presenter.BorderThickness);
            Assert.Equal(page.CornerRadius, presenter.CornerRadius);
            Assert.Equal(SKColors.Blue, PixelAt(new Point(10, 80)));
            Assert.Equal(SKColors.Green, PixelAt(new Point(1, 80)));

            SKColor PixelAt(Point point)
            {
                var pixel = page.TranslatePoint(point, window)!.Value;
                using var frame = window.CaptureRenderedFrame()!;
                using var stream = new MemoryStream();
                frame.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);
                return bitmap.GetPixel((int)pixel.X, (int)pixel.Y);
            }
        }
        finally { window.Close(); }
    }

    private static ContentPresenter Part(ContentPage page, string name) =>
        Assert.Single(page.GetVisualDescendants().OfType<ContentPresenter>(),
            presenter => presenter.Name == name && presenter.TemplatedParent == page);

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

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow { Width = 400, Height = 250, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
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
