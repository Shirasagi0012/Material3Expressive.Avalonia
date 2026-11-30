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
            var surface = Assert.IsType<MaterialSurface>(Assert.Single(root.Children));
            Assert.Equal(new Size(40, 40), surface.Bounds.Size);
            Assert.Equal(3, surface.ShadowElevation);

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
            Assert.Equal(1, requests);
            Assert.Equal(RefreshVisualizerState.Refreshing, GetState(visualizer));
            first!.Complete();
            Assert.Equal(RefreshVisualizerState.Refreshing, GetState(visualizer));
            second!.Complete();
            Assert.Equal(RefreshVisualizerState.Idle, GetState(visualizer));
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
            var surface = Assert.IsType<MaterialSurface>(Assert.Single(root.Children));
            var glyph = Assert.IsType<Avalonia.Controls.Shapes.Path>(surface.Child);
            var lightBackground = ColorOf(surface.Background);
            var lightForeground = ColorOf(glyph.Fill);

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(lightBackground, ColorOf(surface.Background));
            Assert.NotEqual(lightForeground, ColorOf(glyph.Fill));
            Assert.Equal(ColorOf(visualizer.Foreground), ColorOf(glyph.Fill));

            visualizer.Foreground = Brushes.Fuchsia;
            Assert.Equal(Brushes.Fuchsia.Color, ColorOf(glyph.Fill));

            var custom = new Border { Width = 24, Height = 24 };
            visualizer.Content = custom;
            Layout(window);
            Assert.Same(custom, Assert.Single(root.Children));
            Assert.False(surface.IsAttachedToVisualTree());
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

    private static RefreshVisualizerState GetState(RefreshVisualizer visualizer) =>
        visualizer.GetValue(RefreshVisualizer.RefreshVisualizerStateProperty);

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
}
