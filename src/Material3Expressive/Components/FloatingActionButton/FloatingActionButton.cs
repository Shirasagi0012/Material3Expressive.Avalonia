using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

public enum FloatingActionButtonSize { Default, Small, Medium, Large }

/// <summary>A Material FAB. Content is centered without imposing an icon size.</summary>
public class FloatingActionButton : Button
{
    static FloatingActionButton() =>
        MaterialSurface.ElevationSourceProperty.OverrideDefaultValue<FloatingActionButton>(ElevationProperty);

    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<FloatingActionButton>();
    /// <summary>Optional container outline; null uses CornerRadius. Extended FAB inherits this shape.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<FloatingActionButton, MaterialInteractionSource?>(nameof(InteractionSource));
    public static readonly StyledProperty<object?> IconProperty = AvaloniaProperty.Register<FloatingActionButton, object?>(nameof(Icon));
    public static readonly StyledProperty<IDataTemplate?> IconTemplateProperty = AvaloniaProperty.Register<FloatingActionButton, IDataTemplate?>(nameof(IconTemplate));
    public static readonly StyledProperty<FloatingActionButtonSize> SizeProperty = AvaloniaProperty.Register<FloatingActionButton, FloatingActionButtonSize>(nameof(Size));
    public static readonly StyledProperty<FloatingActionButtonElevation?> ElevationProperty = AvaloniaProperty.Register<FloatingActionButton, FloatingActionButtonElevation?>(nameof(Elevation));
    public static readonly StyledProperty<bool> AnimatedVisibleProperty = AvaloniaProperty.Register<FloatingActionButton, bool>(nameof(AnimatedVisible), true);
    public static readonly StyledProperty<float> HiddenScaleProperty = AvaloniaProperty.Register<FloatingActionButton, float>(nameof(HiddenScale));
    public static readonly StyledProperty<RelativePoint> VisibilityAlignmentProperty = AvaloniaProperty.Register<FloatingActionButton, RelativePoint>(nameof(VisibilityAlignment));
    public static readonly StyledProperty<IFiniteAnimationSpec<float>?> VisibilityScaleSpecProperty = AvaloniaProperty.Register<FloatingActionButton, IFiniteAnimationSpec<float>?>(nameof(VisibilityScaleSpec));
    public static readonly StyledProperty<IFiniteAnimationSpec<float>?> VisibilityAlphaSpecProperty = AvaloniaProperty.Register<FloatingActionButton, IFiniteAnimationSpec<float>?>(nameof(VisibilityAlphaSpec));

    private FabIconContentLayout? _iconContentLayout;
    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionSource? _source;
    private IDisposable? _pendingSourceConnection;

    /// <summary>Gets or sets the feedback stream. External events do not invoke Click.</summary>
    /// <remarks>Null uses a private stream. While attached, a replacement takes effect at frame commit. Events sent to the new stream before the connection are not replayed.</remarks>
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }

    /// <summary>The icon content shown instead of Content when set.</summary>
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    /// <summary>The data template used to create Icon content.</summary>
    public IDataTemplate? IconTemplate { get => GetValue(IconTemplateProperty); set => SetValue(IconTemplateProperty, value); }
    public FloatingActionButtonSize Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public FloatingActionButtonElevation? Elevation { get => GetValue(ElevationProperty); set => SetValue(ElevationProperty, value); }
    public bool AnimatedVisible { get => GetValue(AnimatedVisibleProperty); set => SetValue(AnimatedVisibleProperty, value); }
    public float HiddenScale { get => GetValue(HiddenScaleProperty); set => SetValue(HiddenScaleProperty, value); }
    /// <summary>Logical alignment of the scale pivot; the horizontal coordinate follows RTL.</summary>
    public RelativePoint VisibilityAlignment { get => GetValue(VisibilityAlignmentProperty); set => SetValue(VisibilityAlignmentProperty, value); }
    /// <summary>Null postpones a requested visibility transition until both specifications are available.</summary>
    public IFiniteAnimationSpec<float>? VisibilityScaleSpec { get => GetValue(VisibilityScaleSpecProperty); set => SetValue(VisibilityScaleSpecProperty, value); }
    /// <summary>Null postpones a requested visibility transition until both specifications are available.</summary>
    public IFiniteAnimationSpec<float>? VisibilityAlphaSpec { get => GetValue(VisibilityAlphaSpecProperty); set => SetValue(VisibilityAlphaSpecProperty, value); }
    internal bool HasIcon => Icon is not null || IconTemplate is not null;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ConnectSource();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pendingSourceConnection?.Dispose();
        _pendingSourceConnection = null;
        MaterialInteraction.GetOrCreate(this).ConnectSource(null);
        _source = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void ConnectSource(bool commit = false)
    {
        if (!this.IsAttachedToVisualTree()) return;
        var source = InteractionSource ?? _localSource;
        if (ReferenceEquals(_source, source))
        {
            _pendingSourceConnection?.Dispose();
            _pendingSourceConnection = null;
            return;
        }
        if (_source is not null && !commit)
        {
            // remember(interactionSource), its collector and the indication node change
            // together in composition. Keep the old connection until that commit; events
            // emitted into an as-yet unobserved new source are not replayed.
            _pendingSourceConnection ??= AnimationScope.Get(this).ScheduleFrameCommit(() =>
            {
                _pendingSourceConnection = null;
                ConnectSource(commit: true);
            });
            return;
        }
        var replacing = _source is not null;
        _source = source;
        var controller = MaterialInteraction.GetOrCreate(this);
        controller.ConnectSource(source);
        if (replacing)
        {
            // FAB remembers its elevation animatable by source, unlike ordinary Button.
            controller.ResetSourceIndication();
            controller.NotifyInteractionChanged();
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _iconContentLayout = e.NameScope.Find<FabIconContentLayout>("PART_IconContentLayout");
        _iconContentLayout?.InvalidateMeasure();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InteractionSourceProperty) ConnectSource();
        if (change.Property == IconProperty || change.Property == IconTemplateProperty)
            _iconContentLayout?.InvalidateMeasure();
        if (change.Property == SizeProperty)
        {
            PseudoClasses.Set(":small", Size == FloatingActionButtonSize.Small);
            PseudoClasses.Set(":medium", Size == FloatingActionButtonSize.Medium);
            PseudoClasses.Set(":large", Size == FloatingActionButtonSize.Large);
        }
    }
}

/// <summary>Content-only or icon-and-label Extended FAB, preserving the distinct upstream transitions.</summary>
public class ExtendedFloatingActionButton : FloatingActionButton
{
    public static readonly StyledProperty<bool> ExpandedProperty = AvaloniaProperty.Register<ExtendedFloatingActionButton, bool>(nameof(Expanded), true);
    public bool Expanded { get => GetValue(ExpandedProperty); set => SetValue(ExpandedProperty, value); }
}
