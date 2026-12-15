using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;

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

    // A theme fallback must not occupy the inherited Minimum slot. An ancestor
    // can still set Minimum explicitly, including zero, across density changes.
    internal static readonly AttachedProperty<double> DefaultMinimumProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("DefaultMinimum", typeof(MaterialInteractiveSize), 48d);

    internal static void BindDefault(Control control) =>
        LocalTokenBinding.BindToken(control, DefaultMinimumProperty, MaterialTokens.Sys.MinimumInteractiveSize);

    internal static double Resolve(Control control) => Resolve(control, control.GetValue(DefaultMinimumProperty));

    internal static double Resolve(Control control, double fallback) =>
        Math.Max(0, GetMinimum(control) is { } value && !double.IsNaN(value) ? value : fallback);

    // InteractiveComponentSize centers the content in physical coordinates with
    // ties up. Placeable.apparentToRealOffset then uses integer division when the
    // parent constrains that layout. Combining the offsets loses a pixel at odd sizes.
    internal static Rect ContentBounds(Control layout, Size allocated, Size measured, Size content, double scale)
    {
        double Offset(double actual, double outer, double inner) =>
            MathUtils.CenterOffset(outer, inner, scale) +
            ((MathUtils.DipToPx(actual, scale) - MathUtils.DipToPx(outer, scale)) / 2) / scale;
        var left = Offset(allocated.Width, measured.Width, content.Width);
        var x = layout.HasMirroredCoordinates() ? allocated.Width - content.Width - left : left;
        var y = Offset(allocated.Height, measured.Height, content.Height);
        return new Rect(new Point(x, y), content);
    }
}
