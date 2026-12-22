using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>
/// Controllable visual layer within a <see cref="Flight"/> session, representing endpoint A,
/// endpoint B, or a temporary overlay control added via <see cref="FlightContext.AddOverlay"/>.
/// </summary>
public abstract class FlightLayer
{
    private readonly Kind _kind;
    private readonly Control _visual;
    private readonly FlightPropertyScope.OpacitySlot _opacitySlot;
    private readonly FlightPropertyScope.TransformSlot _transformSlot;
    private readonly FlightOverlayHost? _overlayHost;
    private readonly int _defaultZIndex;

    private FlightRestingGeometry _geometry;
    private Size _overlaySize;
    private Matrix _stagedTransform;
    private int _stagedZIndex;

    private protected enum Kind
    {
        LiveEndpoint,
        SnapshotEndpoint,
        OverlayControl,
    }

    private protected FlightLayer(
        Control visual,
        FlightPropertyScope.OpacitySlot opacitySlot,
        FlightPropertyScope.TransformSlot transformSlot,
        FlightOverlayHost overlayHost,
        int defaultZIndex)
    {
        _kind = Kind.OverlayControl;
        _visual = visual;
        _opacitySlot = opacitySlot;
        _transformSlot = transformSlot;
        _overlayHost = overlayHost;
        _defaultZIndex = defaultZIndex;
        _stagedZIndex = defaultZIndex;
        _overlaySize = visual.Bounds.Size;
        _stagedTransform = Matrix.Identity;
    }

    private protected FlightLayer(
        Kind kind,
        Control visual,
        FlightPropertyScope.OpacitySlot opacitySlot,
        FlightPropertyScope.TransformSlot transformSlot,
        FlightRestingGeometry geometry,
        FlightOverlayHost? overlayHost,
        int defaultZIndex)
    {
        _kind = kind;
        _visual = visual;
        _opacitySlot = opacitySlot;
        _transformSlot = transformSlot;
        _geometry = geometry;
        _overlayHost = overlayHost;
        _defaultZIndex = defaultZIndex;
        _stagedZIndex = defaultZIndex;
        _stagedTransform = geometry.LocalToHost;
    }

    internal Control? LiveControl => _kind == Kind.LiveEndpoint ? _visual : null;

    /// <summary>
    /// Resting bounds in the <see cref="Flight"/> host's local coordinate space, excluding
    /// transforms contributed by this flight session.
    /// </summary>
    public Rect Bounds => _kind == Kind.OverlayControl
        ? new Rect(_overlaySize)
        : _geometry.HostBounds;

    /// <summary>Local size in DIPs. A snapshot keeps its captured size across layout changes.</summary>
    public Size Size => _kind switch
    {
        Kind.OverlayControl => _overlaySize,
        Kind.SnapshotEndpoint => ((FlightSnapshotVisual)_visual).LogicalSize,
        _ => _geometry.LocalSize,
    };

    /// <summary>
    /// Complete 3x3 matrix mapping layer local coordinates <c>(0, 0, Size.Width, Size.Height)</c>
    /// into the <see cref="Flight"/> host's local coordinates (supports 3D perspective matrices).
    /// Resets to the layer's resting placement before each frame sample.
    /// </summary>
    public Matrix Transform
    {
        get => _stagedTransform;
        set => _stagedTransform = ValidateMatrix(value);
    }

    /// <summary>
    /// Layer opacity, clamped to <c>[0, 1]</c>. Resets to <c>1</c> before each frame sample.
    /// </summary>
    public double Opacity
    {
        get => _opacitySlot.Value;
        set => _opacitySlot.Value = value;
    }

    /// <summary>
    /// Stacking order within the Flight overlay (effective for snapshot and overlay layers;
    /// live endpoints keep their native visual-tree order). Resets to registration order each frame.
    /// </summary>
    public int ZIndex
    {
        get => _stagedZIndex;
        set => _stagedZIndex = value;
    }

    /// <summary>
    /// Sets <see cref="Transform"/> so that the layer's local rectangle fills <paramref name="targetRect"/>
    /// in host coordinates. Shares state with <see cref="Transform"/> (last write wins).
    /// </summary>
    public void Place(Rect targetRect)
    {
        _stagedTransform = FlightGeometry.ComputePlaceMatrix(Size, targetRect);
    }

    internal void UpdateRestingGeometry(FlightRestingGeometry geometry)
    {
        _geometry = geometry;
    }

    internal void UpdateLiveParentTransform(FlightRestingGeometry latest)
    {
        // Keep the pre-flight resting Bounds/Size intact when the shuttle itself drives Width/Height,
        // while updating the post-RenderTransform parent mapping so placement stays aligned.
        _geometry = new FlightRestingGeometry(
            _geometry.LocalSize,
            _geometry.HostBounds,
            _geometry.LocalToHost,
            latest.AfterRenderTransformToHost,
            latest.MirrorBeforeRenderTransform);
    }

    internal void RefreshOverlaySize(Size measuredSize)
    {
        _overlaySize = measuredSize;
    }

    internal virtual void ResetForFrame()
    {
        _stagedTransform = _kind == Kind.OverlayControl ? Matrix.Identity : _geometry.LocalToHost;
        if (_kind == Kind.SnapshotEndpoint && Size != _geometry.LocalSize)
        {
            // Scale in local coordinates before applying the latest ancestor transforms.
            _stagedTransform = Matrix.CreateScale(
                _geometry.LocalSize.Width / Size.Width,
                _geometry.LocalSize.Height / Size.Height) * _geometry.LocalToHost;
        }
        _stagedZIndex = _defaultZIndex;
        // _opacitySlot is reset by FlightPropertyScope.ResetForFrame().
    }

    internal virtual void PrepareCommit(Matrix hostToOverlay)
    {
        switch (_kind)
        {
            case Kind.LiveEndpoint:
                if (_geometry.TryComputeLiveRenderTransform(_stagedTransform, out var liveRt))
                    _transformSlot.Matrix = liveRt;
                else
                    _transformSlot.Matrix = Matrix.Identity;
                break;

            case Kind.SnapshotEndpoint:
            case Kind.OverlayControl:
                _transformSlot.Matrix = _stagedTransform * hostToOverlay;
                _overlayHost?.SetItemZIndex(_visual, _stagedZIndex);
                break;
        }
    }

    private protected Control OverlayControl => _visual;
    private protected FlightOverlayHost? OverlayHost => _overlayHost;
    private protected void SetCurrentOverlaySize(Size size) => _overlaySize = size;

    private static Matrix ValidateMatrix(Matrix matrix)
    {
        if (!double.IsFinite(matrix.M11) || !double.IsFinite(matrix.M12) || !double.IsFinite(matrix.M13) ||
            !double.IsFinite(matrix.M21) || !double.IsFinite(matrix.M22) || !double.IsFinite(matrix.M23) ||
            !double.IsFinite(matrix.M31) || !double.IsFinite(matrix.M32) || !double.IsFinite(matrix.M33))
        {
            throw new ArgumentException("Flight layer transform must contain only finite values.", nameof(matrix));
        }

        return matrix;
    }
}

/// <summary>The active layer of a connection endpoint, accessible from <see cref="FlightFrame"/>.</summary>
public sealed class FlightEndpointLayer : FlightLayer
{
    private readonly FlightPropertyScope.OpacitySlot _originalOpacity;

    internal FlightEndpointLayer(
        Control control,
        FlightPropertyScope.OpacitySlot opacity,
        FlightPropertyScope.TransformSlot transform,
        FlightRestingGeometry geometry)
        : base(Kind.LiveEndpoint, control, opacity, transform, geometry, overlayHost: null, defaultZIndex: 0)
    {
        _originalOpacity = opacity;
    }

    internal FlightEndpointLayer(
        FlightSnapshotVisual snapshot,
        FlightPropertyScope.OpacitySlot opacity,
        FlightPropertyScope.OpacitySlot originalOpacity,
        FlightPropertyScope.TransformSlot transform,
        FlightRestingGeometry geometry,
        FlightOverlayHost overlayHost,
        int defaultZIndex)
        : base(Kind.SnapshotEndpoint, snapshot, opacity, transform, geometry, overlayHost, defaultZIndex)
    {
        _originalOpacity = originalOpacity;
    }

    /// <summary>
    /// Opacity of the original control in its parent. Resets to 0 for snapshots on every sample,
    /// independently of the bitmap's <see cref="FlightLayer.Opacity"/>. Live endpoints share
    /// one value with <see cref="FlightLayer.Opacity"/> and reset to 1. Values are clamped to [0, 1].
    /// </summary>
    public double OriginalOpacity
    {
        get => _originalOpacity.Value;
        set => _originalOpacity.Value = value;
    }
}

/// <summary>
/// A <see cref="FlightLayer"/> backed by a temporary overlay control added via
/// <see cref="FlightContext.AddOverlay"/>. Supports both matrix transforms (<see cref="FlightLayer.Transform"/> /
/// <see cref="FlightLayer.Place"/>) and true per-frame relayout via <see cref="Layout(Rect)"/>.
/// </summary>
public sealed class FlightOverlayLayer : FlightLayer
{
    private readonly Size? _initialExplicitSize;
    private Size _initialArrangedSize;
    private Size? _stagedLayoutSize;

    internal FlightOverlayLayer(
        Control control,
        Size? initialExplicitSize,
        FlightPropertyScope.OpacitySlot opacitySlot,
        FlightPropertyScope.TransformSlot transformSlot,
        FlightOverlayHost overlayHost,
        int defaultZIndex)
        : base(control, opacitySlot, transformSlot, overlayHost, defaultZIndex)
    {
        _initialExplicitSize = initialExplicitSize;
        _stagedLayoutSize = initialExplicitSize;
    }

    internal void CaptureInitialSize()
    {
        _initialArrangedSize = _initialExplicitSize ?? OverlayControl.Bounds.Size;
        RefreshOverlaySize(_initialArrangedSize);
    }

    /// <summary>
    /// Arranges this temporary overlay control at <paramref name="targetRect"/>'s size (triggering
    /// genuine relayout instead of matrix stretching) and positions it at <paramref name="targetRect"/>'s
    /// top-left in host coordinates.
    /// </summary>
    public void Layout(Rect targetRect)
    {
        var width = double.IsFinite(targetRect.Width) ? Math.Max(0, targetRect.Width) : 0;
        var height = double.IsFinite(targetRect.Height) ? Math.Max(0, targetRect.Height) : 0;
        var x = double.IsFinite(targetRect.X) ? targetRect.X : 0;
        var y = double.IsFinite(targetRect.Y) ? targetRect.Y : 0;

        var size = new Size(width, height);
        _stagedLayoutSize = size;
        SetCurrentOverlaySize(size);
        Transform = Matrix.CreateTranslation(x, y);
    }

    internal override void ResetForFrame()
    {
        base.ResetForFrame();
        _stagedLayoutSize = _initialExplicitSize;
        SetCurrentOverlaySize(_initialArrangedSize);
    }

    internal override void PrepareCommit(Matrix hostToOverlay)
    {
        OverlayHost?.SetItemLayoutSize(OverlayControl, _stagedLayoutSize);
        base.PrepareCommit(hostToOverlay);
    }
}
