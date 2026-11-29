using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Interaction;
namespace Material3Expressive.Components;

// Kept separate because Avalonia Panel seals Render. Shares its parent's coordinate space.
internal sealed class TextFieldDecoration : Control
{
    private readonly SurfaceOutline _outline = new() { IsHitTestVisible = false, UseHairline = true };
    private Rect _container;
    private InsetFocusRingPresenter? _searchFocusRing;
    private CornerRadius _corners, _nativeCorners;
    private IBrush? _background;
    private double _thickness;
    private bool _outlined;
    private Rect _cutout;
    private Size _size;
    private PathGeometry? _shape;
    private bool _logicalShape;

    public TextFieldDecoration()
    {
        VisualChildren.Add(_outline);
    }

    internal void SetSearchFocusRing(SearchBarInputField? owner, MaterialInteractionSource? source)
    {
        if (owner is null || source is null)
        {
            if (_searchFocusRing is null) return;
            _searchFocusRing.Disconnect();
            VisualChildren.Remove(_searchFocusRing);
            _searchFocusRing = null;
        }
        else
        {
            if (_searchFocusRing is null)
            {
                _searchFocusRing = new InsetFocusRingPresenter();
                VisualChildren.Add(_searchFocusRing);
                InvalidateMeasure();
            }
            _searchFocusRing.Connect(owner, source);
            _searchFocusRing.Corners = _corners;
            _searchFocusRing.ShapePath = _shape;
            _searchFocusRing.FlowDirection = _logicalShape ? FlowDirection : FlowDirection.LeftToRight;
        }
    }

    internal void Update(Rect container, Rect cutout, Size size, bool outlined, IBrush? background, IBrush? indicator,
        double thickness, CornerRadius radius, MaterialShape? shape)
    {
        if (_container != container) { _container = container; InvalidateArrange(); }
        _cutout = cutout;
        _size = size;
        _background = background;
        _thickness = thickness;
        _outlined = outlined;
        _nativeCorners = radius;
        _outline.IsVisible = outlined && thickness >= 0;
        _outline.BorderBrush = indicator;
        _outline.BorderThickness = new Thickness(Math.Max(0, thickness));
        ObserveShape(shape);
        UpdateOutline();
    }

    private void UpdateOutline()
    {
        UpdateShape();
        _corners = ShapeCorners;
        _shape = _observedShape is RoundedCornerShape or CutCornerShape { IsRectangle: true } ? null : _shapePath;
        _logicalShape = _observedShape is not null;
        _outline.CornerRadius = _corners;
        _outline.ShapePath = _shape;
        _outline.FlowDirection = _logicalShape ? FlowDirection : FlowDirection.LeftToRight;
        if (_searchFocusRing is not null)
        {
            _searchFocusRing.Corners = _corners;
            _searchFocusRing.ShapePath = _shape;
            _searchFocusRing.FlowDirection = _outline.FlowDirection;
        }
        var clip = new GeometryGroup { FillRule = FillRule.EvenOdd };
        // A Generic outline can extend beyond the container. The label cutout must
        // not turn that drawing into a layout-bounds clip (notably for inset rings).
        var paintBounds = new Rect(_size);
        if (_shape is not null)
            paintBounds = paintBounds.Union(_shape.Bounds.Translate(_container.Position));
        clip.Children.Add(new RectangleGeometry(paintBounds));
        if (_cutout.Width > 0) clip.Children.Add(new RectangleGeometry(_cutout));
        Clip = clip;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) { _outline.Measure(availableSize); _searchFocusRing?.Measure(availableSize); return default; }
    protected override Size ArrangeOverride(Size finalSize) { _outline.Arrange(_container); _searchFocusRing?.Arrange(_container); return finalSize; }
    public override void Render(DrawingContext context)
    {
        var container = new RoundedRect(_container, _nativeCorners);
        var width = Math.Max(0, _thickness);
        if (_shapePath is { } shape)
        {
            using var translation = context.PushTransform(Matrix.CreateTranslation(_container.X, _container.Y));
            context.DrawGeometry(_background, null, shape);
            if (!_outlined && width > 0)
            {
                // IndicatorLineNode constructs a NonZero shape path and intersects the bottom
                // rectangle. This is decoration only; it must not clip the editor or content slots.
                var line = new RectangleGeometry(new Rect(0, _container.Height - width, _container.Width, width));
                context.DrawGeometry(_outline.BorderBrush, null, new CombinedGeometry(GeometryCombineMode.Intersect, line, _indicatorShapePath!));
            }
            return;
        }
        context.DrawRectangle(_background, null, container);
        if (_outlined || width == 0) return;
        using var containerClip = context.PushClip(container);
        context.DrawLine(new Pen(_outline.BorderBrush, width), new Point(0, _container.Bottom - width / 2), new Point(_container.Width, _container.Bottom - width / 2));
    }

    private MaterialShape? _observedShape;
    private PathGeometry? _shapePath, _indicatorShapePath;
    private (Size Size, FlowDirection Direction, double Density) _shapeKey;
    private CornerRadius ShapeCorners => _observedShape is RoundedCornerShape round
        ? CornerShape.Normalize(CornerShape.Rounded.From(round).Resolve(_container.Size), _container.Size)
        : _observedShape is CutCornerShape { IsRectangle: true } ? default : _nativeCorners;

    private void ObserveShape(MaterialShape? shape)
    {
        if (ReferenceEquals(_observedShape, shape)) return;
        if (_observedShape is not null) _observedShape.PropertyChanged -= ShapeChanged;
        _observedShape = shape;
        if (_observedShape is not null) _observedShape.PropertyChanged += ShapeChanged;
        _shapePath = _indicatorShapePath = null;
    }

    private void ShapeChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        _shapePath = _indicatorShapePath = null;
        UpdateOutline();
    }

    private void UpdateShape()
    {
        if (_observedShape is null || _container.Width <= 0 || _container.Height <= 0)
        { _shapePath = _indicatorShapePath = null; return; }
        var density = LayoutHelper.GetLayoutScale(this);
        var key = (_container.Size, FlowDirection, density);
        if (_shapePath is not null && _shapeKey == key) return;
        var source = _observedShape.CreateOutline(_container.Size, FlowDirection, density);
        _shapePath = source.Figures is { Count: > 0 } ? PathGeometry.Parse(source.ToString()) : new PathGeometry();
        _shapePath.FillRule = source.FillRule;
        var matrix = source.Transform?.Value ?? Matrix.Identity;
        // Factories use physical coordinates. Cancel Avalonia's RTL tree mirror on the
        // path, while retaining native logical placement for the editor and all slots.
        if (FlowDirection == FlowDirection.RightToLeft)
            matrix *= new Matrix(-1, 0, 0, 1, _container.Width, 0);
        _shapePath.Transform = new MatrixTransform(matrix);
        _indicatorShapePath = source.Figures is { Count: > 0 } ? PathGeometry.Parse(source.ToString()) : new PathGeometry();
        _indicatorShapePath.FillRule = FillRule.NonZero;
        _indicatorShapePath.Transform = new MatrixTransform(matrix);
        _shapeKey = key;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ObserveShape(null);
        base.OnDetachedFromVisualTree(e);
    }
}
