// Fixed AnimateWithFadingModifier.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

internal sealed class PaneExpansionHandleSlot : Border
{
    private readonly TargetBasedAnimation<float> _fade = new(new TweenSpec<float>(), new FloatConverter(), -1, 1);
    private readonly Decorator _artwork = new();
    private PixelPoint? _original, _target;
    private Vector _offset;

    internal Control? Content
    {
        get => Child == _artwork ? _artwork.Child : Child;
        set
        {
            _artwork.Child = null;
            Child = null;
            if (value is PaneExpansionDragHandle)
            {
                _artwork.Child = value;
                Child = _artwork;
            }
            else Child = value;
            Background = value is PaneExpansionDragHandle ? Brushes.Transparent : null;
            ResetMotion();
        }
    }

    internal PaneExpansionHandleSlot() => RenderOptions.SetRequiresFullOpacityHandling(this, true);

    internal void ResetMotion()
    {
        _original = _target = null;
        SetPlacement(default, 1);
    }

    internal void UpdatePlacement(PixelPoint position, float progress, float density, bool rtl)
    {
        if (Child != _artwork) return;
        if (position != _target)
        {
            _original = _target;
            _target = position;
        }
        if (_original is not { } from || from == position || progress == 1)
        {
            SetPlacement(default, 1);
            return;
        }

        var value = _fade.GetValue(TimeSpan.FromTicks((long)(_fade.Duration.Ticks * progress)));
        var offset = value > 0 ? default : new Vector(
            (from.X - position.X) * (rtl ? -1 : 1) / (double)density, (from.Y - position.Y) / (double)density);
        SetPlacement(offset, MathF.Abs(value));
    }

    private void SetPlacement(Vector offset, float opacity)
    {
        _artwork.Opacity = opacity;
        if (offset == _offset) return;
        _offset = offset;
        InvalidateArrange();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(new Point(_offset.X, _offset.Y), finalSize));
        return finalSize;
    }

    // Draggable precedes animateWithFading. Its target remains at the new layout position
    // while the artwork can still be drawn at the previous position.
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Source == this && Content is PaneExpansionDragHandle handle) handle.BeginPointer(e);
    }
}
