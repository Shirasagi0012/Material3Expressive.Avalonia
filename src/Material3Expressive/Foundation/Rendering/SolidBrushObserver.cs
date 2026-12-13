using Avalonia;
using Avalonia.Media;
using Avalonia.Utilities;

namespace Material3Expressive.Foundation.Rendering;

// Avalonia updates mutable solid brushes directly on the compositor. A custom
// operation that copies their color/opacity must also re-record its drawing.
internal sealed class SolidBrushObserver(AvaloniaObject brush, Action invalidate)
    : IWeakEventSubscriber<AvaloniaPropertyChangedEventArgs>
{
    private readonly AvaloniaObject _brush = brush;

    internal static void Track(ref SolidBrushObserver? current, IBrush? value, Action invalidate)
    {
        var mutable = value is ISolidColorBrush ? value as AvaloniaObject : null;
        if (ReferenceEquals(current?._brush, mutable)) return;
        if (current is not null) WeakEvents.AvaloniaPropertyChanged.Unsubscribe(current._brush, current);
        current = null;
        if (mutable is null) return;
        current = new(mutable, invalidate);
        WeakEvents.AvaloniaPropertyChanged.Subscribe(mutable, current);
    }

    void IWeakEventSubscriber<AvaloniaPropertyChangedEventArgs>.OnEvent(
        object? sender, WeakEvent ev, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == SolidColorBrush.ColorProperty || e.Property == Brush.OpacityProperty)
            invalidate();
    }
}
