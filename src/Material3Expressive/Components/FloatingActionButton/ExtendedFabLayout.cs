using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

// FloatingActionButton.kt: classic AnimatedVisibility versus expressive updateTransition.
// The icon and label presenters remain ordinary XAML content slots.
internal sealed class ExtendedFabLayout : Panel
{
    public static readonly StyledProperty<double> MinimumSizeProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(MinimumSize));
    public static readonly StyledProperty<double> LeadingSpaceProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(LeadingSpace));
    public static readonly StyledProperty<double> TrailingSpaceProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(TrailingSpace));
    public static readonly StyledProperty<double> IconLabelSpaceProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(IconLabelSpace));
    public double MinimumSize { get => GetValue(MinimumSizeProperty); set => SetValue(MinimumSizeProperty, value); }
    public double LeadingSpace { get => GetValue(LeadingSpaceProperty); set => SetValue(LeadingSpaceProperty, value); }
    public double TrailingSpace { get => GetValue(TrailingSpaceProperty); set => SetValue(TrailingSpaceProperty, value); }
    public double IconLabelSpace { get => GetValue(IconLabelSpaceProperty); set => SetValue(IconLabelSpaceProperty, value); }
    public static readonly StyledProperty<double> MinimumWidthProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(MinimumWidth));
    public double MinimumWidth { get => GetValue(MinimumWidthProperty); set => SetValue(MinimumWidthProperty, value); }
    public static readonly StyledProperty<double> CollapsedMinimumWidthProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(CollapsedMinimumWidth));
    public double CollapsedMinimumWidth { get => GetValue(CollapsedMinimumWidthProperty); set => SetValue(CollapsedMinimumWidthProperty, value); }
    public static readonly StyledProperty<double> IconLeadingSpaceProperty = AvaloniaProperty.Register<ExtendedFabLayout, double>(nameof(IconLeadingSpace));
    public double IconLeadingSpace { get => GetValue(IconLeadingSpaceProperty); set => SetValue(IconLeadingSpaceProperty, value); }
    public static readonly StyledProperty<MotionSpring?> ExpandWidthMotionProperty = AvaloniaProperty.Register<ExtendedFabLayout, MotionSpring?>(nameof(ExpandWidthMotion));
    public MotionSpring? ExpandWidthMotion { get => GetValue(ExpandWidthMotionProperty); set => SetValue(ExpandWidthMotionProperty, value); }
    public static readonly StyledProperty<MotionSpring?> CollapseWidthMotionProperty = AvaloniaProperty.Register<ExtendedFabLayout, MotionSpring?>(nameof(CollapseWidthMotion));
    public MotionSpring? CollapseWidthMotion { get => GetValue(CollapseWidthMotionProperty); set => SetValue(CollapseWidthMotionProperty, value); }
    public static readonly StyledProperty<MotionSpring?> ExpandAlphaMotionProperty = AvaloniaProperty.Register<ExtendedFabLayout, MotionSpring?>(nameof(ExpandAlphaMotion));
    public MotionSpring? ExpandAlphaMotion { get => GetValue(ExpandAlphaMotionProperty); set => SetValue(ExpandAlphaMotionProperty, value); }
    public static readonly StyledProperty<MotionSpring?> CollapseAlphaMotionProperty = AvaloniaProperty.Register<ExtendedFabLayout, MotionSpring?>(nameof(CollapseAlphaMotion));
    public MotionSpring? CollapseAlphaMotion { get => GetValue(CollapseAlphaMotionProperty); set => SetValue(CollapseAlphaMotionProperty, value); }
    private ExtendedFloatingActionButton? _owner;
    private AnimationChildScope? _attachScope;
    private Animatable<float>? _width, _alpha;
    private Animatable<float>? _classicWidth;
    private Task? _classicWidthTask, _classicAlphaTask;
    private int _classicTransitionId;
    private bool _classicTransitionActive, _classicSegmentExpanded, _classicReturningToVisible, _classicWidthChanging;
    private int _labelExtentPx;
    private bool _fullyCollapsed;
    private bool _classicCurrentExpanded;
    private bool _pending, _needsTransition;
    private double _iconWidth, _labelWidth, _rowWidth, _rowHeight, _measuredRowWidth;
    internal float WidthProgress => _width?.Value ?? (_owner?.Expanded != false ? 1 : 0);
    internal float LabelAlpha => _alpha?.Value ?? (_owner?.Expanded != false ? 1 : 0);
    static ExtendedFabLayout() => AffectsMeasure<ExtendedFabLayout>(MinimumSizeProperty, LeadingSpaceProperty, TrailingSpaceProperty, IconLabelSpaceProperty, MinimumWidthProperty, CollapsedMinimumWidthProperty, IconLeadingSpaceProperty);
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = this.FindAncestorOfType<ExtendedFloatingActionButton>()!;
        var scope = _attachScope = AnimationScope.CreateAttachment(this, "Extended FAB");
        var initial = _owner.Expanded ? 1f : 0f;
        _fullyCollapsed = initial == 0;
        _classicCurrentExpanded = _owner.Expanded;
        _width = new Animatable<float>(new FloatConverter(), initial, VisibilityThresholds.Float);
        _alpha = new Animatable<float>(new FloatConverter(), initial, VisibilityThresholds.Float);
        scope.SubscribeValue(_width, _ => InvalidateMeasure());
        scope.SubscribeValue(_alpha, _ => { InvalidateMeasure(); InvalidateVisual(); });
        _owner.PropertyChanged += OwnerChanged;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is not null) _owner.PropertyChanged -= OwnerChanged;
        ++_classicTransitionId;
        _classicTransitionActive = false;
        _attachScope?.Dispose(); _attachScope = null;
        _width = _alpha = _classicWidth = null; _pending = _needsTransition = false;
        _classicWidthTask = _classicAlphaTask = null;
        base.OnDetachedFromVisualTree(e);
    }
    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ExtendedFloatingActionButton.ExpandedProperty)
        {
            _fullyCollapsed = false;
            _needsTransition = true;
            InvalidateMeasure();
            QueueTransition();
        }
        else if (e.Property == FloatingActionButton.IconProperty || e.Property == FloatingActionButton.IconTemplateProperty || e.Property == FloatingActionButton.SizeProperty)
            InvalidateMeasure();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ExpandWidthMotionProperty || change.Property == CollapseWidthMotionProperty ||
            change.Property == ExpandAlphaMotionProperty || change.Property == CollapseAlphaMotionProperty)
        {
            QueueTransition();
            if (_classicTransitionActive && _owner?.Expanded == true) InvalidateMeasure();
        }
    }
    private void QueueTransition()
    {
        if (!_needsTransition || _pending || !this.IsAttachedToVisualTree() || _owner is null
            || _attachScope is not { } scope || scope.Lifetime.IsCancellationRequested
            || !FabMotion.IsReady(_owner.Expanded ? ExpandWidthMotion : CollapseWidthMotion) ||
            !FabMotion.IsReady(_owner.Expanded ? ExpandAlphaMotion : CollapseAlphaMotion)) return;
        _pending = true;
        _ = scope.Launch(async ct =>
        {
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            _pending = false;
            if (_width is null || _alpha is null) return;
            var expanded = _owner!.Expanded;
            var classic = _owner.Size == FloatingActionButtonSize.Default;
            if (!FabMotion.TrySpring(expanded ? ExpandWidthMotion : CollapseWidthMotion, out var widthSpec,
                    classic && _classicWidth is not null ? 1 : 0.01f) ||
                !FabMotion.TrySpring(expanded ? ExpandAlphaMotion : CollapseAlphaMotion, out var alphaSpec)) return;
            // AnimatedVisibility's Visible -> Visible interrupted segment falls back
            // to DefaultSizeAnimationSpec/DefaultAlphaSpring, not its enter spec.
            var returningToVisible = classic && expanded && _classicCurrentExpanded && _classicWidth?.IsRunning == true;
            _needsTransition = false;
            if (classic && _classicWidth is not null)
            {
                var transitionId = ++_classicTransitionId;
                _classicTransitionActive = true;
                _classicSegmentExpanded = expanded;
                _classicReturningToVisible = returningToVisible;
                var widthAnimation = StartClassicWidth(scope, expanded ? _labelExtentPx : 0,
                    returningToVisible ? new SpringSpec<float>(stiffness: 400, visibilityThreshold: 1) : widthSpec, ct);
                var alphaAnimation = _classicAlphaTask = _alpha!.AnimateToAsync(scope, expanded ? 1 : 0,
                    returningToVisible ? new SpringSpec<float>(stiffness: 400, visibilityThreshold: 0.01f) : alphaSpec, cancellationToken: ct);
                try { await Task.WhenAll(widthAnimation, alphaAnimation); }
                finally { CompleteClassicTransition(transitionId); }
            }
            else
            {
                // This segment no longer belongs to the classic width channel. Retire
                // its completion bookkeeping before the shared alpha task is replaced.
                ++_classicTransitionId;
                _classicTransitionActive = false;
                _classicWidthTask = _classicAlphaTask = null;
                await Task.WhenAll(_width!.AnimateToAsync(scope, expanded ? 1 : 0, widthSpec, cancellationToken: ct),
                    _alpha!.AnimateToAsync(scope, expanded ? 1 : 0, alphaSpec, cancellationToken: ct));
                if (_width is null) return;
                _classicCurrentExpanded = expanded;
                _fullyCollapsed = !_owner.Expanded && (classic ? _classicWidth?.Value == 0 : _width!.Value == 0);
                InvalidateMeasure();
            }
        }, "Extended FAB transition");
    }
    private Task StartClassicWidth(FrameScope scope, float target, SpringSpec<float> spec, CancellationToken cancellationToken)
    {
        // MutatorMutex may complete the interrupted task inline. Do not let its
        // completion settle this segment before the replacement task is installed.
        _classicWidthChanging = true;
        try { return _classicWidthTask = _classicWidth!.AnimateToAsync(scope, target, spec, cancellationToken: cancellationToken); }
        finally { _classicWidthChanging = false; }
    }
    private void CompleteClassicTransition(int transitionId)
    {
        if (!_classicTransitionActive || transitionId != _classicTransitionId || _classicWidthChanging ||
            !this.IsAttachedToVisualTree() || _classicWidthTask?.IsCompletedSuccessfully != true ||
            _classicAlphaTask?.IsCompletedSuccessfully != true) return;
        // A changed full size can still be waiting for a valid width specification.
        if (_classicSegmentExpanded && _owner is { Expanded: true, Size: FloatingActionButtonSize.Default, HasIcon: true } &&
            _classicWidth!.TargetValue != _labelExtentPx) return;
        _classicTransitionActive = false;
        _classicCurrentExpanded = _classicSegmentExpanded;
        _fullyCollapsed = _owner?.Expanded == false && _classicWidth!.Value == 0;
        _classicWidthTask = _classicAlphaTask = null;
        InvalidateMeasure();
    }
    internal static void MeasureSlot(Control? slot, Size available)
    {
        if (slot is ContentPresenter presenter)
        {
            presenter.ApplyTemplate();
            ChildConstraints.Apply(presenter.Child, available, padding: presenter.Padding);
        }
        slot?.Measure(available);
    }

    protected override Size MeasureOverride(Size available)
    {
        if (Children.Count < 2) return default;
        var icon = Children[0]; var label = Children[1];
        var hasIcon = _owner?.HasIcon == true;
        icon.IsVisible = hasIcon;
        label.IsVisible = !hasIcon || !_fullyCollapsed;
        var classic = _owner?.Size == FloatingActionButtonSize.Default;
        var expanded = _owner?.Expanded != false;
        var start = classic && hasIcon ? (expanded ? IconLeadingSpace : 0) : LeadingSpace;
        var end = classic && hasIcon ? (expanded ? TrailingSpace : 0) : TrailingSpace;
        if (label is FabLabelClip clip)
        {
            clip.Gap = hasIcon ? IconLabelSpace : 0;
            clip.ClipToBounds = classic && hasIcon && _classicTransitionActive;
        }

        // The expressive layout lerps to maxIntrinsicWidth before measuring the
        // row under real constraints. The two widths differ during interruption
        // and when a parent is narrower than the expanded content.
        var expandedWidth = 0d;
        if (hasIcon && !classic)
        {
            var intrinsic = new Size(double.PositiveInfinity, available.Height);
            MeasureSlot(icon, intrinsic);
            label.Measure(intrinsic);
            expandedWidth = Math.Max(MinimumSize, start + end + icon.DesiredSize.Width + label.DesiredSize.Width);
        }
        MeasureSlot(icon, new Size(Math.Max(0, available.Width - start - end), available.Height));
        _iconWidth = hasIcon ? icon.DesiredSize.Width : 0;
        label.Measure(new Size(Math.Max(0, available.Width - start - end - _iconWidth), available.Height));
        _labelWidth = label.DesiredSize.Width;
        _rowHeight = Math.Max(MinimumSize, Math.Max(icon.DesiredSize.Height, label.DesiredSize.Height));
        var scale = LayoutHelper.GetLayoutScale(this);
        var labelExtent = _labelWidth;
        _labelExtentPx = MathUtils.DipToPx(labelExtent, scale);
        if (classic && hasIcon && this.IsAttachedToVisualTree() && _attachScope is { } scope)
        {
            if (_classicWidth is null)
            {
                _classicWidth = new Animatable<float>(new ClassicWidthConverter(), expanded ? (float)_labelExtentPx : 0, 1);
                scope.SubscribeValue(_classicWidth, _ => InvalidateMeasure());
            }
            else if (_classicTransitionActive && _classicSegmentExpanded && expanded && !_needsTransition && !_pending &&
                     _classicWidth.TargetValue != _labelExtentPx && FabMotion.TrySpring(ExpandWidthMotion, out var widthSpec, 1))
            {
                // DeferredAnimation's full-size target is recomputed in measure. Retarget
                // only width, preserving its rounded current value and vector velocity;
                // alpha continues the existing segment without a restart.
                var transitionId = _classicTransitionId;
                var widthAnimation = StartClassicWidth(scope, _labelExtentPx,
                    _classicReturningToVisible ? new SpringSpec<float>(stiffness: 400, visibilityThreshold: 1) : widthSpec,
                    scope.Lifetime);
                _ = scope.Launch(async _ =>
                {
                    try { await widthAnimation; }
                    finally { CompleteClassicTransition(transitionId); }
                }, "Extended FAB measured width");
            }
            else if (!_classicTransitionActive && expanded && _classicCurrentExpanded && !_needsTransition && !_pending &&
                     !_classicWidth.IsRunning && _alpha?.IsRunning != true && _classicWidth.Value != _labelExtentPx)
            {
                // EnterExitTransition drops its size animation once Visible is settled:
                // normal measurement uses the current full size. Synchronize the stored
                // integer extent too, so the next collapse starts at the displayed width.
                _ = _classicWidth.SnapToAsync(_labelExtentPx);
            }
        }
        if (!hasIcon)
            _rowWidth = Math.Max(MinimumWidth, start + end + _labelWidth);
        else if (classic)
            _rowWidth = Math.Max(expanded ? MinimumWidth : CollapsedMinimumWidth, start + end + _iconWidth + MathUtils.PxToDip(MathUtils.RoundToInt(Math.Max(0, _classicWidth?.Value ?? 0)), scale));
        else
        {
            _measuredRowWidth = Math.Min(available.Width, Math.Max(MinimumSize, start + end + _iconWidth + labelExtent));
            _rowWidth = MathUtils.PxToDip(MathUtils.LerpRoundToInt(MathUtils.DipToPx(MinimumSize, scale), MathUtils.DipToPx(expandedWidth, scale), WidthProgress), scale);
        }
        return new Size(Math.Min(_rowWidth, available.Width), Math.Min(_rowHeight, available.Height));
    }
    protected override Size ArrangeOverride(Size final)
    {
        if (Children.Count < 2) return final;
        var hasIcon = _owner?.HasIcon == true;
        var classic = _owner?.Size == FloatingActionButtonSize.Default;
        var expanded = _owner?.Expanded != false;
        var labelWidth = classic && hasIcon ? MathUtils.PxToDip(MathUtils.RoundToInt(Math.Max(0, _classicWidth?.Value ?? 0)), LayoutHelper.GetLayoutScale(this)) : _labelWidth;
        var x = classic && hasIcon ? (expanded ? IconLeadingSpace : (final.Width - _iconWidth - labelWidth) / 2) : LeadingSpace;
        if (!hasIcon) x = (final.Width - _labelWidth) / 2;
        var density = LayoutHelper.GetLayoutScale(this);
        x = MathUtils.RoundToInt(x * density) / density;
        if (hasIcon && !classic)
        {
            // LayoutModifierNode places the measured row with absolute place(0,0).
            // Compose centers a size outside the constraints by integer division.
            var offset = (MathUtils.DipToPx(final.Width, density) - MathUtils.DipToPx(_rowWidth, density)) / 2 / density;
            x += this.HasMirroredCoordinates() ? final.Width - _measuredRowWidth - offset : offset;
        }
        Children[0].Arrange(new Rect(x, MathUtils.CenterOffset(final.Height, Children[0].DesiredSize.Height, density),
            _iconWidth, Children[0].DesiredSize.Height));
        var labelX = hasIcon ? x + _iconWidth : x;
        Children[1].Opacity = hasIcon ? Math.Clamp(LabelAlpha, 0, 1) : 1;
        Children[1].Arrange(new Rect(labelX, MathUtils.CenterOffset(final.Height, Children[1].DesiredSize.Height, density),
            labelWidth, Children[1].DesiredSize.Height));
        return final;
    }

    // IntSize.VectorConverter rounds the visible width and uses that rounded value
    // as the initial value of an interrupted Transition; velocity stays in vector space.
    private sealed class ClassicWidthConverter : ITwoWayConverter<float>
    {
        public int Dimension => 1;
        public void To(float value, Span<double> destination) => destination[0] = value;
        public float From(ReadOnlySpan<double> vector) => Math.Max(0, MathUtils.RoundToInt((float)vector[0]));
    }
}

// AnimatedVisibility clips its complete spacer + label row to the animated width.
internal sealed class FabLabelClip : Decorator
{
    private double _gap;
    internal double Gap
    {
        get => _gap;
        set
        {
            if (_gap.Equals(value)) return;
            _gap = value;
            InvalidateMeasure();
        }
    }
    private double _contentWidth;
    private double _measuredGap;
    protected override Size MeasureOverride(Size available)
    {
        _measuredGap = Math.Min(available.Width, Gap);
        ExtendedFabLayout.MeasureSlot(Child, new Size(available.Width - _measuredGap, available.Height));
        var size = Child?.DesiredSize ?? default; _contentWidth = size.Width;
        return new Size(size.Width + _measuredGap, size.Height);
    }
    protected override Size ArrangeOverride(Size final)
    {
        // EnterExitTransition aligns the full row with LayoutDirection.Ltr even
        // for RTL. The spacer itself still belongs on the row's logical start.
        var x = this.HasMirroredCoordinates() ? final.Width - _contentWidth : _measuredGap;
        Child?.Arrange(new Rect(x, 0, _contentWidth, final.Height));
        return final;
    }
}
