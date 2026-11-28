using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation;

// InteractiveComponentSize.kt's two minimum-interactive alignment lines. Their merge
// operation is min, and each descendant's line is translated into the queried layout.
internal interface IMinimumInteractiveLayout
{
    Point? MinimumInteractivePadding { get; }
}

internal static class MinimumInteractiveAlignment
{
    internal static Point Read(Control root)
    {
        return TryRead(root, out var lines) ? lines : default;
    }

    internal static bool TryRead(Control root, out Point lines)
    {
        double x = double.PositiveInfinity, y = double.PositiveInfinity;
        foreach (var control in root.GetVisualDescendants().Prepend(root).OfType<Control>())
        {
            if (control is not IMinimumInteractiveLayout { MinimumInteractivePadding: { } padding }) continue;
            if (control.TranslatePoint(padding, root) is not { } offset) continue;
            x = Math.Min(x, offset.X);
            y = Math.Min(y, offset.Y);
        }
        lines = double.IsPositiveInfinity(x) ? default : new Point(x, y);
        return !double.IsPositiveInfinity(x);
    }
}
