// Core SyntheticEventSender.skiko.kt and HitPathTracker.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Material3Expressive.Foundation.Input;

// A layout change can move the captured target (or its hit child) under a
// stationary mouse. Repeat the original sample only if its local position changed.
internal sealed class MouseDragObserver : IDisposable
{
    private readonly Control _target;
    private readonly Visual? _source;
    private readonly TopLevel? _root;
    private readonly Action _repeat;
    private Point _position;
    private (Point? Target, Point? Source) _local;

    internal MouseDragObserver(Control target, Visual? source, Action repeat)
    {
        _target = target;
        _source = source;
        _root = TopLevel.GetTopLevel(target);
        _repeat = repeat;
        target.LayoutUpdated += LayoutUpdated;
    }

    // SyntheticEventSender sends the missing mouse displacement before Up.
    // Compare in window coordinates so moving the target alone cannot create one.
    internal static bool NeedsFinalMove(PointerReleasedEventArgs e, Point lastWindowPosition) =>
        e.Pointer.Type == PointerType.Mouse && e.GetPosition(null) != lastWindowPosition;

    internal void Moved(PointerEventArgs e)
    {
        _position = e.GetPosition(_root);
        _local = LocalPosition();
    }

    private (Point?, Point?) LocalPosition() =>
        (_root?.TranslatePoint(_position, _target), _source is null ? null : _root?.TranslatePoint(_position, _source));

    private void LayoutUpdated(object? sender, EventArgs e)
    {
        var local = LocalPosition();
        if (_local == local) return;
        _local = local;
        _repeat();
    }

    public void Dispose() => _target.LayoutUpdated -= LayoutUpdated;
}
