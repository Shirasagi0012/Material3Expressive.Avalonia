using System.Collections.Specialized;
using Avalonia;
using Avalonia.Media;
using Avalonia.Utilities;

namespace Material3Expressive.Foundation.Rendering;

// Avalonia serializes mutable brushes directly to the compositor. Code that
// records brush parameters must invalidate its own snapshot.
internal sealed class BrushSnapshotObserver(AvaloniaObject brush, Action invalidate)
    : IWeakEventSubscriber<EventArgs>
{
    private static readonly WeakEvent<Transform, EventArgs> TransformChanged =
        WeakEvent.Register<Transform>((t, handler) => t.Changed += handler, (t, handler) => t.Changed -= handler);

    private readonly AvaloniaObject _brush = brush;
    private Transform? _transform;
    private GradientStops? _stops;
    private GradientStop[]? _items;

    internal static void Track(ref BrushSnapshotObserver? current, IBrush? value, Action invalidate,
        bool includePatterns = false)
    {
        var mutable = value is ISolidColorBrush || (includePatterns && value is GradientBrush or TileBrush)
            ? value as AvaloniaObject : null;
        if (ReferenceEquals(current?._brush, mutable)) return;
        if (current is not null)
        {
            WeakEvents.AvaloniaPropertyChanged.Unsubscribe(current._brush, current);
            current.ObserveDetails(null);
        }
        current = null;
        if (mutable is null) return;
        current = new(mutable, invalidate);
        WeakEvents.AvaloniaPropertyChanged.Subscribe(mutable, current);
        if (mutable is GradientBrush or TileBrush) current.ObserveDetails((Brush)mutable);
    }

    private void ObserveDetails(Brush? brush)
    {
        if (_transform is not null) TransformChanged.Unsubscribe(_transform, this);
        if (_stops is not null) WeakEvents.CollectionChanged.Unsubscribe(_stops, this);
        if (_items is not null)
            foreach (var stop in _items) WeakEvents.AvaloniaPropertyChanged.Unsubscribe(stop, this);

        _transform = brush?.Transform as Transform;
        _stops = (brush as GradientBrush)?.GradientStops;
        _items = _stops?.Distinct().ToArray();
        if (_transform is not null) TransformChanged.Subscribe(_transform, this);
        if (_stops is not null) WeakEvents.CollectionChanged.Subscribe(_stops, this);
        if (_items is not null)
            foreach (var stop in _items) WeakEvents.AvaloniaPropertyChanged.Subscribe(stop, this);
    }

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e)
    {
        if (_brush is GradientBrush or TileBrush)
        {
            if (e is NotifyCollectionChangedEventArgs || e is AvaloniaPropertyChangedEventArgs change &&
                (change.Property == GradientBrush.GradientStopsProperty || change.Property == Brush.TransformProperty))
                ObserveDetails((Brush)_brush);
            invalidate();
        }
        else if (e is AvaloniaPropertyChangedEventArgs property &&
                 (property.Property == SolidColorBrush.ColorProperty || property.Property == Brush.OpacityProperty))
            invalidate();
    }
}
