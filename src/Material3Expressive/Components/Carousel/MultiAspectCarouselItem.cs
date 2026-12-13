using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Rendering;
using SmoothScroll.Avalonia.Controls;

namespace Material3Expressive.Components;

/// <summary>Clips and parallaxes content at a scrolling viewport's edges without changing its layout size.</summary>
public partial class MultiAspectCarouselItem : ContentControl
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<MultiAspectCarouselItem>();
    /// <summary>Optional logical mask shape. Null uses CornerRadius; an active border remembers its initial shape.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly StyledProperty<Control?> ViewportProperty =
        AvaloniaProperty.Register<MultiAspectCarouselItem, Control?>(nameof(Viewport));
    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<MultiAspectCarouselItem, Orientation>(nameof(Orientation), Orientation.Horizontal);
    public static readonly StyledProperty<bool> UseItemCrossAxisSizeProperty =
        AvaloniaProperty.Register<MultiAspectCarouselItem, bool>(nameof(UseItemCrossAxisSize));
    public static readonly StyledProperty<MultiAspectCarouselItemDrawInfo?> DrawInfoProperty =
        AvaloniaProperty.Register<MultiAspectCarouselItem, MultiAspectCarouselItemDrawInfo?>(nameof(DrawInfo));
    public static readonly DirectProperty<MultiAspectCarouselItem, MultiAspectCarouselItemDrawInfo> ActualDrawInfoProperty =
        AvaloniaProperty.RegisterDirect<MultiAspectCarouselItem, MultiAspectCarouselItemDrawInfo>(nameof(ActualDrawInfo), owner => owner.ActualDrawInfo);

    /// <summary>The clipping viewport. When omitted, uses the nearest ScrollViewer's content presenter.</summary>
    public Control? Viewport { get => GetValue(ViewportProperty); set => SetValue(ViewportProperty, value); }
    public Orientation Orientation { get => GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }
    /// <summary>Use item height/width for the aspect ratio, as in a lazy grid. Lists use the viewport cross axis.</summary>
    public bool UseItemCrossAxisSize { get => GetValue(UseItemCrossAxisSizeProperty); set => SetValue(UseItemCrossAxisSizeProperty, value); }
    /// <summary>Optional layout-owned mask. Null observes the actual viewport and item bounds.</summary>
    public MultiAspectCarouselItemDrawInfo? DrawInfo { get => GetValue(DrawInfoProperty); set => SetValue(DrawInfoProperty, value); }

    private MultiAspectCarouselItemDrawInfo _actualDrawInfo;
    public MultiAspectCarouselItemDrawInfo ActualDrawInfo => _actualDrawInfo;
    private Border? _mask;
    private ContentPresenter? _content;
    private SurfaceOutline? _outline;
    private readonly TranslateTransform _translation = new();
    private ScrollViewer? _viewer;
    private readonly CarouselMaskShape _maskShape, _borderShape;

    public MultiAspectCarouselItem()
    {
        _maskShape = new(ShapeChanged);
        _borderShape = new(ShapeChanged);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ReleaseComposition();
        base.OnApplyTemplate(e);
        _maskShape.Reset(); _borderShape.Reset();
        _mask = e.NameScope.Find<Border>("PART_Mask");
        _content = e.NameScope.Find<ContentPresenter>("PART_ContentPresenter");
        _outline = e.NameScope.Find<SurfaceOutline>("PART_Outline");
        if (_content is not null) _content.RenderTransform = _translation;
        UpdateMask();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += LayoutChanged;
        _viewer = this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        if (_viewer is not null) _viewer.ScrollChanged += ScrollChanged;
        UpdateMask();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ReleaseComposition();
        LayoutUpdated -= LayoutChanged;
        if (_viewer is not null) _viewer.ScrollChanged -= ScrollChanged;
        _viewer = null;
        _maskShape.Reset(); _borderShape.Reset();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ViewportProperty || change.Property == OrientationProperty ||
            change.Property == UseItemCrossAxisSizeProperty || change.Property == DrawInfoProperty ||
            change.Property == CornerRadiusProperty || change.Property == ShapeProperty || change.Property == FlowDirectionProperty ||
            change.Property == BorderBrushProperty || change.Property == BorderThicknessProperty)
            ShapeChanged();
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        UpdateMask();
    }

    private void ShapeChanged()
    {
        ReleaseComposition();
        UpdateMask();
    }

    private void LayoutChanged(object? sender, EventArgs e) => UpdateMask();
    private void ScrollChanged(object? sender, ScrollChangedEventArgs e) => UpdateMask();

    // LazyListMeasure and LazyGridMeasure keep the preceding item/line while
    // its trailing spacing still intersects the viewport. Negative spacing is
    // balanced by minOffset, and the final item has no trailing spacing.
    private float TrailingSpacing => (float)Math.Max(0, this.GetVisualParent() switch
    {
        StackPanel stack when stack.Orientation == Orientation &&
            stack.Children.LastOrDefault(child => child.IsVisible) != this => stack.Spacing,
        Grid grid when Orientation == Orientation.Horizontal &&
            Grid.GetColumn(this) + Grid.GetColumnSpan(this) < grid.ColumnDefinitions.Count => grid.ColumnSpacing,
        Grid grid when Orientation == Orientation.Vertical &&
            Grid.GetRow(this) + Grid.GetRowSpan(this) < grid.RowDefinitions.Count => grid.RowSpacing,
        _ => 0
    });

    private void UpdateMask()
    {
        if (_mask is null || _content is null || _outline is null || !this.IsAttachedToVisualTree()) return;
        var horizontal = Orientation == Orientation.Horizontal;
        var viewport = Viewport ?? _viewer?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.Name == "PART_ContentPresenter" && control.TemplatedParent == _viewer);
        var size = _mask.Bounds.Size;
        var main = (float)(horizontal ? size.Width : size.Height);
        var cross = (float)(horizontal ? size.Height : size.Width);
        var density = LayoutHelper.GetLayoutScale(this);
        _maskShape.Configure(Shape, CornerRadius, remember: false);
        if (BorderBrush is null || BorderThickness == default) _borderShape.Reset();
        else _borderShape.Configure(Shape, CornerRadius, remember: true);
        if (_borderShape.HasShape && !BorderThickness.IsUniform)
            throw new InvalidOperationException("MaterialShape borders require uniform BorderThickness.");

        var info = DrawInfo;
        var composited = false;
        if (info is null && viewport is ScrollPresenter presenter &&
            presenter.CompositionPosition is { } position && presenter.Child is { } child &&
            this.TranslatePoint(default, child) is { } local &&
            this.TranslatePoint(new Point(Bounds.Width, Bounds.Height), child) is { } opposite)
        {
            // Layout is intentionally throttled during physical scrolling. Measure
            // relative to the content root once, then subtract the physical tracker.
            var margin = child.Margin + presenter.Padding;
            var layout = new MaskLayout(size, Orientation,
                horizontal ? Math.Min(local.X, opposite.X) : Math.Min(local.Y, opposite.Y),
                horizontal ? margin.Left : margin.Top, presenter.Bounds.Size, UseItemCrossAxisSize, TrailingSpacing);
            info = layout.At(position, presenter.ZoomFactor);
            composited = BindComposition(presenter, layout, density);
        }
        else if (info is null && viewport is not null && this.TranslatePoint(default, viewport) is { } origin &&
            this.TranslatePoint(new Point(Bounds.Width, Bounds.Height), viewport) is { } end)
        {
            var offset = (float)(horizontal ? Math.Min(origin.X, end.X) : Math.Min(origin.Y, end.Y));
            var viewportMain = (float)(horizontal ? viewport.Bounds.Width : viewport.Bounds.Height);
            var viewportCross = (float)(horizontal ? viewport.Bounds.Height : viewport.Bounds.Width);
            info = MultiAspectCarouselItemDrawInfo.Calculate(0, viewportMain, offset, main,
                UseItemCrossAxisSize ? cross : viewportCross,
                offset < viewportMain && offset + main + TrailingSpacing > 0, Orientation);
        }
        if (!composited) ReleaseComposition();
        SetAndRaise(ActualDrawInfoProperty, ref _actualDrawInfo,
            info ?? MultiAspectCarouselItemDrawInfo.Calculate(0, main, 0, main, cross, orientation: Orientation));
        var rect = ActualDrawInfo.Mask(size);
        if (rect.Width < 0 || rect.Height < 0) return;
        _mask.Clip = _maskShape.Geometry(rect, FlowDirection, density, size);
        var translation = composited ? default : ActualDrawInfo.Translation;
        _translation.X = translation.X;
        _translation.Y = translation.Y;
        if (composited)
        {
            _outline.Width = size.Width;
            _outline.Height = size.Height;
            _outline.RenderTransform = null;
            _outline.ShapePath = null;
            _outline.CornerRadius = _borderShape.Corners;
            return;
        }
        _outline.Width = _borderShape.HasShape ? size.Width : rect.Width;
        _outline.Height = _borderShape.HasShape ? size.Height : rect.Height;
        _outline.PathLayoutSize = size;
        _outline.PathBounds = rect;
        _outline.RenderTransform = _borderShape.HasShape ? null : new TranslateTransform(rect.X, rect.Y);
        // maskBorder remembers MaskShape without shape keys; maskClip updates its shape.
        // Preserve that distinction rather than silently fixing the fixed upstream behavior.
        _outline.ShapePath = _borderShape.HasShape ? _borderShape.Geometry(rect, FlowDirection, density, size) : null;
        _outline.CornerRadius = _borderShape.Corners;
    }
}

internal sealed class CarouselMask : Border
{
    protected override bool BypassFlowDirectionPolicies => true;
}
