using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Baseline;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeFlyoutPresenterThemeTests
{
    [AvaloniaFact]
    public void ButtonFlyout_UsesMaterialSurfaceAndNativeFocusAndDismissal()
    {
        var content = new Button { Content = "Apply" };
        var flyout = new Flyout { Content = content, Placement = PlacementMode.Bottom };
        var trigger = CreateTrigger(flyout);
        var outside = new Button
        {
            Content = "Outside",
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
        };
        int outsideClicks = 0;
        outside.Click += (_, _) => outsideClicks++;
        var window = CreateWindow(new Grid { Children = { trigger, outside } });
        try
        {
            Click(window, trigger);
            Assert.True(flyout.IsOpen);
            Assert.True(flyout.Popup.IsUsingOverlayLayer);
            var presenter = Assert.IsType<FlyoutPresenter>(flyout.Popup.Child);
            var surface = Assert.Single(presenter.GetVisualDescendants().OfType<MaterialSurface>(),
                surface => surface.TemplatedParent == presenter);
            Assert.Same(content, presenter.Presenter!.Child);
            var contentOrigin = content.TranslatePoint(default, surface)!.Value;
            Assert.Equal(presenter.Padding.Left, contentOrigin.X);
            Assert.Equal(presenter.Padding.Top, contentOrigin.Y);
            Assert.Equal(trigger.TranslatePoint(new Point(0, trigger.Bounds.Height), window)!.Value.Y,
                surface.TranslatePoint(default, window)!.Value.Y);
            Assert.True(content.Bounds.Width > 0);
            Assert.False(presenter.ClipToBounds);
            Assert.True(surface.ShadowElevation > 0);
            Assert.Same(content, window.FocusManager!.GetFocusedElement());

            var colors = new ColorScheme();
            AssertColors(ThemeVariant.Light);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            AssertColors(ThemeVariant.Dark);

            Press(Key.Escape, PhysicalKey.Escape);
            Assert.False(flyout.IsOpen);
            Assert.Same(trigger, window.FocusManager.GetFocusedElement());

            Press(Key.Enter, PhysicalKey.Enter);
            Assert.True(flyout.IsOpen);
            Assert.Same(content, window.FocusManager.GetFocusedElement());
            Click(window, outside);
            Assert.False(flyout.IsOpen);
            Assert.False(content.IsFocused);
            Assert.Equal(0, outsideClicks);
            Click(window, outside);
            Assert.Equal(1, outsideClicks);

            void Press(Key key, PhysicalKey physicalKey)
            {
                window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
                window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
                Layout(window);
            }

            void AssertColors(ThemeVariant variant)
            {
                Assert.Equal(variant, presenter.ActualThemeVariant);
                Assert.True(colors.TryGetToken(MaterialTokens.Sys.Color.SurfaceContainerHigh, variant, out var background));
                Assert.True(colors.TryGetToken(MaterialTokens.Sys.Color.OnSurface, variant, out var foreground));
                Assert.Equal(Assert.IsType<Color>(background), Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background).Color);
                Assert.Equal(Assert.IsType<Color>(foreground), Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Foreground).Color);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PresenterClass_CanConstrainAndStyleTheViewportForAnExplicitContentTemplate()
    {
        var data = "Details";
        var contentTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock
        {
            Text = value,
            Height = 180,
            Foreground = Brushes.Blue,
        });
        var flyout = new Flyout { Content = data, ContentTemplate = contentTemplate };
        flyout.FlyoutPresenterClasses.Add("preview");
        var trigger = CreateTrigger(flyout);
        var window = CreateWindow(trigger);
        window.Styles.Add(new Style(selector => selector.OfType<FlyoutPresenter>().Class("preview"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Pink),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Red),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4)),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(5, 6)),
                new Setter(Layoutable.MaxHeightProperty, 100d),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Right),
                new Setter(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled),
            },
        });
        try
        {
            Click(window, trigger);
            var presenter = Assert.IsType<FlyoutPresenter>(flyout.Popup.Child);
            var surface = Assert.Single(presenter.GetVisualDescendants().OfType<MaterialSurface>());
            var scrollViewer = Assert.Single(presenter.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.Same(Brushes.Pink, surface.Background);
            Assert.Same(Brushes.Red, surface.BorderBrush);
            Assert.Equal(new Thickness(1), surface.BorderThickness);
            Assert.Equal(new CornerRadius(4), surface.CornerRadius);
            Assert.Equal(100, presenter.Bounds.Height);
            Assert.Equal(ScrollBarVisibility.Disabled, scrollViewer.HorizontalScrollBarVisibility);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            Assert.Equal(new Thickness(5, 6), presenter.Presenter!.Margin);
            Assert.Equal(HorizontalAlignment.Right, presenter.Presenter.HorizontalAlignment);
            Assert.Same(contentTemplate, presenter.Presenter.ContentTemplate);
            var content = Assert.IsType<TextBlock>(presenter.Presenter.Child);
            Assert.Equal(data, content.Text);
            Assert.Same(Brushes.Blue, content.Foreground);

            flyout.Content = "Updated details";
            Layout(window);
            Assert.Equal("Updated details", Assert.IsType<TextBlock>(presenter.Presenter.Child).Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitPresenterTheme_ReplacesTheMaterialTemplate()
    {
        var theme = new ControlTheme(typeof(FlyoutPresenter))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Gold),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(3)),
            },
        };
        var content = new TextBlock { Text = "Custom popup" };
        var flyout = new Flyout { Content = content, FlyoutPresenterTheme = theme };
        var trigger = CreateTrigger(flyout);
        var window = CreateWindow(trigger);
        try
        {
            Click(window, trigger);
            Assert.True(flyout.IsOpen);
            var presenter = Assert.IsType<FlyoutPresenter>(flyout.Popup.Child);
            Assert.Same(theme, presenter.Theme);
            Assert.Empty(presenter.GetVisualDescendants().OfType<MaterialSurface>());
            Assert.Same(Brushes.Gold, presenter.Presenter!.Background);
            Assert.Equal(new Thickness(3), presenter.Presenter.Padding);
            Assert.Same(content, presenter.Presenter.Child);
        }
        finally { window.Close(); }
    }

    private static Button CreateTrigger(Flyout flyout) => new()
    {
        Content = "Open",
        Flyout = flyout,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Window CreateWindow(Control content)
    {
        var window = new Window
        {
            Width = 420,
            Height = 320,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = content,
        };
        AnimationScope.Initialize(window);
        window.Styles.Add(new MaterialTheme());
        window.Show();
        Layout(window);
        return window;
    }

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
