// TextFieldDefaults.Container / OutlinedTextFieldDefaults.Container at the fixed AndroidX baseline.
// Copyright The Android Open Source Project. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

/// <summary>Animated field background and indicator for a custom editor. Its interaction source
/// supplies focus pairs and the parent supplies its size.</summary>
public class TextFieldContainer : TemplatedControl
{
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<TextFieldContainer, MaterialInteractionSource?>(nameof(InteractionSource));
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<TextFieldContainer>();
    public static readonly StyledProperty<bool> IsErrorProperty = MaterialTextField.IsErrorProperty.AddOwner<TextFieldContainer>();
    public static readonly StyledProperty<double> FocusedIndicatorThicknessProperty =
        MaterialTextField.FocusedIndicatorThicknessProperty.AddOwner<TextFieldContainer>();
    public static readonly StyledProperty<double> UnfocusedIndicatorThicknessProperty =
        MaterialTextField.UnfocusedIndicatorThicknessProperty.AddOwner<TextFieldContainer>();

    internal static readonly StyledProperty<TextFieldIndicatorColors?> IndicatorColorsProperty =
        AvaloniaProperty.Register<TextFieldContainer, TextFieldIndicatorColors?>(nameof(IndicatorColors));
    internal TextFieldIndicatorColors? IndicatorColors { get => GetValue(IndicatorColorsProperty); set => SetValue(IndicatorColorsProperty, value); }
    private IBrush? IndicatorPaint => IndicatorColors is { } colors
        ? new Avalonia.Media.Immutable.ImmutableSolidColorBrush(!IsEffectivelyEnabled ? colors.Disabled : IsError ? colors.Error : _indicatorFocused ? colors.Focused : colors.Unfocused)
        : BorderBrush;

    internal static readonly StyledProperty<bool> OutlinedProperty =
        AvaloniaProperty.Register<TextFieldContainer, bool>(nameof(Outlined));
    internal static readonly StyledProperty<MotionSpring?> SpatialAnimationProperty = TextFieldLayout.SpatialAnimationProperty.AddOwner<TextFieldContainer>();
    internal static readonly StyledProperty<MotionSpring?> FastEffectsAnimationProperty = TextFieldLayout.FastEffectsAnimationProperty.AddOwner<TextFieldContainer>();
    internal bool Outlined { get => GetValue(OutlinedProperty); set => SetValue(OutlinedProperty, value); }
    internal MotionSpring? SpatialAnimation { get => GetValue(SpatialAnimationProperty); set => SetValue(SpatialAnimationProperty, value); }
    internal MotionSpring? FastEffectsAnimation { get => GetValue(FastEffectsAnimationProperty); set => SetValue(FastEffectsAnimationProperty, value); }

    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public bool IsError { get => GetValue(IsErrorProperty); set => SetValue(IsErrorProperty, value); }
    public double FocusedIndicatorThickness { get => GetValue(FocusedIndicatorThicknessProperty); set => SetValue(FocusedIndicatorThicknessProperty, value); }
    public double UnfocusedIndicatorThickness { get => GetValue(UnfocusedIndicatorThicknessProperty); set => SetValue(UnfocusedIndicatorThicknessProperty, value); }

    private readonly List<MaterialInteractionEvent.Focus> _focuses = [];
    private MaterialInteractionSource? _source;
    private TextFieldDecoration? _decoration;
    private AnimationChildScope? _scope;
    private TextFieldContainerMotion? _motion;
    private bool _focused, _indicatorFocused, _pending, _indicatorParametersChanged;

    private float TargetWidth => (float)(IsEffectivelyEnabled && (Outlined ? _focused : _indicatorFocused)
        ? FocusedIndicatorThickness : UnfocusedIndicatorThickness);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _decoration = e.NameScope.Find<TextFieldDecoration>("PART_Decoration");
        if (this.IsAttachedToVisualTree()) Start();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Start();
    }

    private void Start()
    {
        if (_decoration is null) return;
        if (_scope is null)
        {
            _scope = AnimationScope.CreateAttachment(this, "Text field container");
            _motion = new(_scope, IsEffectivelyEnabled, TargetWidth, Background, IndicatorPaint, Paint);
            Observe(InteractionSource);
        }
        Paint();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _scope?.Dispose();
        _scope = null;
        _motion = null;
        Observe(null);
        _focused = _indicatorFocused = _pending = _indicatorParametersChanged = false;
        PseudoClasses.Set(":source-focus", false);
        PseudoClasses.Set(":indicator-focus", false);
        base.OnDetachedFromVisualTree(e);
    }

    private void Observe(MaterialInteractionSource? source)
    {
        if (ReferenceEquals(source, _source)) return;
        if (_source is not null) _source.Interaction -= Interaction;
        _focuses.Clear();
        // IndicatorLineNode resets its collector without invalidating the displayed indicator.
        // collectIsFocusedAsState keeps the remembered value until the next event.
        _indicatorFocused = false;
        _source = source;
        if (source is not null) source.Interaction += Interaction;
    }

    private void Interaction(MaterialInteractionEvent interaction)
    {
        if (interaction is MaterialInteractionEvent.Focus focus) _focuses.Add(focus);
        else if (interaction is MaterialInteractionEvent.Unfocus unfocus) _focuses.Remove(unfocus.Start);
        var focused = _focuses.Count != 0;
        if (!Outlined && focused != _indicatorFocused)
        {
            _indicatorFocused = focused;
            UpdateFilledIndicator();
        }
        if (focused == _focused) return;
        _focused = focused;
        PseudoClasses.Set(":source-focus", focused);
        ScheduleTargets();
    }

    private void UpdateFilledIndicator()
    {
        PseudoClasses.Set(":indicator-focus", _indicatorFocused);
        _indicatorParametersChanged = false;
        if (SpatialAnimation is { } spatial && FastEffectsAnimation is { } effects)
            _motion?.UpdateFilledIndicator(IsEffectivelyEnabled, TargetWidth, IndicatorPaint, spatial, effects);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_scope is null) return;
        if (e.Property == InteractionSourceProperty) Observe(InteractionSource);
        else if (e.Property == BoundsProperty || e.Property == FlowDirectionProperty) Paint();
        else if (e.Property == ShapeProperty || e.Property == CornerRadiusProperty)
        {
            Paint();
            if (TemplatedParent is TextFieldIndicatorLine) { _indicatorParametersChanged = true; ScheduleTargets(); }
        }
        // With a null colors argument IndicatorLineNode reads the scheme at the next
        // invalidation. A scheme change alone does not restart its color animation.
        else if (TemplatedParent is TextFieldIndicatorLine && e.Property == BorderBrushProperty) return;
        else if (e.Property == IsEffectivelyEnabledProperty || e.Property == IsErrorProperty ||
            e.Property == BorderBrushProperty || e.Property == IndicatorColorsProperty || e.Property == FocusedIndicatorThicknessProperty ||
            e.Property == UnfocusedIndicatorThicknessProperty || e.Property == OutlinedProperty ||
            e.Property == SpatialAnimationProperty || e.Property == FastEffectsAnimationProperty)
        {
            _indicatorParametersChanged = true;
            ScheduleTargets();
        }
        else if (e.Property == BackgroundProperty) ScheduleTargets();
    }

    private void ScheduleTargets()
    {
        if (_pending || _scope is not { } scope) return;
        _pending = true;
        _ = scope.Launch(async ct =>
        {
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            _pending = false;
            if (SpatialAnimation is not { } spatial || FastEffectsAnimation is not { } effects) return;
            if (!Outlined && _indicatorParametersChanged) UpdateFilledIndicator();
            _motion?.Update(Outlined, IsEffectivelyEnabled, TargetWidth, Background, IndicatorPaint, spatial, effects);
            Paint();
        }, "Text field container targets");
    }

    private void Paint()
    {
        if (_motion is not { } motion) return;
        var size = Bounds.Size;
        _decoration?.Update(new Rect(size), default, size, Outlined, motion.Background(Background),
            motion.Indicator(IndicatorPaint), motion.Thickness, CornerRadius, Shape);
    }
}
