using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// Experimental continuous-placement contribution on direct child edges. Return a finite physical
/// DIP offset from current input state (never animation samples or Bounds). Target policies place
/// children WITHOUT this offset; LookaheadPlacement.ArrangeChild applies it automatically.
/// Raise MotionFrameChanged for every input change, even when arrange is already invalid.
/// </summary>
public interface ILookaheadMotionFrameProvider : ILookaheadPlacementHost
{
    Vector GetMotionFrameOffset(Control child);
    event EventHandler? MotionFrameChanged;
}

internal interface ILookaheadMotionFrameObserver
{
    void InvalidateMotionFrame();
}

/// <summary>Experimental translation-only coordinates within one cooperative target tree.
/// Render transforms, RTL mirroring and unregistered native scrolling are not included.</summary>
public static class LookaheadCoordinates
{
    /// <summary>
    /// Read a committed target relative to an ancestor or the root. By default the
    /// result includes live motion-frame offsets. The snapshot never includes them.
    /// </summary>
    public static bool TryGetTargetBounds(Control element, out Rect bounds,
        Visual? relativeTo = null, bool includeMotionFrameOfReference = true)
    {
        bounds = default;
        if (Lookahead.GetSnapshot(element) is not { } snapshot ||
            GetReference(element, snapshot, relativeTo) is not { } reference)
        {
            return false;
        }

        var result = snapshot.Results[element];
        var origin = reference == snapshot.Root ? default : snapshot.Results[reference].Bounds.TopLeft;
        var position = new Point(result.Bounds.X - origin.X, result.Bounds.Y - origin.Y);
        if (includeMotionFrameOfReference)
        {
            position += MotionOffset(element, reference);
        }
        bounds = new Rect(position, result.Bounds.Size);
        return true;
    }

    /// <summary>Read live placement relative to an ancestor or the root, including motion-frame offsets by default.</summary>
    public static bool TryGetActualBounds(Control element, out Rect bounds,
        Visual? relativeTo = null, bool includeMotionFrameOfReference = true)
    {
        bounds = default;
        if (Lookahead.GetSnapshot(element) is not { } snapshot ||
            GetReference(element, snapshot, relativeTo) is not { } reference)
        {
            return false;
        }

        var origin = reference == snapshot.Root ? default : LookaheadPlacement.RootPosition(reference);
        var position = LookaheadPlacement.RootPosition(element);
        position = new Point(position.X - origin.X, position.Y - origin.Y);
        if (!includeMotionFrameOfReference)
        {
            position -= MotionOffset(element, reference);
        }
        bounds = new Rect(position, element.Bounds.Size);
        return true;
    }

    /// <summary>Target position including live motion-frame offsets by default.</summary>
    public static Point TargetPosition(Control control, Control? reference = null, bool includeMotionFrameOfReference = true) =>
        TryGetTargetBounds(control, out var bounds, reference, includeMotionFrameOfReference)
            ? bounds.TopLeft : throw Unavailable(control);

    /// <summary>Current placement origin, including recursive arrange before the parent commits Bounds.</summary>
    public static Point ActualPosition(Control control, Control? reference = null, bool includeMotionFrameOfReference = true) =>
        TryGetActualBounds(control, out var bounds, reference, includeMotionFrameOfReference)
            ? bounds.TopLeft : throw Unavailable(control);

    private static Exception Unavailable(Control control)
    {
        if (LookaheadScope.FindParticipatingContext(control) != null)
        {
            return new NotSupportedException("A committed target and a reference in the same LookaheadRoot are required.");
        }
        if (LookaheadScope.FindEnclosingBoundary(control) is { } boundary)
        {
            return new NotSupportedException(
                $"{control.GetType().Name} is inside LookaheadBoundary ({boundary.GetType().Name}) and is outside the cooperative target tree.");
        }
        return new InvalidOperationException("The control is not a registered member of a cooperative lookahead domain.");
    }

    internal static Control ResolveReference(Control control, LookaheadContext root, Control? reference) =>
        GetReference(control, root.Snapshot, reference) ??
        throw new NotSupportedException("ReferenceElement must be the LookaheadRoot or a registered cooperative ancestor in that root.");

    private static Control? GetReference(Control control, LookaheadLayoutSnapshot? snapshot, Visual? requested)
    {
        if (snapshot == null || !snapshot.Results.ContainsKey(control) ||
            (requested ?? snapshot.Root) is not Control reference || !reference.IsVisualAncestorOf(control))
        {
            return null;
        }
        if (reference == snapshot.Root)
        {
            return reference;
        }
        return reference is ILookaheadLayoutNode and ILookaheadPlacementHost && snapshot.Results.ContainsKey(reference)
            ? reference : null;
    }

    internal static Vector EdgeOffset(Control parent, Control child)
    {
        var offset = parent is ILookaheadMotionFrameProvider provider ? provider.GetMotionFrameOffset(child) : default;
        if (!double.IsFinite(offset.X) || !double.IsFinite(offset.Y))
            throw new InvalidOperationException("Motion-frame offsets must be finite.");
        return offset;
    }

    internal static Vector MotionOffset(Control control, Control reference)
    {
        var offset = new Vector();
        for (Visual? child = control; child != reference;)
        {
            var parent = child?.GetVisualParent() ?? throw new InvalidOperationException("The coordinate reference is not an ancestor.");
            if (parent is Control host && child is Control content) offset += EdgeOffset(host, content);
            child = parent;
        }
        if (!double.IsFinite(offset.X) || !double.IsFinite(offset.Y))
            throw new InvalidOperationException("Accumulated motion-frame offsets must be finite.");
        return offset;
    }
}
