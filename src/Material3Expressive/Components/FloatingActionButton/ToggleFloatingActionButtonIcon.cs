// FloatingActionButtonMenu.kt / ToggleFloatingActionButtonDefaults.animateIcon;
// fixed AndroidX 919e948eaa35 and Core 81dc27113bb0, Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

/// <summary>An image or live visual subtree whose size and SrcIn tint follow its containing Toggle FAB.</summary>
public sealed partial class ToggleFloatingActionButtonIcon : MaterialIcon
{
    public static readonly StyledProperty<Control?> ChildProperty =
        AvaloniaProperty.Register<ToggleFloatingActionButtonIcon, Control?>(nameof(Child));
    public static readonly StyledProperty<Func<float, double>?> SizeProperty =
        AvaloniaProperty.Register<ToggleFloatingActionButtonIcon, Func<float, double>?>(nameof(Size));
    public static readonly StyledProperty<Func<float, Color>?> ColorProperty =
        AvaloniaProperty.Register<ToggleFloatingActionButtonIcon, Func<float, Color>?>(nameof(Color));

    /// <summary>Live artwork. Takes precedence over Source until cleared. Its own controls handle RTL layout.</summary>
    public Control? Child { get => GetValue(ChildProperty); set => SetValue(ChildProperty, value); }
    /// <summary>Size in DIP for the current checked progress. Null consumes the containing Toggle FAB's themed icon size.</summary>
    public Func<float, double>? Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    /// <summary>Whole-layer SrcIn tint for the current checked progress. Null consumes the containing Toggle FAB's themed icon color.</summary>
    public Func<float, Color>? Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    private ToggleFloatingActionButton? _owner;
    private IconLayer? _layer;
    private IDisposable? _width, _height, _foreground, _tint;
    private double _appliedSize = double.NaN;
    private Color? _appliedColor;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = this.FindAncestorOfType<ToggleFloatingActionButton>();
        if (_owner is null) return;
        _owner.PropertyChanged += OwnerChanged;
        LayoutUpdated += UpdateAfterLayout;
        _tint = SetValue(IsTintEnabledProperty, true, BindingPriority.Animation);
        UpdateAppearance();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is { } owner) owner.PropertyChanged -= OwnerChanged;
        _owner = null;
        LayoutUpdated -= UpdateAfterLayout;
        _width?.Dispose(); _height?.Dispose(); _foreground?.Dispose(); _tint?.Dispose();
        _width = _height = _foreground = _tint = null;
        _appliedSize = double.NaN; _appliedColor = null;
        _layer?.SetTint(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SizeProperty || change.Property == ColorProperty) UpdateAppearance();
        if (change.Property == ChildProperty)
        {
            if (_layer is { } old)
            {
                old.Children.Clear();
                VisualChildren.Remove(old);
                LogicalChildren.Remove(old);
                _layer = null;
            }
            if (Child is { } child)
            {
                _layer = new IconLayer(child);
                _layer.SetTint(_appliedColor);
                LogicalChildren.Add(_layer);
                VisualChildren.Add(_layer);
            }
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_layer is null) return base.MeasureOverride(availableSize);
        _layer.Measure(availableSize);
        return _layer.DesiredSize;
    }

    public override void Render(DrawingContext context)
    {
        if (_layer is null) base.Render(context);
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ToggleFloatingActionButton.CheckedProgressProperty ||
            change.Property == ToggleFloatingActionButton.IconSizeProperty ||
            change.Property == ToggleFloatingActionButton.IconColorProperty ||
            change.Property == ToggleFloatingActionButton.IconSizeFunctionProperty ||
            change.Property == ToggleFloatingActionButton.IconColorFunctionProperty)
            UpdateAppearance();
    }

    // Reevaluate physical rounding when a live window changes density; no frame polling.
    private void UpdateAfterLayout(object? sender, EventArgs e) => UpdateAppearance();

    private void UpdateAppearance()
    {
        if (_owner is not { } owner) return;
        var sizeFunction = Size ?? owner.IconSizeFunction;
        var colorFunction = Color ?? owner.IconColorFunction;
        if (sizeFunction is null || colorFunction is null) return;
        var progress = owner.CheckedProgress;
        var size = sizeFunction(progress);
        if (!double.IsFinite(size) || size < 0) throw new ArgumentOutOfRangeException(nameof(Size), "Icon size must be finite and nonnegative.");
        var density = LayoutHelper.GetLayoutScale(this);
        size = MathUtils.PxToDip(MathUtils.DipToPx((float)size, (float)density), density);
        var color = colorFunction(progress);
        if (_appliedSize != size)
        {
            _width?.Dispose(); _height?.Dispose();
            _width = SetValue(WidthProperty, size, BindingPriority.Animation);
            _height = SetValue(HeightProperty, size, BindingPriority.Animation);
            _appliedSize = size;
        }
        if (_appliedColor != color)
        {
            _foreground?.Dispose();
            _foreground = SetValue(ForegroundProperty, new SolidColorBrush(color), BindingPriority.Animation);
            _appliedColor = color;
            _layer?.SetTint(color);
        }
    }
}
