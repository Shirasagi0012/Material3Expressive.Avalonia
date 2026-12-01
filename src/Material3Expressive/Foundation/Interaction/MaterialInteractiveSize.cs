using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Foundation.Interaction;

/// <summary>Inherited minimum interactive layout size. Null preserves each component's default.</summary>
public static class MaterialInteractiveSize
{
    public static readonly AttachedProperty<double?> MinimumProperty =
        AvaloniaProperty.RegisterAttached<Control, double?>("Minimum", typeof(MaterialInteractiveSize), inherits: true);
    public static double? GetMinimum(Control control) => control.GetValue(MinimumProperty);
    public static void SetMinimum(Control control, double? value) => control.SetValue(MinimumProperty, value);
    /// <summary>Read the left and top alignment lines of an arranged subtree in its local coordinates.</summary>
    /// <param name="root">The root of the visual subtree to query, including the root itself.</param>
    /// <param name="lines">The minimum offset on each axis, in DIP relative to <paramref name="root"/>.</param>
    /// <returns>True if a layout published alignment lines, including zero offsets. When false,
    /// <paramref name="lines"/> is the default point.</returns>
    public static bool TryGetAlignmentLines(Control root, out Point lines) => MinimumInteractiveAlignment.TryRead(root, out lines);

    internal static double Resolve(Control control, double fallback = 48) =>
        Math.Max(0, GetMinimum(control) is { } value && !double.IsNaN(value) ? value : fallback);
}
