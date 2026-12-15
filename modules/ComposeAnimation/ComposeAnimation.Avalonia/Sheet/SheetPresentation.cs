using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace ComposeAnimation;

internal sealed class SheetPresentation : IDisposable
{
    private readonly Action<SheetPresentation> interrupted;
    private readonly Control host;
    private readonly Control compact;
    private readonly Control expanded;
    private Dictionary<string, Anchor>? tapped;
    private readonly SheetContributions layers = new();
    private MatrixTransform slide = null!;
    private Action<double>? dim;
    private Action<double>? showRow;
    private bool usesRow;
    private readonly List<Link> links = [];
    private readonly SheetContributions preparing = new();
    private SheetPosition position;
    private double travel;

    internal SheetPresentation(Control host, Control compact, Control expanded, SheetPosition start, Action<SheetPresentation> interrupted)
    {
        this.interrupted = interrupted;
        this.host = host;
        this.compact = compact;
        this.expanded = expanded;
        position = start;
    }

    internal void Prepare(Control? row)
    {
        host.LayoutUpdated += OnLayout;
        if (row != null)
        {
            // A button's transient press transform must not become a permanent
            // part of a launch point. Keep any scrolling above the button.
            var top = Origin(row, host);
            tapped = Parts(row, includeRoot: true).ToDictionary(pair => pair.Key, pair => Anchor.Read(pair.Value, row, top));
            showRow = layers.Fade(row);
        }
        preparing.Set(expanded, Visual.OpacityProperty, 0d);
        slide = layers.Transform(expanded);
        layers.Set(expanded, Visual.ClipToBoundsProperty, false);
        if (Sheet.GetBackdrop(expanded) is { } backdrop)
        {
            dim = layers.Fade(backdrop);
        }
        expanded.InvalidateMeasure();
    }

    private void OnLayout(object? sender, EventArgs args)
    {
        if (layers.IsDisposed || !expanded.IsArrangeValid || !compact.IsArrangeValid)
        {
            return;
        }

        var top = Origin(expanded, host);
        travel = Origin(compact, host).Y - top.Y;
        if (!preparing.IsDisposed)
        {
            var small = Parts(compact, includeRoot: true);
            foreach (var (name, destination) in Parts(expanded))
            {
                if (small.TryGetValue(name, out var start))
                {
                    Anchor? source = tapped != null && tapped.TryGetValue(name, out var point) ? point : null;
                    usesRow |= source != null;
                    links.Add(new Link(start, destination, source, layers.Transform(destination)));
                }
            }
            layers.Set(compact, Visual.OpacityProperty, 0d);
            layers.Set(compact, InputElement.IsHitTestVisibleProperty, false);
        }
        if (layers.IsDisposed)
        {
            return;
        }
        foreach (var link in links)
        {
            if (!link.IsMounted(compact, expanded))
            {
                interrupted(this);
                return;
            }
            link.Measure(host, expanded, top);
        }
        Draw(position);
        preparing.Dispose();
    }

    internal static bool HasParts(Control row) =>
        row.GetSelfAndVisualDescendants().OfType<Control>().Any(c => !string.IsNullOrEmpty(Sheet.GetPart(c)));

    // Ambiguous names cannot define one path. Leave them in normal layout.
    private static Dictionary<string, Control> Parts(Control parent, bool includeRoot = false) =>
        (includeRoot ? parent.GetSelfAndVisualDescendants() : parent.GetVisualDescendants()).OfType<Control>()
            .GroupBy(Sheet.GetPart, StringComparer.Ordinal)
            .Where(group => group.Key is { Length: > 0 } && group.Count() == 1)
            .ToDictionary(group => group.Key!, group => group.Single(), StringComparer.Ordinal);

    // Read the native origin through the parent, excluding the transform that
    // this presentation put on the control itself.
    internal static Point Origin(Control view, Visual parent) =>
        view.GetVisualParent()!.TranslatePoint(view.Bounds.Position, parent)!.Value;

    public void Draw(SheetPosition value)
    {
        position = value;
        if (layers.IsDisposed || !preparing.IsDisposed && !expanded.IsArrangeValid)
        {
            return;
        }
        var offset = (1 - value.Open) * travel;
        slide.Matrix = Matrix.CreateTranslation(0, offset);
        var compactWeight = Math.Max(0, 1 - value.Open - value.Row);
        showRow?.Invoke(usesRow ? compactWeight : 1);
        dim?.Invoke(compactWeight * Math.Pow(1 - value.Open, .65) + value.Row / (1 + 14 * value.Open));
        var horizontal = value.Horizontal();
        foreach (var link in links)
        {
            link.Place(value, horizontal, offset);
        }
    }

    public void Dispose()
    {
        host.LayoutUpdated -= OnLayout;
        preparing.Dispose();
        layers.Dispose();
    }

    // A row is an optional launch point, not a live participant after launch.
    // Font sizes avoid scaling from two independently rounded line boxes.
    private readonly record struct Anchor(double Left, double Top, double Height, double Metric)
    {
        internal static Anchor Read(Control view, Control basis, Point shift = default)
        {
            var origin = view == basis ? shift : Origin(view, basis) + (Vector)shift;
            var metric = view is TextBlock text ? text.FontSize : view.Bounds.Height;
            return new Anchor(origin.X, origin.Y, view.Bounds.Height, metric);
        }
    }

    private sealed class Link(Control small, Control large, Anchor? source, MatrixTransform transform)
    {
        private Anchor from;
        private Anchor to;
        private Anchor item;

        internal bool IsMounted(Control compact, Control expanded) =>
            (compact == small || compact.IsVisualAncestorOf(small)) && expanded.IsVisualAncestorOf(large);

        internal void Measure(Control host, Control expanded, Point top)
        {
            from = Anchor.Read(small, host);
            to = Anchor.Read(large, expanded, top);
            item = source ?? from;
        }

        internal void Place(SheetPosition value, SheetPosition horizontal, double offset)
        {
            var p = value.Open;
            var r = value.Row;
            var across = horizontal.Open;
            var rowAcross = horizontal.Row;
            var startHeight = from.Height + (item.Height - from.Height) * r;
            var lift = Math.Max(0, to.Height - startHeight) * .32 * p * (1 - p);
            var x = (from.Left - to.Left) * (1 - across) + (item.Left - from.Left) * rowAcross;
            var y = (from.Top - to.Top) * (1 - p) + (item.Top - from.Top) * r - lift;
            var extent = from.Metric * (1 - across) + to.Metric * across + (item.Metric - from.Metric) * rowAcross;
            var scale = to.Metric > 0 ? extent / to.Metric : 1;
            transform.Matrix = new Matrix(scale, 0, 0, scale, x, y - offset);
        }
    }
}
