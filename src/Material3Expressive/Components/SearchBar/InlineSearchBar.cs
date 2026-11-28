// SearchBar.kt / SearchBar(inputField, expanded, ...), desktop back-completion path. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>A controlled search surface that expands in place to its parent's available size.</summary>
public class InlineSearchBar : DockedSearchBar
{
    public static readonly StyledProperty<Thickness> WindowInsetsProperty =
        ExpandedFullScreenSearchBar.WindowInsetsProperty.AddOwner<InlineSearchBar>();
    public Thickness WindowInsets { get => GetValue(WindowInsetsProperty); set => SetValue(WindowInsetsProperty, value); }

    public static readonly DirectProperty<InlineSearchBar, float> ExpansionProgressProperty =
        AvaloniaProperty.RegisterDirect<InlineSearchBar, float>(nameof(ExpansionProgress), bar => bar.ExpansionProgress);
    private float _progress;
    public float ExpansionProgress => _progress;

    internal static readonly StyledProperty<TimeSpan> EnterDurationProperty = AvaloniaProperty.Register<InlineSearchBar, TimeSpan>(nameof(EnterDuration));
    internal static readonly StyledProperty<TimeSpan> ExitDurationProperty = AvaloniaProperty.Register<InlineSearchBar, TimeSpan>(nameof(ExitDuration));
    internal static readonly StyledProperty<TimeSpan> AnimationDelayProperty = AvaloniaProperty.Register<InlineSearchBar, TimeSpan>(nameof(AnimationDelay));
    internal TimeSpan EnterDuration { get => GetValue(EnterDurationProperty); set => SetValue(EnterDurationProperty, value); }
    internal TimeSpan ExitDuration { get => GetValue(ExitDurationProperty); set => SetValue(ExitDurationProperty, value); }
    internal TimeSpan AnimationDelay { get => GetValue(AnimationDelayProperty); set => SetValue(AnimationDelayProperty, value); }

    private InlineSearchBarLayout? _layout;
    private AnimationChildScope? _scope;
    private Animatable<float>? _animation;
    private IDisposable? _commit;
    private bool _committedExpanded;

    public InlineSearchBar() => MaterialWindowInsets.EnsureScope(this);
    protected override Type StyleKeyOverride => typeof(InlineSearchBar);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<InlineSearchBarLayout>("PART_Layout");
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scope = AnimationScope.Get(this).CreateChild("Inline search expansion");
        _committedExpanded = IsExpanded;
        _animation = new Animatable<float>(new FloatConverter(), IsExpanded ? 1 : 0, VisibilityThresholds.Float);
        _scope.SubscribeValue(_animation, progress => SetAndRaise(ExpansionProgressProperty, ref _progress, progress));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _commit?.Dispose();
        _commit = null;
        _scope?.Dispose();
        _scope = null;
        _animation = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowInsetsProperty) SetValue(MaterialWindowInsets.AppliedInsetsProperty, WindowInsets);
        if (change.Property == ExpansionProgressProperty || change.Property == MaterialWindowInsets.UnconsumedInsetsProperty)
            _layout?.InvalidateMeasure();
        if (change.Property != IsExpandedProperty || _scope is not { } scope || _animation is not { } animation) return;
        _commit ??= scope.ScheduleFrameCommit(() =>
        {
            _commit = null;
            var expanded = IsExpanded;
            if (_committedExpanded == expanded) return;
            _committedExpanded = expanded;
            _ = scope.Launch(async ct =>
            {
                // LaunchedEffect(expanded) cancels the old job before sampling its retained value.
                await animation.StopAsync();
                var target = expanded ? 1f : 0f;
                if (ct.IsCancellationRequested || animation.Value == target) return;
                var interrupted = animation.Value is > 0 and < 1;
                var entering = expanded && !interrupted;
                var spec = new TweenSpec<float>(entering ? EnterDuration : ExitDuration,
                    interrupted ? TimeSpan.Zero : AnimationDelay,
                    entering ? new CubicBezierEasing(.05, .7, .1, 1) : new CubicBezierEasing(0, 1, 0, 1));
                await animation.AnimateToAsync(scope, target, spec, cancellationToken: ct);
            }, "Animate inline search");
        });
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        MaterialWindowInsets.Refresh(this);
        return base.MeasureOverride(availableSize);
    }
}
