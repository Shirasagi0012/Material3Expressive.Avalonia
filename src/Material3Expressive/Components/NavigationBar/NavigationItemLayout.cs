using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

// Only the regular bar and rail have these two progress tracks and label placement rules.
// Each concrete layout retains its own constraints, measurement and press coordinates.
internal abstract class NavigationItemLayout : Panel
{
    public static readonly StyledProperty<SpringSpec> EffectsAnimationProperty =
        AvaloniaProperty.Register<NavigationItemLayout, SpringSpec>(nameof(EffectsAnimation));
    public SpringSpec EffectsAnimation { get => GetValue(EffectsAnimationProperty); set => SetValue(EffectsAnimationProperty, value); }

    public static readonly StyledProperty<SpringSpec> IndicatorSizeAnimationProperty =
        AvaloniaProperty.Register<NavigationItemLayout, SpringSpec>(nameof(IndicatorSizeAnimation));
    public SpringSpec IndicatorSizeAnimation { get => GetValue(IndicatorSizeAnimationProperty); set => SetValue(IndicatorSizeAnimationProperty, value); }

    public static readonly StyledProperty<bool> HasLabelProperty =
        AvaloniaProperty.Register<NavigationItemLayout, bool>(nameof(HasLabel));
    public bool HasLabel { get => GetValue(HasLabelProperty); set => SetValue(HasLabelProperty, value); }

    public static readonly StyledProperty<bool> AlwaysShowLabelProperty =
        AvaloniaProperty.Register<NavigationItemLayout, bool>(nameof(AlwaysShowLabel), true);
    public bool AlwaysShowLabel { get => GetValue(AlwaysShowLabelProperty); set => SetValue(AlwaysShowLabelProperty, value); }

    public static readonly StyledProperty<float> AlphaProgressProperty =
        AvaloniaProperty.Register<NavigationItemLayout, float>(nameof(AlphaProgress));
    public float AlphaProgress { get => GetValue(AlphaProgressProperty); set => SetValue(AlphaProgressProperty, value); }

    public static readonly StyledProperty<float> SizeProgressProperty =
        AvaloniaProperty.Register<NavigationItemLayout, float>(nameof(SizeProgress));
    public float SizeProgress { get => GetValue(SizeProgressProperty); set => SetValue(SizeProgressProperty, value); }

    public static readonly StyledProperty<double> IndicatorWidthProperty =
        AvaloniaProperty.Register<NavigationItemLayout, double>(nameof(IndicatorWidth));
    public double IndicatorWidth { get => GetValue(IndicatorWidthProperty); set => SetValue(IndicatorWidthProperty, value); }

    public static readonly StyledProperty<double> IndicatorHeightProperty =
        AvaloniaProperty.Register<NavigationItemLayout, double>(nameof(IndicatorHeight));
    public double IndicatorHeight { get => GetValue(IndicatorHeightProperty); set => SetValue(IndicatorHeightProperty, value); }

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<NavigationItemLayout, double>(nameof(IconSize));
    public double IconSize { get => GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }

    public static readonly StyledProperty<CornerRadius> IndicatorShapeProperty =
        AvaloniaProperty.Register<NavigationItemLayout, CornerRadius>(nameof(IndicatorShape));
    public CornerRadius IndicatorShape { get => GetValue(IndicatorShapeProperty); set => SetValue(IndicatorShapeProperty, value); }

    public static readonly StyledProperty<double> IndicatorLabelSpacingProperty =
        AvaloniaProperty.Register<NavigationItemLayout, double>(nameof(IndicatorLabelSpacing), 4d);
    public double IndicatorLabelSpacing { get => GetValue(IndicatorLabelSpacingProperty); set => SetValue(IndicatorLabelSpacingProperty, value); }

    static NavigationItemLayout()
    {
        AffectsMeasure<NavigationItemLayout>(HasLabelProperty, IndicatorLabelSpacingProperty, IndicatorWidthProperty,
            IndicatorHeightProperty, IconSizeProperty, SizeProgressProperty);
        AffectsArrange<NavigationItemLayout>(AlwaysShowLabelProperty, AlphaProgressProperty, IndicatorShapeProperty);
    }
}
