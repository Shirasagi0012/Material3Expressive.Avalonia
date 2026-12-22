using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>A private visual bridge; effects never replace the user's transform or opacity.</summary>
internal sealed class EnterExitSurface : Control
{
    internal bool OwnsLogicalChild { get; set; } = true;
    private Control? _child;

    public Control? Child
    {
        get => _child;
        set
        {
            if (ReferenceEquals(_child, value)) return;
            if (_child is { })
            {
                VisualChildren.Remove(_child);
                if (OwnsLogicalChild) LogicalChildren.Remove(_child);
            }

            _child = value;
            if (value is { })
            {
                VisualChildren.Add(value);
                if (OwnsLogicalChild) LogicalChildren.Add(value);
            }

            InvalidateMeasure();
        }
    }

    internal void ShowVeil(Control layer, bool visible)
    {
        if (visible) VisualChildren.Add(layer);
        else VisualChildren.Remove(layer);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not { } child) return default;
        child.Measure(availableSize);
        return child.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
