using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Input;

internal readonly record struct DragExtent(float WidthPx, double Density)
{
    internal float Project(float value, DragExtent source) => WidthPx == source.WidthPx ? value :
        source.WidthPx > 0 ? value / source.WidthPx * WidthPx : 0;
}

/// <summary>
/// The first measured view supplies physical coordinates until another view starts a gesture.
/// Other layouts only project the offset. An attached view may not have been measured yet.
/// </summary>
internal sealed class DragCoordinates<T> where T : Control
{
    private readonly Dictionary<T, DragExtent> _sizes = [];
    private T? _source;

    internal bool Measure(T view, double width, double density, out DragExtent size)
    {
        size = new((float)(width * density), density);
        // Standalone measurement must neither retain a view nor replace a live view's anchors.
        if (!view.IsAttachedToVisualTree()) return _source is null;
        _sizes[view] = size;
        return (_source ??= view) == view;
    }

    internal T? Remove(T view)
    {
        if (!_sizes.Remove(view) || view != _source) return null;
        _source = null;
        return _sizes.Keys.FirstOrDefault();
    }

    internal bool TakeOver(T view, out DragExtent size)
    {
        if (!_sizes.TryGetValue(view, out size) || _source == view) return false;
        _source = view;
        return true;
    }
}
