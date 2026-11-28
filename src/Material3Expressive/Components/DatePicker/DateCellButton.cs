// DatePickerColors.dayContentColor/dayContainerColor/yearContentColor/yearContainerColor,
// pinned AndroidX Material3 DatePicker.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

internal sealed class DateCellButton : Button
{
    public static readonly StyledProperty<Color> LabelColorProperty = AvaloniaProperty.Register<DateCellButton, Color>(nameof(LabelColor));
    public static readonly StyledProperty<Color> ContainerColorProperty = AvaloniaProperty.Register<DateCellButton, Color>(nameof(ContainerColor));
    public static readonly StyledProperty<MotionSpring> EffectsProperty = AvaloniaProperty.Register<DateCellButton, MotionSpring>(nameof(Effects));
    public Color LabelColor { get => GetValue(LabelColorProperty); set => SetValue(LabelColorProperty, value); }
    public Color ContainerColor { get => GetValue(ContainerColorProperty); set => SetValue(ContainerColorProperty, value); }
    public MotionSpring Effects { get => GetValue(EffectsProperty); set => SetValue(EffectsProperty, value); }

    private readonly SolidColorBrush _label = new(), _container = new();
    private AnimatedState<Color>? _labelState, _containerState;
    private bool _start, _inRange, _changing, _ready;

    internal DateCellButton()
    {
        Foreground = _label;
        Background = _container;
    }

    internal void SetSelection(bool selected, bool start = false, bool inRange = false)
    {
        _changing = true;
        _start = start;
        _inRange = inRange;
        Classes.Set("selected", selected);
        Classes.Set("in-range", inRange);
        _changing = false;
        UpdateColors();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _ready = true;
        UpdateColors();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateColors();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _labelState?.Dispose(); _labelState = null;
        _containerState?.Dispose(); _containerState = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelColorProperty || change.Property == ContainerColorProperty ||
            change.Property == EffectsProperty || change.Property == IsEffectivelyEnabledProperty) UpdateColors();
    }

    private void UpdateColors()
    {
        if (!_ready || _changing || VisualRoot is null) return;
        var year = Tag is int;
        var label = LabelColor;
        var container = ContainerColor;
        if (!IsEffectivelyEnabled)
        {
            // DatePickerDefaults copies alpha onto each individual color, including the
            // selected label over its translucent container. The today border stays opaque.
            label = Color.FromArgb(97, label.R, label.G, label.B);
            if (Classes.Contains("selected")) container = Color.FromArgb(97, container.R, container.G, container.B);
        }
        Apply(ref _labelState, _label, label, year || !_inRange);
        Apply(ref _containerState, _container, container, year || _start);
    }

    private void Apply(ref AnimatedState<Color>? state, SolidColorBrush brush, Color target, bool animate)
    {
        if (!animate || Effects is not { Stiffness: > 0, DampingRatio: > 0 } spring)
        {
            state?.Dispose(); state = null;
            brush.Color = target;
            return;
        }
        // Entering a different composable branch creates animateColorAsState with the new
        // target as its initial value. Only subsequent target changes run a spring.
        if (state is null)
        {
            state = AnimatedState.Create(this, target, AnimationCommitPhase.AfterFrame, AnimationInterruptionMode.Restart);
            brush.Color = target;
            state.ValueChanged += value => brush.Color = value;
        }
        else if (state.TargetValue != target)
            state.UpdateTarget(target, new SpringSpec<Color>(spring.DampingRatio, spring.Stiffness));
    }
}
