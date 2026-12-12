using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Material3Expressive.Parity;

internal sealed class NavigationMarker(double width, double height, bool icon = false) : Control
{
    static NavigationMarker() => AffectsRender<NavigationMarker>(TextElement.ForegroundProperty);

    protected override bool BypassFlowDirectionPolicies => true;

    public void ResizeHeight(double value)
    {
        height = value;
        InvalidateMeasure();
    }

    // Compose Modifier.size is a preference constrained by the slot's available space.
    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Min(width, availableSize.Width), Math.Min(height, availableSize.Height));

    public override void Render(DrawingContext context)
    {
        var brush = TextElement.GetForeground(this);
        if (icon)
        {
            context.DrawRectangle(brush, null, new Rect(0, 0, Bounds.Width / 3, Bounds.Height));
            context.DrawRectangle(brush, null, new Rect(Bounds.Width / 3, 0, Bounds.Width * 2 / 3, Bounds.Height / 3));
        }
        else
            context.DrawRectangle(brush, null, new Rect(Bounds.Size));
    }

    public ProbePoint Probe(Window window, string id, string parent = "item",
        string source = "Marker consumed TextElement.Foreground")
    {
        var color = ((ISolidColorBrush)TextElement.GetForeground(this)!).Color;
        var geometry = AvaloniaMeasurements.Geometry(this, window).Where(m => m.Name is "box" or "size");
        return new(id, id, parent, [.. geometry, Measurement.Vector("color", "color",
            [color.R, color.G, color.B, color.A], "srgba8", "none", "properties",
            "navigation-item.content-inherited-srgba8", source)]);
    }
}
