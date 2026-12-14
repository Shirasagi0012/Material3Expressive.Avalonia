using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SmoothScroll.Avalonia.Controls;

namespace SmoothScroll.Avalonia.Tests;

internal sealed class ScrollViewHost : IDisposable
{
    public ScrollViewHost(
        Size windowSize,
        Size contentSize,
        Action<ScrollView>? configure = null,
        bool renderInitially = true)
    {
        Content = new Border
        {
            Width = contentSize.Width,
            Height = contentSize.Height,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Red
        };
        View = new ScrollView
        {
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalScrollBarVisibility = ScrollBarVisibilityMode.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibilityMode.Hidden,
            Content = Content
        };
        configure?.Invoke(View);
        Window = new Window
        {
            Width = windowSize.Width,
            Height = windowSize.Height,
            WindowDecorations = WindowDecorations.None,
            Background = Brushes.Black,
            Content = View
        };
        Window.Show();
        if (renderInitially)
            Render();
    }

    public Border Content { get; }

    public ScrollView View { get; }

    public Window Window { get; }

    public void Render() => Capture().Dispose();

    public WriteableBitmap Capture() => Capture(Window);

    // Each Avalonia headless capture pumps jobs on both sides of a tick and
    // returns a new bitmap. Keep the four original turns and own every copy.
    internal static WriteableBitmap Capture(Window window)
    {
        for (var i = 0; i < 3; i++)
            window.CaptureRenderedFrame()?.Dispose();

        return window.CaptureRenderedFrame()
               ?? throw new InvalidOperationException("The headless renderer did not produce a frame.");
    }

    public string GetDiagnostics(Point point)
    {
        var presenter = View.Presenter as ScrollPresenter;
        var hit = Window.InputHitTest(point);
        var ancestors = hit is Visual visual
            ? string.Join(">", visual.GetVisualAncestors().Select(value => value.GetType().Name))
            : string.Empty;
        return $"View={View.Bounds}, Viewport={View.Viewport}, Extent={View.Extent}, Content={Content.Bounds}, "
               + $"PresenterLoaded={presenter?.IsLoaded}, ContentAttached={Content.IsAttachedToVisualTree()}, "
                + $"Hit={hit?.GetType().Name}, Ancestors={ancestors}.";
    }

    public ScrollBar GetScrollBar(Orientation orientation) =>
        View.GetVisualDescendants().OfType<ScrollBar>().Single(value => value.Orientation == orientation);

    public void Dispose() => Window.Close();
}
