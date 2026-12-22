using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// Hosts snapshot visuals and temporary <see cref="FlightContext.AddOverlay"/> controls for one
/// <see cref="Flight"/> session. Mounts lazily either onto the host's <see cref="AdornerLayer"/>
/// (inheriting host resources/theme/DataContext) or into an explicit caller-supplied <see cref="Panel"/>.
/// </summary>
internal sealed class FlightOverlayHost : IDisposable
{
    private readonly Control _host;
    private readonly Panel? _explicitOverlay;
    private readonly FlightPropertyScope _properties;
    private FlightOverlayPanel? _panel;
    private AdornerLayer? _mountedAdornerLayer;
    private Matrix _hostToOverlay = Matrix.Identity;
    private bool _disposed;

    internal FlightOverlayHost(Control host, Panel? explicitOverlay, FlightPropertyScope properties)
    {
        _host = host;
        _properties = properties;
        _explicitOverlay = explicitOverlay;
    }

    internal bool IsMounted => _panel is not null;

    internal Matrix HostToOverlay => _hostToOverlay;

    internal void AddItem(Control control, Size? explicitSize, int initialZIndex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureMounted();
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (control.GetVisualParent() is not null || control.Parent is not null)
        {
            throw new InvalidOperationException(
                $"Overlay control '{control.GetType().Name}' is already attached to a parent.");
        }

        var order = _properties.AcquireProperty(control, Visual.ZIndexProperty);
        order.Value = initialZIndex;
        order.Commit();
        ObjectDisposedException.ThrowIf(_disposed, this);
        _panel!.AddItem(new OverlayItem(control, explicitSize, order));
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    internal void SetItemLayoutSize(Control control, Size? layoutSize)
    {
        if (_panel is null) return;
        _panel.SetItemLayoutSize(control, layoutSize);
    }

    internal void SetItemZIndex(Control control, int zIndex)
        => _panel?.SetItemZIndex(control, zIndex);

    internal void MeasureAndArrangeMounted()
    {
        if (_panel is null) return;

        // Execute a real Avalonia layout pass so AdornerLayer applies AdornedElement's
        // RenderTransform immediately (avoiding a 1-frame origin flash) and every AddOverlay
        // control receives its real arranged Bounds/Size before frame 0 sampling.
        _panel.UpdateLayout();
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_panel.IsArrangeValid)
        {
            if (_mountedAdornerLayer is not null)
            {
                var hostSize = _host.Bounds.Size;
                _panel.Measure(hostSize);
                _panel.Arrange(new Rect(hostSize));
            }
            else if (_explicitOverlay is not null)
            {
                var available = _explicitOverlay.Bounds.Size;
                _panel.Measure(available);
                _panel.Arrange(new Rect(available));
            }
        }

        RefreshHostToOverlay();
    }

    internal void RefreshHostToOverlay()
    {
        if (_panel is null) return;

        if (_mountedAdornerLayer is not null)
        {
            _hostToOverlay = Matrix.Identity;
            return;
        }

        if (_explicitOverlay is not null &&
            FlightGeometry.TryMeasureTransformBetween(_host, _panel, _properties, out var transform))
        {
            _hostToOverlay = transform;
        }
        else
        {
            _hostToOverlay = Matrix.Identity;
        }
    }

    private void EnsureMounted()
    {
        if (_panel is not null) return;

        var panel = new FlightOverlayPanel();
        if (_explicitOverlay is not null)
        {
            _panel = panel;
            _explicitOverlay.Children.Add(panel);
            return;
        }

        var adornerLayer = AdornerLayer.GetAdornerLayer(_host) ??
            throw new InvalidOperationException(
                "Unable to find an AdornerLayer for the Flight host. Ensure the host is attached to a " +
                "TopLevel with a VisualLayerManager, or pass an explicit Panel overlay to Flight.Create(host, overlay).");

        AdornerLayer.SetAdornedElement(panel, _host);
        AdornerLayer.SetIsClipEnabled(panel, true);
        // Match Avalonia's AdornerLayer.AddVisualAdorner contract so temporary shuttle controls
        // inherit host ThemeVariant, Resources, Styles, DataContext, and FlowDirection.
        ((ISetLogicalParent)panel).SetParent(_host);
        _mountedAdornerLayer = adornerLayer;
        _panel = panel;
        adornerLayer.Children.Add(panel);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        var panel = _panel;
        _panel = null;

        if (panel is not null)
        {
            panel.Children.Clear();

            if (_mountedAdornerLayer is not null)
            {
                _mountedAdornerLayer.Children.Remove(panel);
                AdornerLayer.SetAdornedElement(panel, null);
                ((ISetLogicalParent)panel).SetParent(null);
                _mountedAdornerLayer = null;
            }
            else if (_explicitOverlay is not null)
            {
                _explicitOverlay.Children.Remove(panel);
            }
        }
    }

    private sealed class OverlayItem(Control control, Size? size, FlightPropertyScope.PropertySlot<int> order)
    {
        internal Control Control { get; } = control;
        internal Size? ExplicitSize { get; } = size;
        internal Size? DynamicLayoutSize { get; set; }
        internal FlightPropertyScope.PropertySlot<int> Order { get; } = order;
    }

    private sealed class FlightOverlayPanel : Panel
    {
        private readonly Dictionary<Control, OverlayItem> _itemMap = new(ReferenceEqualityComparer.Instance);

        internal FlightOverlayPanel()
        {
            // Null background lets hit-testing pass through empty overlay areas.
            Background = null;
            ClipToBounds = false;
        }

        internal void AddItem(OverlayItem item)
        {
            _itemMap.Add(item.Control, item);
            Children.Add(item.Control);
        }

        internal void SetItemZIndex(Control control, int zIndex)
            => _itemMap[control].Order.Value = zIndex;

        internal void SetItemLayoutSize(Control control, Size? layoutSize)
        {
            if (!_itemMap.TryGetValue(control, out var item)) return;
            if (item.DynamicLayoutSize == layoutSize) return;

            item.DynamicLayoutSize = layoutSize;
            InvalidateMeasure();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
            foreach (var child in Children)
            {
                if (_itemMap.TryGetValue(child, out var item))
                {
                    var constraint = item.DynamicLayoutSize ?? item.ExplicitSize ?? infinite;
                    child.Measure(constraint);
                }
                else
                {
                    child.Measure(infinite);
                }
            }

            var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
            var height = double.IsFinite(availableSize.Height) ? availableSize.Height : 0;
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (var child in Children)
            {
                Size size;
                if (_itemMap.TryGetValue(child, out var item))
                {
                    size = item.DynamicLayoutSize ?? item.ExplicitSize ?? child.DesiredSize;
                }
                else
                {
                    size = child.DesiredSize;
                }

                child.Arrange(new Rect(0, 0, Math.Max(0, size.Width), Math.Max(0, size.Height)));
            }

            return finalSize;
        }
    }
}
