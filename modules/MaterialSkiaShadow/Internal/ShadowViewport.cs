using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace MaterialSkiaShadow.Internal;

// An Avalonia parent can change scale without invalidating any child's drawing list.
// Track only while the owner casts a shadow. Keep the original chain for teardown
// because its parents may already be detached when the owner leaves the visual tree.
internal sealed class ShadowViewport : IDisposable
{
    private readonly Visual _owner;
    private readonly TopLevel _root;
    private readonly List<Visual> _ancestors = [];

    public ShadowViewport(Visual owner, TopLevel root)
    {
        _owner = owner;
        _root = root;
        root.ScalingChanged += Invalidate;
        root.PropertyChanged += ViewportChanged;
        owner.DetachedFromVisualTree += Detached;
        // Visual invalidates its own drawing for a local transform change.
        EventHandler<AvaloniaPropertyChangedEventArgs> handler = TransformChanged;
        for (var current = owner.GetVisualParent(); current is not null && current != root; current = current.GetVisualParent())
        {
            _ancestors.Add(current);
            current.PropertyChanged += handler;
            if (current.RenderTransform is Transform transform and not TranslateTransform)
                transform.Changed += Invalidate;
        }
    }

    private void ViewportChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty) _owner.InvalidateVisual();
    }

    private void TransformChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.RenderTransformProperty)
        {
            if (e.OldValue is Transform old and not TranslateTransform) old.Changed -= Invalidate;
            if (e.NewValue is Transform current and not TranslateTransform) current.Changed += Invalidate;
            _owner.InvalidateVisual();
        }
        else if (e.Property == Visual.HasMirrorTransformProperty)
            _owner.InvalidateVisual();
    }

    private void Invalidate(object? sender, EventArgs e) => _owner.InvalidateVisual();

    private void Detached(object? sender, VisualTreeAttachmentEventArgs e) => Dispose();

    public void Dispose()
    {
        _owner.DetachedFromVisualTree -= Detached;
        _root.ScalingChanged -= Invalidate;
        _root.PropertyChanged -= ViewportChanged;
        EventHandler<AvaloniaPropertyChangedEventArgs> handler = TransformChanged;
        foreach (var visual in _ancestors)
        {
            visual.PropertyChanged -= handler;
            if (visual.RenderTransform is Transform transform and not TranslateTransform)
                transform.Changed -= Invalidate;
        }
        _ancestors.Clear();
    }
}
