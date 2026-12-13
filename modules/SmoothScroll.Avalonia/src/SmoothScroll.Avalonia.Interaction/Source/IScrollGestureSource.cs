using Avalonia;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace SmoothScroll.Avalonia.Interaction;

/// <summary>A descendant that recognizes touch and pen drags itself and forwards unused
/// displacement to its ancestors. This allows paged layouts without an IScrollable extent
/// to keep their own slop, pointer capture and release velocity.</summary>
public interface IScrollGestureSource
{
    /// <summary>Axis reserved on press, or null if gesture handling is disabled.</summary>
    Orientation? GestureAxis { get; }

    /// <summary>True only while tracking this pointer before crossing the drag threshold.</summary>
    bool IsWaitingForDrag(IPointer pointer);

    /// <summary>Whether a nearer control will arbitrate a drag on the given axis.</summary>
    static bool IsReserved(Visual parent, object? source, Orientation axis)
    {
        for (var visual = source as Visual; visual is not null && visual != parent; visual = visual.GetVisualParent())
            if (visual is IScrollGestureSource gesture && gesture.GestureAxis == axis) return true;
        return false;
    }
}
