using Material3Expressive.Foundation.Interaction;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// Surface's minimumInteractiveComponentSize outside the FAB's sizeIn/defaultMinSize.
internal sealed class FabLayout : Decorator, IMinimumInteractiveLayout
{
    public FabLayout() => MaterialInteractiveSize.BindDefault(this);

    public static readonly StyledProperty<double> ContainerMinSizeProperty = AvaloniaProperty.Register<FabLayout, double>(nameof(ContainerMinSize));
    public double ContainerMinSize { get => GetValue(ContainerMinSizeProperty); set => SetValue(ContainerMinSizeProperty, value); }
    // Only the ordinary FAB supplies a separate width. The toolbar keeps its square minimum.
    public static readonly StyledProperty<double?> ContainerMinWidthProperty = AvaloniaProperty.Register<FabLayout, double?>(nameof(ContainerMinWidth));
    public double? ContainerMinWidth { get => GetValue(ContainerMinWidthProperty); set => SetValue(ContainerMinWidthProperty, value); }
    private Size _container;
    public Point? MinimumInteractivePadding
    {
        get
        {
            var scale = LayoutHelper.GetLayoutScale(this);
            var interactive = MaterialInteractiveSize.Resolve(this);
            return new Point(Math.Max(0, MathUtils.RoundToInt((interactive - _container.Width) * scale / 2)) / scale,
                Math.Max(0, MathUtils.RoundToInt((interactive - _container.Height) * scale / 2)) / scale);
        }
    }
    static FabLayout() => AffectsMeasure<FabLayout>(ContainerMinSizeProperty, ContainerMinWidthProperty,
        MaterialInteractiveSize.MinimumProperty, MaterialInteractiveSize.DefaultMinimumProperty);
    protected override Size MeasureOverride(Size available)
    {
        Child?.Measure(available);
        var content = Child?.DesiredSize ?? default;
        var scale = LayoutHelper.GetLayoutScale(this);
        var minimumWidth = MathUtils.PxToDip(MathUtils.DipToPx(ContainerMinWidth ?? ContainerMinSize, scale), scale);
        var minimumHeight = MathUtils.PxToDip(MathUtils.DipToPx(ContainerMinSize, scale), scale);
        _container = new Size(
            double.IsNaN(Width) ? Math.Max(content.Width, Math.Min(MinWidth > 0 ? MinWidth : minimumWidth, available.Width)) : available.Width,
            double.IsNaN(Height) ? Math.Max(content.Height, Math.Min(MinHeight > 0 ? MinHeight : minimumHeight, available.Height)) : available.Height);
        var interactive = MaterialInteractiveSize.Resolve(this);
        return new Size(Math.Max(_container.Width, interactive), Math.Max(_container.Height, interactive));
    }
    protected override Size ArrangeOverride(Size final)
    {
        var interactive = MaterialInteractiveSize.Resolve(this);
        var width = double.IsNaN(Width) && HorizontalAlignment != HorizontalAlignment.Stretch && final.Width <= interactive ? Math.Min(_container.Width, final.Width) : final.Width;
        var height = double.IsNaN(Height) && VerticalAlignment != VerticalAlignment.Stretch && final.Height <= interactive ? Math.Min(_container.Height, final.Height) : final.Height;
        var scale = LayoutHelper.GetLayoutScale(this);
        double Center(double outer, double inner) => (MathUtils.RoundToInt((Math.Max(outer, interactive) - inner) * scale / 2) + Math.Truncate((outer - Math.Max(outer, interactive)) * scale / 2)) / scale;
        Child?.Arrange(new Rect(Center(final.Width, width), Center(final.Height, height), width, height));
        return final;
    }
}

// Standard FAB prefers its explicit icon slot and otherwise retains the Button content path.
internal sealed class FabIconContentLayout : Panel
{
    private bool _hasIcon;
    private FloatingActionButton? Owner => this.FindAncestorOfType<FloatingActionButton>();

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2) return default;
        _hasIcon = Owner?.HasIcon == true;
        var icon = Children[0];
        var content = Children[1];
        icon.IsVisible = _hasIcon;
        content.IsVisible = !_hasIcon;
        var active = _hasIcon ? icon : content;
        active.Measure(availableSize);
        return active.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 2) return finalSize;
        var active = _hasIcon ? Children[0] : Children[1];
        active.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        return finalSize;
    }
}
