using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Animates the size reported by this control when its content's measured size changes.
/// The child is measured at its natural (target) size while the animated size is reported to
/// the parent, allowing surrounding layout to move continuously.
/// </summary>
/// <remarks>
/// Ordinary Avalonia layout is the default. Explicitly placing this control in an experimental
/// LookaheadRoot opts into cooperative target measurement and its documented tree restrictions.
/// Padding and borders in the template are part of the animated content size. Margin is outside.
/// </remarks>
public class AnimatedContentSize : ContentControl, ILookaheadLayoutNode, ILookaheadPlacementHost, IAnimationScopeHost
{
    public static readonly StyledProperty<IFiniteAnimationSpec<Size>> AnimationSpecProperty =
        AvaloniaProperty.Register<AnimatedContentSize, IFiniteAnimationSpec<Size>>(
            nameof(AnimationSpec), new SpringSpec<Size>(stiffness: Spring.StiffnessMediumLow,
                visibilityThreshold: VisibilityThresholds.Size), validate: value => value is not null);

    public static readonly StyledProperty<VisibilityAlignment> ContentAlignmentProperty =
        AvaloniaProperty.Register<AnimatedContentSize, VisibilityAlignment>(
            nameof(ContentAlignment), VisibilityAlignment.TopStart);

    public IFiniteAnimationSpec<Size> AnimationSpec
    {
        get => GetValue(AnimationSpecProperty);
        set => SetValue(AnimationSpecProperty, value);
    }

    public VisibilityAlignment ContentAlignment
    {
        get => GetValue(ContentAlignmentProperty);
        set => SetValue(ContentAlignmentProperty, value);
    }

    public event EventHandler<AnimatedContentSizeChangedEventArgs>? AnimationCompleted;

    private Animatable<Size>? _animatable;
    private ObservedFrameScope? _runScope;
    private readonly ScopeResumeBinding _scopeBinding;
    private Size? _value;
    private Size? _requestedTarget;
    private Size? _failedTarget;
    private long _generation;
    private bool _runPending;
    private bool _attached;
    private static readonly IControlTemplate DefaultTemplate;

    public AnimatedContentSize()
    {
        // The scope ending for good (detached at the drain, environment ending) releases the run.
        _scopeBinding = new ScopeResumeBinding(this, () => _attached, () =>
        {
            ReleaseAnimator();
            _runScope = null;
        }, binding => binding.Preserve(_animatable));
    }

    static AnimatedContentSize()
    {
        ClipToBoundsProperty.OverrideDefaultValue<AnimatedContentSize>(true);
        AffectsArrange<AnimatedContentSize>(ContentAlignmentProperty, FlowDirectionProperty);
        HorizontalContentAlignmentProperty.OverrideDefaultValue<AnimatedContentSize>(HorizontalAlignment.Stretch);
        VerticalContentAlignmentProperty.OverrideDefaultValue<AnimatedContentSize>(VerticalAlignment.Stretch);
        DefaultTemplate = new FuncControlTemplate<AnimatedContentSize>((host, names) =>
            {
                var presenter = new ApproachContentPresenter { Name = "PART_ContentPresenter" };
                presenter[~ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty);
                presenter[~ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty);
                presenter[~ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(HorizontalContentAlignmentProperty);
                presenter[~ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(VerticalContentAlignmentProperty);
                presenter[~ContentPresenter.BackgroundProperty] = new TemplateBinding(BackgroundProperty);
                presenter[~ContentPresenter.BackgroundSizingProperty] = new TemplateBinding(BackgroundSizingProperty);
                presenter[~ContentPresenter.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty);
                presenter[~ContentPresenter.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty);
                presenter[~ContentPresenter.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty);
                presenter[~ContentPresenter.PaddingProperty] = new TemplateBinding(PaddingProperty);
                names.Register(presenter.Name, presenter);
                return presenter;
            });
        TemplateProperty.OverrideDefaultValue<AnimatedContentSize>(DefaultTemplate);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AnimationSpecProperty && _failedTarget is not null)
        {
            _failedTarget = null;
            InvalidateMeasure();
        }
    }

    // D17: a rebuild while attached keeps the animatable (value and velocity where the cancelled
    // run stopped) and the requested target; re-run toward it in the replacement scope. The drain
    // runs before the frame's waiter snapshot, so the run's first sample is this frame.
    void IAnimationScopeHost.OnScopeChanged(AnimationScopeChangedEventArgs e)
    {
        // Intentional: the old run scope is dead in every branch.
        _runScope = null;
        _scopeBinding.Handle(e,
            onResume: motion =>
            {
                if (_animatable is not { } animatable || _requestedTarget is not { } target) return false;
                _runScope = ObservedFrameScope.Faulting(motion);
                StartAnimation(animatable.Value, target);
                return true;
            },
            onLost: ReleaseAnimator,
            invalidate: _ => InvalidateMeasure());
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        _failedTarget = null;
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // No release here (D17): see ScopeResumeBinding.Bind. A control that stays detached is
        // released when its scope ends at the drain; one re-attached elsewhere resumes.
        _attached = false;
        ConstrainedMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureCore(Size availableSize)
        => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
        {
            Bounds = bounds;
        }
        else
        {
            base.ArrangeCore(finalRect);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
        => MeasureCurrent(availableSize, null);

    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
        => MeasureCurrent(constraints.MaxSize, constraints);

    private Size MeasureCurrent(Size availableSize, LayoutConstraints? constraints)
    {
        // Match upstream: use target constraints when provided by a lookahead scope,
        // otherwise animate the ordinary measured size. Nested animation samples never
        // replace a scoped target size.
        var lookahead = LookaheadRoot.TargetForCurrentPass(this);
        var measured = base.MeasureOverride(lookahead?.Constraints.MaxSize ?? availableSize);
        // Avalonia Measure(Size) has no minimum-constraint pair to pass to the child.
        // Normalize the container endpoint to its own Min/Max/fixed dimensions instead of
        // starting an animation from an unobservable size below its minimum.
        var target = lookahead?.MeasuredSize ?? constraints?.Constrain(measured)
            ?? LayoutHelper.ApplyLayoutConstraints(this, measured);
        // Off-tree probes must not become the initial visible animation state. A previously
        // attached instance keeps its last sample for recovery when it reattaches.
        if (!_attached) return Constrain(target, availableSize);
        if (_value is null)
        {
            _value = target;
            return Constrain(target, availableSize);
        }
        if (_runScope?.Faulted == true || _failedTarget == target)
        {
            _value = target; // Render usable content after a failure; never retry every layout.
            return Constrain(target, availableSize);
        }
        var animated = _animatable?.Value ?? _value.Value;
        // Upstream also resumes an interrupted run whose target has not changed. A pending
        // async drive may briefly not be running while its predecessor releases the mutex.
        if ((_animatable is not null && target != _requestedTarget) ||
            (!_runPending && _animatable?.IsRunning != true && animated != target))
            StartAnimation(animated, target);
        // A synchronous provider/spec may complete or fail inside StartAnimation. Its callback
        // can ResetAnimation and clear _value before this measure returns.
        animated = _animatable?.Value ?? _value ?? target;
        return Constrain(animated, availableSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Arrange the entire template root, including any decoration or nested presenter.
        // No cached template part: replacing/removing a template must not arrange the old tree.
        foreach (var child in this.GetVisualChildren().OfType<Control>())
        {
            var childSize = child.DesiredSize;
            var offset = ContentAlignment.Align(childSize, finalSize, FlowDirection);
            LookaheadPlacement.ArrangeChild(this, child, new Rect(offset, childSize));
        }
        return finalSize;
    }

    private void StartAnimation(Size from, Size to)
    {
        if (!_attached) return;
        if (AnimationScope.IsEnvironmentEnding(this)) { _value = to; return; }
        EnsureScope();
        if (_runScope is null) { _value = to; return; }
        _failedTarget = null;
        _animatable ??= new Animatable<Size>(new SizeConverter(), from,
            VisibilityThresholds.Size, "AnimatedContentSize");
        _animatable.PropertyChanged -= OnAnimationChanged;
        _animatable.PropertyChanged += OnAnimationChanged;
        var generation = ++_generation;
        _requestedTarget = to;
        _runPending = true;
        var motion = AnimationScope.Get(this);
        var scope = _runScope;
        _ = motion.Launch(ct => AnimateAsync(scope, _animatable, to, AnimationSpec, generation, ct), "Content size");
    }

    private async Task AnimateAsync(FrameScope scope, Animatable<Size> animatable, Size target,
        IFiniteAnimationSpec<Size> spec, long generation, CancellationToken cancellationToken)
    {
        var initial = animatable.Value;
        AnimationResult<Size> result;
        try
        {
            result = await animatable.AnimateToAsync(scope, target, spec, cancellationToken: cancellationToken);
        }
        catch (Exception error)
        {
            // Cancelled because its scope ended (a rebuild resumes it; a release resets it): not a failure.
            if (!IsCurrent() || scope.Lifetime.IsCancellationRequested) throw;
            // Our detach/reset/retarget cancellations have already changed the generation.
            // A current-run cancellation is a failure too (a spec can throw OCE), not a reason
            // to restart indefinitely on each layout pass.
            ReleaseAnimator();
            _value = target;
            _failedTarget = target;
            InvalidateMeasure();
            AnimationScope.ReportError(this, error);
            throw;
        }
        if (!IsCurrent()) return;
        _runPending = false;
        _value = animatable.Value;
        InvalidateMeasure();
        if (result.EndReason == AnimationEndReason.Finished)
        {
            // Publish after all run state has settled, allowing handlers to change content,
            // reset the control or detach it synchronously.
            try { AnimationCompleted?.Invoke(this, new AnimatedContentSizeChangedEventArgs(initial, result.EndState.Value)); }
            catch (Exception error) { AnimationScope.ReportError(this, error); }
        }

        bool IsCurrent() => _attached && generation == _generation && ReferenceEquals(_animatable, animatable);
    }

    private void OnAnimationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Animatable<Size>.Value) or nameof(Animatable<Size>.IsRunning))
        {
            if (_animatable is { } animation &&
                (!double.IsFinite(animation.Value.Width) || !double.IsFinite(animation.Value.Height)))
                throw new InvalidOperationException("AnimatedContentSize animation produced a non-finite size.");
            _value = _animatable?.Value ?? _value;
            InvalidateMeasure();
            InvalidateArrange();
        }
    }

    private void EnsureScope()
    {
        if (_runScope is not null) return;
        if (TopLevel.GetTopLevel(this) is null) return;
        var motion = AnimationScope.Get(this);
        _scopeBinding.Reset();
        _scopeBinding.Bind(motion);
        _runScope = ObservedFrameScope.Faulting(motion);
    }

    /// <summary>
    /// Cancels motion and forgets the previous size, for example when recycling this instance
    /// for another item. The next measure initializes directly to its target without completion.
    /// Ordinary detach/reattach preserves the current size instead. Also permits retry after errors.
    /// </summary>
    public void ResetAnimation()
    {
        VerifyAccess();
        ReleaseAnimator();
        _value = null;
        _runScope = null;
        _failedTarget = null;
        InvalidateMeasure();
    }

    private void ReleaseAnimator()
    {
        ++_generation;
        _runPending = false;
        _requestedTarget = null;
        if (_animatable is not { } animatable) return;
        _value = animatable.Value;
        _animatable = null;
        animatable.PropertyChanged -= OnAnimationChanged;
        animatable.Stop();
    }

    private static Size Constrain(Size size, Size available)
        => new(Math.Min(Math.Max(0, size.Width), available.Width),
            Math.Min(Math.Max(0, size.Height), available.Height));

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren
        => Content is Control child ? new[] { child } : Array.Empty<Control>();
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => [ContentAlignmentProperty];

    // ContentPresenter rounds border and padding separately, before adding the two.
    private static Thickness Insets(Control owner, Thickness padding, Thickness border)
    {
        if (!owner.UseLayoutRounding) return padding + border;
        var scale = LayoutHelper.GetLayoutScale(owner);
        return LayoutHelper.RoundLayoutThickness(padding, scale) + LayoutHelper.RoundLayoutThickness(border, scale);
    }

    // ArrangeOverride always gives this presenter its entire desired size. Content alignment
    // therefore has no spare space to distribute inside it, even during an outer size animation.
    private sealed class ApproachContentPresenter : ContentPresenter, ILookaheadPlacementHost
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            if (TemplatedParent is AnimatedContentSize host && LookaheadRoot.TargetForCurrentPass(host) is not null &&
                Child is { } child)
            {
                var insets = Insets(this, Padding, BorderThickness);
                var inner = LayoutConstraints.AtMost(availableSize.Deflate(insets));
                return ConstrainedMeasure.MeasureChild(child, inner).Inflate(insets);
            }
            return base.MeasureOverride(availableSize);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (TemplatedParent is AnimatedContentSize host && LookaheadRoot.TargetForCurrentPass(host) is not null)
            {
                if (Child is { } child)
                    LookaheadPlacement.ArrangeChild(this, child, new Rect(finalSize).Deflate(Insets(this, Padding, BorderThickness)));
                return finalSize;
            }
            return base.ArrangeOverride(finalSize);
        }
    }

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
    {
        if (!ReferenceEquals(Template, DefaultTemplate) || ContentTemplate is not null || Content is not null and not Control)
            throw new NotSupportedException("AnimatedContentSize lookahead requires the default template, direct Control content, " +
                "and no ContentTemplate. Use a LookaheadBoundary for native content.");

        var insets = Insets(this, Padding, BorderThickness);
        // The minimum belongs to the host. Its presenter keeps its natural destination
        // size even when alignment leaves spare space in the animated outer box.
        var content = Content is Control child ? builder.MeasureChild(child, constraints.Loosen().Deflate(insets)) : default;
        var natural = content.Inflate(insets).Constrain(constraints.MaxSize);
        var presenter = UseLayoutRounding
            ? LayoutHelper.RoundLayoutSizeUp(natural, LayoutHelper.GetLayoutScale(this)).Constrain(constraints.MaxSize)
            : natural;
        builder.SetLayoutData(this, presenter);
        return constraints.Constrain(natural);
    }

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
    {
        if (Content is not Control child) return;
        var scale = LayoutHelper.GetLayoutScale(this);
        var size = (Size)builder.GetLayoutData(this)!;
        var offset = ContentAlignment.Align(size, bounds.Size, FlowDirection);
        if (UseLayoutRounding)
        {
            // Native Arrange rounds again when the maximum lies between device pixels.
            size = LayoutHelper.RoundLayoutSizeUp(size, scale);
            offset = LayoutHelper.RoundLayoutPoint(offset, scale);
        }
        var presenter = new Rect(bounds.TopLeft + new Vector(offset.X, offset.Y), size);
        builder.Place(child, presenter.Deflate(Insets(this, Padding, BorderThickness)));
    }
}

public sealed class AnimatedContentSizeChangedEventArgs(Size initialSize, Size targetSize) : EventArgs
{
    public Size InitialSize { get; } = initialSize;
    public Size TargetSize { get; } = targetSize;
}
