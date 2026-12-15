using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

// Border.kt drawRoundRectBorder / createRoundRectPath. Nonuniform thickness retains
// Avalonia's native drawing path; neither branch contributes padding to Surface content.
internal class SurfaceOutline : Control
{
    public static readonly StyledProperty<IBrush?> BorderBrushProperty = Border.BorderBrushProperty.AddOwner<SurfaceOutline>();
    public IBrush? BorderBrush { get => GetValue(BorderBrushProperty); set => SetValue(BorderBrushProperty, value); }
    public static readonly StyledProperty<Thickness> BorderThicknessProperty = Border.BorderThicknessProperty.AddOwner<SurfaceOutline>();
    public Thickness BorderThickness { get => GetValue(BorderThicknessProperty); set => SetValue(BorderThicknessProperty, value); }
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty = Border.CornerRadiusProperty.AddOwner<SurfaceOutline>();
    public CornerRadius CornerRadius { get => GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    internal static readonly StyledProperty<bool> UseHairlineProperty = AvaloniaProperty.Register<SurfaceOutline, bool>(nameof(UseHairline));
    internal bool UseHairline { get => GetValue(UseHairlineProperty); set => SetValue(UseHairlineProperty, value); }
    internal static readonly StyledProperty<bool> UsePathOutlineProperty = AvaloniaProperty.Register<SurfaceOutline, bool>(nameof(UsePathOutline));
    internal bool UsePathOutline { get => GetValue(UsePathOutlineProperty); set => SetValue(UsePathOutlineProperty, value); }
    internal static readonly StyledProperty<Size> PathLayoutSizeProperty = AvaloniaProperty.Register<SurfaceOutline, Size>(nameof(PathLayoutSize));
    internal Size PathLayoutSize { get => GetValue(PathLayoutSizeProperty); set => SetValue(PathLayoutSizeProperty, value); }
    internal static readonly StyledProperty<Rect?> PathBoundsProperty = AvaloniaProperty.Register<SurfaceOutline, Rect?>(nameof(PathBounds));
    internal Rect? PathBounds { get => GetValue(PathBoundsProperty); set => SetValue(PathBoundsProperty, value); }
    private BrushSnapshotObserver? _ink;
    private PathBorderDrawing? _pathBorder;
    private PathGeometry? _shapePath;
    internal PathGeometry? ShapePath
    {
        get => _shapePath;
        set
        {
            if (ReferenceEquals(_shapePath, value)) return;
            _shapePath = value;
            ObserveInk();
            _pathBorder?.ClearImage();
            InvalidateVisual();
        }
    }
    private readonly Border _fallback;

    static SurfaceOutline() => AffectsRender<SurfaceOutline>(BorderBrushProperty, BorderThicknessProperty, CornerRadiusProperty, UseHairlineProperty, UsePathOutlineProperty, PathLayoutSizeProperty, PathBoundsProperty);
    public SurfaceOutline()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.LowQuality);
        _fallback = new Border
        {
            [!FlowDirectionProperty] = this[!FlowDirectionProperty],
            [!Border.BorderBrushProperty] = this[!BorderBrushProperty],
            [!Border.BorderThicknessProperty] = this[!BorderThicknessProperty],
            [!Border.CornerRadiusProperty] = this[!CornerRadiusProperty],
            IsHitTestVisible = false
        };
        VisualChildren.Add(_fallback);
        _fallback.IsVisible = !BorderThickness.IsUniform;
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BorderBrushProperty) ObserveInk();
        if (_fallback is not null) _fallback.IsVisible = !BorderThickness.IsUniform;
    }
    private void ObserveInk() => BrushSnapshotObserver.Track(ref _ink, BorderBrush, InvalidateVisual,
        includePatterns: ShapePath is not null && BorderBrush is GradientBrush);
    protected override Size MeasureOverride(Size availableSize) { _fallback.Measure(availableSize); return default; }
    protected override Size ArrangeOverride(Size finalSize) { _fallback.Arrange(new Rect(finalSize)); return finalSize; }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pathBorder?.Dispose();
        _pathBorder = null;
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        if (!BorderThickness.IsUniform || BorderBrush is null || BorderThickness.Top < 0
            || (BorderThickness.Top == 0 && !UseHairline) || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var width = (float)Bounds.Width * scale;
        var height = (float)Bounds.Height * scale;
        var stroke = MathF.Min(BorderThickness.Top == 0 ? 1 : MathF.Ceiling((float)BorderThickness.Top * scale),
            MathF.Ceiling(MathF.Min(width, height) / 2));
        if (ShapePath is { } shape)
        {
            if (stroke * 2 > MathF.Min(width, height)) context.DrawGeometry(BorderBrush, null, shape);
            else (_pathBorder ??= new()).DrawShape(context, this, shape, BorderBrush, scale, stroke);
            return;
        }
        if (UsePathOutline)
        {
            var layout = PathLayoutSize == default ? Bounds.Size : PathLayoutSize;
            var minimum = MathF.Min((float)layout.Width * scale, (float)layout.Height * scale);
            stroke = MathF.Min(BorderThickness.Top == 0 ? 1 : MathF.Ceiling((float)BorderThickness.Top * scale), MathF.Ceiling(minimum / 2));
            (_pathBorder ??= new()).DrawRounded(context, PathBounds ?? new Rect(Bounds.Size), CornerRadius,
                layout, BorderBrush, scale, stroke, stroke * 2 > minimum);
            return;
        }
        if (!CornerRadius.IsUniform)
        {
            if (BorderBrush is ISolidColorBrush ink)
            {
                context.Custom(new RoundedBorderDrawing(Bounds.Size, CornerRadius, scale, stroke, 0, ink.Color, ink.Opacity));
                return;
            }
            // Keep native brush coordinates for gradients and other Avalonia brushes.
            // Compose creates the outer rounded path, then subtracts a full-stroke inset
            // with each corner independently shrunk. A centered Border is not equivalent.
            CornerRadius InsetCorners(float inset) => new(
                MathF.Max(0, (float)CornerRadius.TopLeft * scale - inset) / scale,
                MathF.Max(0, (float)CornerRadius.TopRight * scale - inset) / scale,
                MathF.Max(0, (float)CornerRadius.BottomRight * scale - inset) / scale,
                MathF.Max(0, (float)CornerRadius.BottomLeft * scale - inset) / scale);

            var outer = RoundedRectangleGeometry.Create(new Rect(0, 0, width / scale, height / scale), InsetCorners(0));
            if (stroke * 2 >= MathF.Min(width, height))
                context.DrawGeometry(BorderBrush, null, outer);
            else
            {
                var inner = RoundedRectangleGeometry.Create(new Rect(stroke / scale, stroke / scale,
                    (width - stroke * 2) / scale, (height - stroke * 2) / scale), InsetCorners(stroke));
                context.DrawGeometry(BorderBrush, null, new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner));
            }
            return;
        }

        var radius = MathF.Min((float)CornerRadius.TopLeft * scale, MathF.Min(width, height) / 2);
        if (stroke * 2 > MathF.Min(width, height))
            context.DrawRectangle(BorderBrush, null, new RoundedRect(new Rect(Bounds.Size), radius / scale));
        else if (radius < stroke / 2)
        {
            // Small outer radius with a sharp inner rectangle, as in Border.kt's clip difference.
            var outer = new RectangleGeometry(new Rect(Bounds.Size), radius / scale, radius / scale);
            var inner = new RectangleGeometry(new Rect(stroke / scale, stroke / scale,
                (width - stroke * 2) / scale, (height - stroke * 2) / scale));
            context.DrawGeometry(BorderBrush, null, new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner));
        }
        else
        {
            var half = stroke / 2;
            context.DrawRectangle(null, new Pen(BorderBrush, stroke / scale), new RoundedRect(
                new Rect(half / scale, half / scale, (width - stroke) / scale, (height - stroke) / scale),
                (radius - half) / scale));
        }

    }
}
