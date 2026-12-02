using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeRefreshVisualizerThemeTests
{
    [AvaloniaTheory]
    [InlineData(PullDirection.TopToBottom, HorizontalAlignment.Stretch, VerticalAlignment.Top)]
    [InlineData(PullDirection.BottomToTop, HorizontalAlignment.Stretch, VerticalAlignment.Bottom)]
    [InlineData(PullDirection.LeftToRight, HorizontalAlignment.Left, VerticalAlignment.Stretch)]
    [InlineData(PullDirection.RightToLeft, HorizontalAlignment.Right, VerticalAlignment.Stretch)]
    public void DefaultVisualizerUsesNativePartsAndWaitsForAllDeferrals(
        PullDirection direction, HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        var container = CreateContainer(direction);
        var window = Show(container);
        try
        {
            var visualizer = Assert.IsType<RefreshVisualizer>(container.Visualizer);
            var presenter = FindGrid(container, "PART_RefreshVisualizerPresenter");
            Assert.Equal(horizontal, presenter.HorizontalAlignment);
            Assert.Equal(vertical, presenter.VerticalAlignment);
            Assert.Same(visualizer, Assert.Single(presenter.Children));
            Assert.False(visualizer.IsHitTestVisible);
            Assert.False(visualizer.IsTabStop);

            var root = FindGrid(visualizer, "PART_Root");
            Assert.Equal(80, root.MinHeight);
            var glyph = Assert.IsType<Avalonia.Controls.Shapes.Path>(Assert.Single(root.Children));
            Assert.Equal(new Size(16, 16), glyph.Bounds.Size);

            var surface = FindSurface(visualizer);
            Assert.True(surface.IsVisible);
            Assert.False(surface.ApplyTonalElevation);
            Assert.Equal(new Size(40, 40), surface.Bounds.Size);
            Assert.Equal(0, surface.ShadowElevation);
            Assert.Null(surface.Child);
            Assert.Equal(1, root.Opacity);

            RefreshCompletionDeferral? first = null;
            RefreshCompletionDeferral? second = null;
            var requests = 0;
            container.RefreshRequested += (_, e) =>
            {
                requests++;
                first = e.GetDeferral();
                second = e.GetDeferral();
            };

            Assert.Equal(RefreshVisualizerState.Idle, GetState(visualizer));
            visualizer.RequestRefresh();
            Layout(window);
            Assert.Equal(1, requests);
            Assert.Equal(RefreshVisualizerState.Refreshing, GetState(visualizer));
            Assert.Equal(3, surface.ShadowElevation);
            Assert.Equal(0, root.Opacity);
            var progress = Assert.IsType<CircularProgressIndicator>(surface.Child);
            Assert.True(progress.IsIndeterminate);
            Assert.Equal(16, progress.Width);
            Assert.Equal(16, progress.Height);
            Assert.Equal(2.5, progress.StrokeWidth);
            Assert.Equal(ColorOf(visualizer.Foreground), progress.Color);

            first!.Complete();
            Assert.Equal(RefreshVisualizerState.Refreshing, GetState(visualizer));
            Assert.Same(progress, surface.Child);

            second!.Complete();
            Layout(window);
            Assert.Equal(RefreshVisualizerState.Idle, GetState(visualizer));
            Assert.Equal(0, surface.ShadowElevation);
            Assert.Null(surface.Child);
            Assert.Equal(1, root.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DefaultPaintUpdatesWithThemeAndLocalForegroundAndContentTakePrecedence()
    {
        var container = CreateContainer(PullDirection.TopToBottom);
        var window = Show(container);
        try
        {
            var visualizer = Assert.IsType<RefreshVisualizer>(container.Visualizer);
            var root = FindGrid(visualizer, "PART_Root");
            var surface = FindSurface(visualizer);
            var glyph = Assert.IsType<Avalonia.Controls.Shapes.Path>(Assert.Single(root.Children));
            var lightBackground = ColorOf(surface.Background);
            var lightForeground = ColorOf(glyph.Fill);

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(lightBackground, ColorOf(surface.Background));
            Assert.NotEqual(lightForeground, ColorOf(glyph.Fill));
            Assert.Equal(ColorOf(visualizer.Foreground), ColorOf(glyph.Fill));

            RefreshCompletionDeferral? deferral = null;
            container.RefreshRequested += (_, e) => deferral = e.GetDeferral();
            visualizer.RequestRefresh();
            Layout(window);
            var progress = Assert.IsType<CircularProgressIndicator>(surface.Child);
            var darkProgressColor = progress.Color;
            Assert.Equal(ColorOf(visualizer.Foreground), darkProgressColor);

            window.RequestedThemeVariant = ThemeVariant.Light;
            Layout(window);
            Assert.NotEqual(darkProgressColor, progress.Color);
            Assert.Equal(ColorOf(visualizer.Foreground), progress.Color);

            visualizer.Foreground = Brushes.Fuchsia;
            Assert.Equal(Brushes.Fuchsia.Color, ColorOf(glyph.Fill));
            Assert.Equal(Brushes.Fuchsia.Color, progress.Color);

            deferral!.Complete();
            Layout(window);
            Assert.Null(surface.Child);

            var custom = new Border { Width = 24, Height = 24 };
            visualizer.Content = custom;
            Layout(window);
            Assert.Same(custom, Assert.Single(root.Children));
            Assert.False(surface.IsVisible);
            Assert.Equal(0, surface.ShadowElevation);
            Assert.Null(surface.Child);
            Assert.Equal(1, root.Opacity);

            visualizer.RequestRefresh();
            Layout(window);
            Assert.False(surface.IsVisible);
            Assert.Null(surface.Child);
            Assert.Equal(1, root.Opacity);
            deferral!.Complete();
            Layout(window);

            visualizer.ClearValue(ContentControl.ContentProperty);
            Layout(window);
            Assert.IsType<Avalonia.Controls.Shapes.Path>(Assert.Single(root.Children));
            Assert.True(surface.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DetachingWhileRefreshingUnmountsProgressIndicatorAndReattachingRestoresIt()
    {
        var container = CreateContainer(PullDirection.TopToBottom);
        var window = Show(container);
        try
        {
            var visualizer = Assert.IsType<RefreshVisualizer>(container.Visualizer);
            var surface = FindSurface(visualizer);
            RefreshCompletionDeferral? deferral = null;
            container.RefreshRequested += (_, e) => deferral = e.GetDeferral();

            visualizer.RequestRefresh();
            Layout(window);
            Assert.IsType<CircularProgressIndicator>(surface.Child);

            window.Content = null;
            Layout(window);
            Assert.Null(surface.Child);

            window.Content = container;
            Layout(window);
            Assert.IsType<CircularProgressIndicator>(surface.Child);

            deferral!.Complete();
            Layout(window);
            Assert.Null(surface.Child);
        }
        finally
        {
            window.Close();
        }
    }

    private static RefreshContainer CreateContainer(PullDirection direction) => new()
    {
        PullDirection = direction,
        Content = new ScrollViewer { Content = new Border { Width = 600, Height = 600 } }
    };

    private static Window Show(RefreshContainer container)
    {
        var window = new Window
        {
            Width = 320,
            Height = 240,
            RequestedThemeVariant = ThemeVariant.Light
        };
        AnimationScope.Initialize(window);
        window.Styles.Add(new MaterialTheme());
        window.Content = container;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static Grid FindGrid(Control control, string name) =>
        Assert.Single(control.GetVisualDescendants().OfType<Grid>(), grid => grid.Name == name);

    private static MaterialSurface FindSurface(Control control) =>
        Assert.Single(control.GetVisualDescendants().OfType<MaterialSurface>(), surface => surface.Name == "PART_Surface");

    private static RefreshVisualizerState GetState(RefreshVisualizer visualizer) =>
        visualizer.GetValue(RefreshVisualizer.RefreshVisualizerStateProperty);

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
}
