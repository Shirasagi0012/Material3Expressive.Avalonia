// Fixed PaneMargins.kt and Ruler.kt. Apache-2.0.
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>Identifies four physical edges supplied by a pane scaffold's ancestors.</summary>
public sealed class PaneMarginRuler
{
    /// <summary>Use the current window's physical safe area for edges without an explicit provider.</summary>
    public bool UsePlatformInsets { get; init; }

    /// <summary>Include the docked input pane as a window edge, independently of system bars.</summary>
    public bool UseSoftwareKeyboardInset { get; init; }

    private sealed record Insets(Thickness Value);
    private readonly ConditionalWeakTable<Control, Insets> _providers = new();
    internal event Action<Control>? Changed;

    /// <summary>Supplies inward distances from the provider's physical edges in DIP.
    /// Use NaN for an edge that should be read from the next ancestor.</summary>
    public void SetInsets(Control provider, Thickness insets)
    {
        if (double.IsInfinity(insets.Left) || double.IsInfinity(insets.Top) ||
            double.IsInfinity(insets.Right) || double.IsInfinity(insets.Bottom))
            throw new ArgumentOutOfRangeException(nameof(insets));
        if (_providers.TryGetValue(provider, out var previous) && previous.Value.Equals(insets)) return;
        _providers.AddOrUpdate(provider, new(insets));
        Changed?.Invoke(provider);
    }

    public void ClearInsets(Control provider)
    {
        if (_providers.Remove(provider)) Changed?.Invoke(provider);
    }

    internal Thickness Read(ThreePaneScaffold scaffold, PlatformWindowInsets? window)
    {
        double left = double.NaN, top = double.NaN, right = double.NaN, bottom = double.NaN;
        foreach (var ancestor in scaffold.GetVisualAncestors().OfType<Control>())
        {
            _providers.TryGetValue(ancestor, out var insets);
            var platform = ancestor is TopLevel && window is not null && (UsePlatformInsets || UseSoftwareKeyboardInset);
            if (insets is null && !platform) continue;
            if (ancestor.TransformToVisual(scaffold) is not { } transform) continue;
            var size = ancestor.Bounds.Size;
            double X(double x)
            {
                if (ancestor.FlowDirection == FlowDirection.RightToLeft) x = size.Width - x;
                var local = transform.Transform(new Point(x, size.Height / 2)).X;
                return scaffold.FlowDirection == FlowDirection.RightToLeft ? scaffold.Bounds.Width - local : local;
            }
            double Y(double y) => transform.Transform(new Point(size.Width / 2, y)).Y;
            void Supply(Thickness edges)
            {
                if (double.IsNaN(left) && !double.IsNaN(edges.Left)) left = X(edges.Left);
                if (double.IsNaN(top) && !double.IsNaN(edges.Top)) top = Y(edges.Top);
                if (double.IsNaN(right) && !double.IsNaN(edges.Right)) right = X(size.Width - edges.Right);
                if (double.IsNaN(bottom) && !double.IsNaN(edges.Bottom)) bottom = Y(size.Height - edges.Bottom);
            }

            if (insets is not null) Supply(insets.Value);
            if (platform) Supply(window!.Read(UsePlatformInsets, UseSoftwareKeyboardInset));
            if (!(double.IsNaN(left) || double.IsNaN(top) || double.IsNaN(right) || double.IsNaN(bottom))) break;
        }
        return new(left, top, right, bottom);
    }
}

public abstract partial class ThreePaneScaffold
{
    public static readonly AttachedProperty<ImmutableArray<PaneMarginRuler>> PaneMarginRulersProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, ImmutableArray<PaneMarginRuler>>("PaneMarginRulers", [],
            validate: rulers => rulers.IsDefaultOrEmpty || rulers.All(ruler => ruler is not null));
    public static ImmutableArray<PaneMarginRuler> GetPaneMarginRulers(Control pane) => pane.GetValue(PaneMarginRulersProperty);
    public static void SetPaneMarginRulers(Control pane, params ImmutableArray<PaneMarginRuler> rulers) =>
        pane.SetValue(PaneMarginRulersProperty, rulers);

    private readonly record struct RulerBounds(int Left, int Top, int Right, int Bottom);
    private readonly RulerBounds?[] _marginBounds = new RulerBounds?[3];
    private readonly HashSet<PaneMarginRuler> _observedRulers = [];
    private PlatformWindowInsets? _marginWindow;

    private void ObserveMarginRulers(bool attached)
    {
        foreach (var ruler in _observedRulers) ruler.Changed -= RulerChanged;
        _observedRulers.Clear();
        _marginWindow?.Dispose();
        _marginWindow = null;
        if (!attached) return;
        foreach (var slot in _panes)
            if (slot.Child is { } child && GetPaneMarginRulers(child) is { IsDefaultOrEmpty: false } rulers)
                foreach (var ruler in rulers)
                    if (_observedRulers.Add(ruler)) ruler.Changed += RulerChanged;

        var keyboard = _observedRulers.Any(r => r.UseSoftwareKeyboardInset);
        if ((keyboard || _observedRulers.Any(r => r.UsePlatformInsets)) && TopLevel.GetTopLevel(this) is { } root)
            _marginWindow = new PlatformWindowInsets(root, InvalidateArrange, keyboard);
    }

    private void RulerChanged(Control provider)
    {
        if (provider.IsVisualAncestorOf(this)) InvalidateArrange();
    }

    // The ancestors' placed coordinates become available after ArrangeOverride. Read again
    // when layout completes, as BadgedBox does for the navigation item's badge rulers.
    private bool UpdateMarginRulers()
    {
        var changed = false;
        for (var i = 0; i < _panes.Length; i++)
        {
            RulerBounds? next = null;
            if (_panes[i].Child is { } pane && GetPaneMarginRulers(pane) is { IsDefaultOrEmpty: false } rulers)
            {
                var scale = (float)LayoutHelper.GetLayoutScale(this);
                int Px(double value) => MathUtils.DipToPx((float)value, scale);
                var bounds = new RulerBounds(0, 0, Px(Bounds.Width), Px(Bounds.Height));
                foreach (var ruler in rulers)
                {
                    var edges = ruler.Read(this, _marginWindow);
                    bounds = new(
                        double.IsNaN(edges.Left) ? bounds.Left : Math.Max(bounds.Left, Px(edges.Left)),
                        double.IsNaN(edges.Top) ? bounds.Top : Math.Max(bounds.Top, Px(edges.Top)),
                        double.IsNaN(edges.Right) ? bounds.Right : Math.Min(bounds.Right, Px(edges.Right)),
                        double.IsNaN(edges.Bottom) ? bounds.Bottom : Math.Min(bounds.Bottom, Px(edges.Bottom)));
                }
                next = bounds;
            }
            if (_marginBounds[i] == next) continue;
            _marginBounds[i] = next;
            changed = true;
        }
        return changed;
    }
}
