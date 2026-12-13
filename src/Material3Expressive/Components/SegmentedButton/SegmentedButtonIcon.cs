using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Rendering;
using MaterialSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

/// <summary>The reusable selection icon from SegmentedButtonDefaults.Icon.</summary>
/// <remarks>Without inactive content, selection enters with fade and scale and exits without an exit animation.
/// With inactive content, the two slots crossfade. The control owns no selection input.</remarks>
public sealed class SegmentedButtonIcon : Decorator
{
    public static readonly StyledProperty<double> IconSizeProperty = AvaloniaProperty.Register<SegmentedButtonIcon, double>(nameof(IconSize));
    public double IconSize { get => GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    internal static readonly StyledProperty<MaterialSpring?> EffectsAnimationProperty = AvaloniaProperty.Register<SegmentedButtonIcon, MaterialSpring?>(nameof(EffectsAnimation));
    internal MaterialSpring? EffectsAnimation { get => GetValue(EffectsAnimationProperty); set => SetValue(EffectsAnimationProperty, value); }
    internal static readonly StyledProperty<MaterialSpring?> SpatialAnimationProperty = AvaloniaProperty.Register<SegmentedButtonIcon, MaterialSpring?>(nameof(SpatialAnimation));
    internal MaterialSpring? SpatialAnimation { get => GetValue(SpatialAnimationProperty); set => SetValue(SpatialAnimationProperty, value); }
    public static readonly StyledProperty<bool> IsActiveProperty = AvaloniaProperty.Register<SegmentedButtonIcon, bool>(nameof(IsActive));
    public static readonly StyledProperty<object?> ActiveContentProperty = AvaloniaProperty.Register<SegmentedButtonIcon, object?>(nameof(ActiveContent));
    public static readonly StyledProperty<object?> InactiveContentProperty = AvaloniaProperty.Register<SegmentedButtonIcon, object?>(nameof(InactiveContent));
    public static readonly StyledProperty<IDataTemplate?> ActiveContentTemplateProperty = AvaloniaProperty.Register<SegmentedButtonIcon, IDataTemplate?>(nameof(ActiveContentTemplate));
    public static readonly StyledProperty<IDataTemplate?> InactiveContentTemplateProperty = AvaloniaProperty.Register<SegmentedButtonIcon, IDataTemplate?>(nameof(InactiveContentTemplate));
    public static readonly StyledProperty<IBrush?> ForegroundProperty = Avalonia.Controls.Documents.TextElement.ForegroundProperty.AddOwner<SegmentedButtonIcon>();
    public bool IsActive { get => GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    /// <summary>Null, without a template, uses the default vector checkmark.</summary>
    public object? ActiveContent { get => GetValue(ActiveContentProperty); set => SetValue(ActiveContentProperty, value); }
    public object? InactiveContent { get => GetValue(InactiveContentProperty); set => SetValue(InactiveContentProperty, value); }
    public IDataTemplate? ActiveContentTemplate { get => GetValue(ActiveContentTemplateProperty); set => SetValue(ActiveContentTemplateProperty, value); }
    public IDataTemplate? InactiveContentTemplate { get => GetValue(InactiveContentTemplateProperty); set => SetValue(InactiveContentTemplateProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconSizeProperty || change.Property == EffectsAnimationProperty || change.Property == SpatialAnimationProperty
            || change.Property == IsActiveProperty || change.Property == ActiveContentProperty || change.Property == InactiveContentProperty
            || change.Property == ActiveContentTemplateProperty || change.Property == InactiveContentTemplateProperty
            || change.Property == FlowDirectionProperty || change.Property == IsVisibleProperty)
            Update();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Update();
    }

    // Stable state objects prevent AnimatedContent from rebuilding an equal bool slot
    // and trying to reparent a caller-owned icon during an interrupted crossfade.
    private static readonly object ActiveState = true, InactiveState = false;
    private MaterialSpring _effects, _spatial;
    private readonly Control?[] _icons = new Control?[2];
    private Checkmark? _checkmark;
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Stop(); base.OnDetachedFromVisualTree(e);
    }
    internal void Stop()
    {
        // Close the owned presentation before the animation scope is detached.
        if (Child is AnimatedVisibility or Crossfade) Child.IsVisible = false;
        // A retired Crossfade slot can be absent from the visual tree while its nested
        // presenter still owns caller content. Release our own presenters explicitly.
        foreach (var presenter in _icons.OfType<ContentPresenter>())
        { presenter.Content = null; presenter.ContentTemplate = null; presenter.UpdateChild(); }
        Child = null;
        Array.Clear(_icons);
        _checkmark = null;
    }
    private void Update()
    {
        if (!IsVisible) { Stop(); return; }
        if (!this.IsAttachedToVisualTree()) return;
        // Missing theme input defers the current target until property bindings arrive.
        if (EffectsAnimation is not { } effects || SpatialAnimation is not { } spatial) return;
        var crossfade = InactiveContent is not null || InactiveContentTemplate is not null;
        var active = IsActive;
        var target = active ? ActiveState : InactiveState;
        if (Child is null || (Child is Crossfade) != crossfade)
        {
            Stop();
            _effects = effects;
            _spatial = spatial;
            if (crossfade)
                Child = new Crossfade
                {
                    ClipToBounds = false,
                    TargetCommitPhase = AnimationCommitPhase.AfterFrame,
                    Content = target,
                    Spec = effects.ToAnimationSpec(useFloatPrecision: true),
                    ContentTemplate = new FuncDataTemplate<bool>((selected, _) => Icon(selected)),
                };
            else
                Child = new AnimatedVisibility
                {
                    ClipToBounds = false,
                    // Compose scaleIn's (0, 1) origin is physical. Keep this animation
                    // host unmirrored; each content presenter still receives the caller's RTL.
                    FlowDirection = FlowDirection.LeftToRight,
                    TargetCommitPhase = AnimationCommitPhase.AfterFrame,
                    Visible = active,
                    Content = Icon(true),
                    Exit = ExitTransition.None,
                    Enter = Enter(),
                };
            return;
        }

        if (_checkmark is { } checkmark) checkmark.Size = IconSize;
        for (var i = 0; i < _icons.Length; i++)
            if (_icons[i] is ContentPresenter presenter) UpdateIconContent(presenter, i == 1);

        if (Child is Crossfade fade)
        {
            if (_effects != effects) fade.Spec = effects.ToAnimationSpec(useFloatPrecision: true);
            fade.Content = target;
        }
        else if (Child is AnimatedVisibility visibility)
        {
            if (_effects != effects || _spatial != spatial) visibility.Enter = Enter();
            visibility.Visible = active;
        }
        _effects = effects;
        _spatial = spatial;

        EnterTransition Enter() => new FadeIn { Spec = effects.ToAnimationSpec(useFloatPrecision: true) }
            + new ScaleIn
            {
                InitialScale = 0, TransformOrigin = new RelativePoint(0, 1, RelativeUnit.Relative),
                Spec = spatial.ToAnimationSpec(useFloatPrecision: true),
            };
    }

    private Control Icon(bool active)
    {
        var index = active ? 1 : 0;
        if (_icons[index] is { } existing) return existing;
        var presenter = new ContentPresenter();
        UpdateIconContent(presenter, active);
        return _icons[index] = presenter;
    }
    private void UpdateIconContent(ContentPresenter presenter, bool active)
    {
        presenter.FlowDirection = FlowDirection;
        presenter.ContentTemplate = active ? ActiveContentTemplate : InactiveContentTemplate;
        // Updating content does not recreate the remembered visibility/crossfade transition.
        presenter.Content = active && ActiveContent is null && ActiveContentTemplate is null
            ? _checkmark ??= new Checkmark(IconSize)
            : active ? ActiveContent : InactiveContent;
        MaterialSymbol.SetDefaultSize(presenter, IconSize);
    }
    private sealed class Checkmark(double size) : Control
    {
        public double Size { get => size; set { if (size != value) { size = value; InvalidateMeasure(); } } }
        protected override bool BypassFlowDirectionPolicies => true;
        private static readonly Geometry Path = Geometry.Parse("M9,16.17 L4.83,12 l-1.42,1.41 L9,19 L21,7 l-1.41,-1.41 Z");
        static Checkmark() => AffectsRender<Checkmark>(Avalonia.Controls.Documents.TextElement.ForegroundProperty);
        // Modifier.size is constrained by the parent's maximum. Explicit Avalonia Height
        // would instead arrange an overflowing 18dp visual inside the 16dp slot.
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(size, availableSize.Width), Math.Min(size, availableSize.Height));
        public override void Render(DrawingContext context)
        {
            var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
            using var transform = context.PushTransform(Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation((Bounds.Width - 24 * scale) / 2, (Bounds.Height - 24 * scale) / 2));
            context.DrawGeometry(Avalonia.Controls.Documents.TextElement.GetForeground(this), null, Path);
        }
    }
}
