using Avalonia;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

internal sealed class FloatingToolbarVisibility : AnimatedVisibility
{
    public static readonly StyledProperty<Foundation.Motion.SpringSpec> SizeAnimationProperty = AvaloniaProperty.Register<FloatingToolbarVisibility, Foundation.Motion.SpringSpec>(nameof(SizeAnimation));
    public Foundation.Motion.SpringSpec SizeAnimation { get => GetValue(SizeAnimationProperty); set => SetValue(SizeAnimationProperty, value); }
    private FloatingToolbar? _owner;
    private Foundation.Motion.SpringSpec? _configuredAnimation;
    private double _configuredScale;
    public static readonly StyledProperty<bool> LeadingProperty = AvaloniaProperty.Register<FloatingToolbarVisibility, bool>(nameof(Leading));
    public bool Leading { get => GetValue(LeadingProperty); set => SetValue(LeadingProperty, value); }
    public FloatingToolbarVisibility() => TargetCommitPhase = AnimationCommitPhase.AfterFrame;
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        var owner = this.FindAncestorOfType<FloatingToolbar>()!;
        _owner = owner;
        Visible = ConfigureTransitions() && owner.EffectiveExpanded;
        base.OnAttachedToVisualTree(e);
        owner.PropertyChanged += Changed;
    }
    private bool ConfigureTransitions()
    {
        var spring = SizeAnimation;
        if (spring.Stiffness <= 0) return false;
        var scale = LayoutHelper.GetLayoutScale(this);
        if (_configuredAnimation == spring && _configuredScale == scale) return true;
        _configuredAnimation = spring;
        _configuredScale = scale;
        if (_owner!.Horizontal)
        {
            Enter = FloatingToolbarDefaults.HorizontalEnterTransition(this,
                Leading ? VisibilityHorizontalAlignment.Start : VisibilityHorizontalAlignment.End, spring);
            Exit = FloatingToolbarDefaults.HorizontalExitTransition(this,
                Leading ? VisibilityHorizontalAlignment.End : VisibilityHorizontalAlignment.Start, spring);
        }
        else
        {
            Enter = FloatingToolbarDefaults.VerticalEnterTransition(this,
                Leading ? VerticalAlignment.Bottom : VerticalAlignment.Top, spring);
            Exit = FloatingToolbarDefaults.VerticalExitTransition(this,
                Leading ? VerticalAlignment.Bottom : VerticalAlignment.Top, spring);
        }
        return true;
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SizeAnimationProperty) UpdateTarget();
    }
    private void Changed(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == FloatingToolbar.EffectiveExpandedProperty) UpdateTarget();
    }
    private void UpdateTarget()
    {
        if (!this.IsAttachedToVisualTree() || _owner is null) return;
        if (ConfigureTransitions()) Visible = _owner.EffectiveExpanded;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is not null) _owner.PropertyChanged -= Changed;
        _owner = null; _configuredAnimation = null;
        base.OnDetachedFromVisualTree(e);
    }
}

// A factory can run while detached. Read density when configuring the actual spring.
// Material passes a spec without an explicit threshold (0.01 physical pixels).
// EnterExitMotion owns IntSize projection and the separate PostExit -> Visible spring.
internal sealed class FloatingToolbarSizeSpec(double damping, double stiffness, AnimatedVisibility owner)
    : SpringSpec<Size>((float)damping, (float)stiffness), IFiniteAnimationSpec<Size>
{
    public new IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<Size> converter)
    {
        var threshold = Spring.DefaultDisplacementThreshold / LayoutHelper.GetLayoutScale(owner);
        return new SpringSpec<Size>(DampingRatio, Stiffness, new Size(threshold, threshold))
            { UseFloatPrecision = true }.Vectorize(converter);
    }
}
