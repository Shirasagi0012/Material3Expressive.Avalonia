// TwoDimensionalFocusSearch.kt and LazyLayoutBeyondBoundsModifierLocal.kt,
// pinned AndroidX baseline, Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Input;

// Capture before temporarily extending the viewport. Placement can change
// the focused element's bounds during the search (especially going backwards).
internal sealed class LazyLayoutFocus(Control focused, NavigationDirection direction, float density)
{
    private readonly FocusBounds? _source = Project(focused, direction, density);
    internal bool HasSource => _source.HasValue;
    internal static int ExtraItemLimit(int itemsPerViewport) => 2 * Math.Max(1, itemsPerViewport);

    // Project the search axis onto increasing coordinates. The same inequalities
    // now cover all four branches of TwoDimensionalFocusSearch.kt, including RTL.
    private readonly record struct FocusBounds(float Near, float Far, float Start, float End)
    {
        public float Center => Start + (End - Start) / 2;
    }

    private static FocusBounds? Project(Control control, NavigationDirection direction, float density)
    {
        if (TopLevel.GetTopLevel(control) is not { } root || control.TransformToVisual(root) is not { } transform) return null;
        var rect = new Rect(control.Bounds.Size).TransformToAABB(transform);
        float left = (float)rect.Left * density, right = (float)rect.Right * density;
        float top = (float)rect.Top * density, bottom = (float)rect.Bottom * density;
        return direction switch
        {
            NavigationDirection.Right => new(left, right, top, bottom),
            NavigationDirection.Left => new(-right, -left, top, bottom),
            NavigationDirection.Down => new(top, bottom, left, right),
            NavigationDirection.Up => new(-bottom, -top, left, right),
            _ => null
        };
    }

    internal Control? Find(IEnumerable<Control> containers)
    {
        if (_source is not { } source) return null;
        Control? best = null;
        FocusBounds bestRect = default;
        foreach (var container in containers)
            Visit(container);
        return best;

        void Visit(Visual visual)
        {
            if (!visual.IsEffectivelyVisible || visual is Control { IsEffectivelyEnabled: false } ||
                ReferenceEquals(visual, focused)) return;
            if (visual is Control { Focusable: true, IsKeyboardFocusWithin: false } candidate)
            {
                // A focusable parent is itself the destination when entering a subtree.
                if (Project(candidate, direction, density) is { } rect && source.Far < rect.Far &&
                    (source.Near < rect.Near || source.Far <= rect.Near) &&
                    (best is null || BeamBeats(rect, bestRect) ||
                     !BeamBeats(bestRect, rect) && Distance(rect) < Distance(bestRect)))
                {
                    best = candidate;
                    bestRect = rect;
                }
                return;
            }
            foreach (var child in visual.GetVisualChildren()) Visit(child);
        }

        bool Overlaps(FocusBounds rect) => rect.End > source.Start && rect.Start < source.End;
        float Major(FocusBounds rect) => MathF.Max(0, rect.Near - source.Far);

        bool BeamBeats(FocusBounds a, FocusBounds b) =>
            Overlaps(a) && !Overlaps(b) && (b.Near < source.Far ||
                direction is NavigationDirection.Left or NavigationDirection.Right ||
                Major(a) < MathF.Max(1, b.Far - source.Far));

        long Distance(FocusBounds rect)
        {
            var major = (long)Major(rect);
            var minor = (long)(source.Center - rect.Center);
            return 13 * major * major + minor * minor;
        }
    }
}
