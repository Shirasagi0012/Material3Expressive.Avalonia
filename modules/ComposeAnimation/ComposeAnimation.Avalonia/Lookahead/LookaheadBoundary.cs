using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Metadata;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// An opaque native subtree in an explicit prediction. The child keeps its destination
/// layout by default. Enable <see cref="Reflow"/> to lay it out at each current size
/// when both dimensions are fixed by the target constraints.
/// </summary>
/// <remarks>
/// When registered in a domain it is the target-tree endpoint; otherwise it remains an ordinary
/// single-child control (Padding and ClipToBounds still apply; ContentAlignment is unused).
/// Its private content host cuts off the outer lookahead context while preserving ordinary inherited
/// properties. A nested LookaheadRoot in Child can therefore own an independent domain.
/// </remarks>
public sealed class LookaheadBoundary : Control,
    ILookaheadLayoutNode, ILookaheadPlacementHost, ILookaheadTargetInvalidationSource
{
    public static readonly StyledProperty<Control?> ChildProperty =
        Decorator.ChildProperty.AddOwner<LookaheadBoundary>();
    public static readonly StyledProperty<Thickness> PaddingProperty =
        Decorator.PaddingProperty.AddOwner<LookaheadBoundary>();
    public static readonly StyledProperty<bool> ReflowProperty =
        AvaloniaProperty.Register<LookaheadBoundary, bool>(nameof(Reflow));
    public static readonly StyledProperty<VisibilityAlignment> ContentAlignmentProperty =
        AvaloniaProperty.Register<LookaheadBoundary, VisibilityAlignment>(
            nameof(ContentAlignment), VisibilityAlignment.TopStart);

    [Content]
    public Control? Child
    {
        get => GetValue(ChildProperty);
        set => SetValue(ChildProperty, value);
    }

    public Thickness Padding
    {
        get => GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    /// <summary>
    /// Use a fixed target allocation without measuring the native subtree during prediction.
    /// Actual layout measures and arranges the child at the current size, inside the padding.
    /// Outside an explicit prediction this has no effect.
    /// </summary>
    public bool Reflow
    {
        get => GetValue(ReflowProperty);
        set => SetValue(ReflowProperty, value);
    }

    /// <summary>
    /// Aligns the destination content slot inside the current animated content area.
    /// Ignored when <see cref="Reflow"/> is enabled. Default TopStart.
    /// </summary>
    public VisibilityAlignment ContentAlignment
    {
        get => GetValue(ContentAlignmentProperty);
        set => SetValue(ContentAlignmentProperty, value);
    }

    public event EventHandler? TargetMeasureInvalidated;

    internal long InputRevision { get; private set; }
    private int _nativeMeasureDepth;
    private readonly BoundaryContentHost _contentHost;

    // Use the mode committed by prediction for the whole actual pass, even if a
    // binding changes Reflow during layout and schedules a fresh prediction.
    private static readonly object ReflowAllocation = new();
    internal sealed record TargetRecord(
        long Revision, Control? Child, Size ContentConstraints, Size ChildDesired, Size? ContentSlot);

    static LookaheadBoundary()
    {
        ClipToBoundsProperty.OverrideDefaultValue<LookaheadBoundary>(true);
        AffectsMeasure<LookaheadBoundary>(ChildProperty, PaddingProperty, ReflowProperty);
        AffectsArrange<LookaheadBoundary>(ContentAlignmentProperty, FlowDirectionProperty);
    }

    public LookaheadBoundary()
    {
        _contentHost = new BoundaryContentHost(this);
        ((ISetLogicalParent)_contentHost).SetParent(this);
        LookaheadEnvironment.SetContext(_contentHost, null);
        VisualChildren.Add(_contentHost);
    }

    /// <summary>
    /// Marks destination inputs that ordinary layout invalidation cannot observe.
    /// In the default mode, descendant measurement changes are observed automatically.
    /// Reflow uses only the fixed allocation as its destination.
    /// </summary>
    public void InvalidateTargetMeasure()
    {
        VerifyAccess();
        BumpRevision();
        TargetMeasureInvalidated?.Invoke(this, EventArgs.Empty);
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => [];
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => [ReflowProperty];
    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
        => MeasureCurrent(constraints);

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
    {
        if (builder.GetLayoutData(this) is TargetRecord record)
        {
            builder.SetLayoutData(this, record with { ContentSlot = bounds.Size.Deflate(EffectivePadding) });
        }
    }

    protected override Size MeasureOverride(Size availableSize)
        => MeasureCurrent(LayoutConstraints.AtMost(availableSize));

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is null) return finalSize;
        if (LookaheadScope.FindParticipatingContext(this) is null)
            return LayoutHelper.ArrangeChild(_contentHost, finalSize, Padding);
        var target = LookaheadRoot.TargetForCurrentPass(this) ??
            throw new InvalidOperationException("LookaheadBoundary requires a complete target layout.");
        var padding = EffectivePadding;
        if (ReferenceEquals(target.LayoutData, ReflowAllocation))
        {
            LookaheadPlacement.ArrangeNativeChild(this, _contentHost, new Rect(finalSize).Deflate(padding));
            return finalSize;
        }
        if (target.LayoutData is not TargetRecord { ContentSlot: { } slot })
            throw new InvalidOperationException("LookaheadBoundary requires a target content slot.");
        var current = finalSize.Deflate(padding);
        var aligned = EnterExitMotion.Align(slot, current, ContentAlignment, FlowDirection);
        LookaheadPlacement.ArrangeNativeChild(this, _contentHost,
            new Rect(aligned.X + padding.Left, aligned.Y + padding.Top, slot.Width, slot.Height));
        return finalSize;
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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ConstrainedMeasure.Forget(this);
        if (Child is { } child)
        {
            ConstrainedMeasure.Forget(child);
        }
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChildProperty)
        {
            if (change.OldValue is Control oldChild)
            {
                oldChild.PropertyChanged -= OnChildPropertyChanged;
                _contentHost.Child = null;
                ((ISetInheritanceParent)oldChild).SetParent(oldChild.Parent);
                ((ISetLogicalParent)oldChild).SetParent(null);
                LogicalChildren.Remove(oldChild);
                ConstrainedMeasure.Forget(oldChild);
            }
            if (change.NewValue is Control newChild)
            {
                ((ISetLogicalParent)newChild).SetParent(this);
                LogicalChildren.Add(newChild);
                ((ISetInheritanceParent)newChild).SetParent(_contentHost);
                _contentHost.Child = newChild;
                newChild.PropertyChanged += OnChildPropertyChanged;
            }
            BumpRevision();
        }
        else if (change.Property == PaddingProperty)
            BumpRevision();
    }

    internal bool IsNativeContentHost(Control child) => ReferenceEquals(child, _contentHost);

    internal Size MeasureNativeChild(Control child, Size available)
    {
        _nativeMeasureDepth++;
        try
        {
            // A dirty inner domain can have stable outward DesiredSize, leaving the host's
            // native cache valid. Revisit it with this pass's constraints.
            if (Child?.IsMeasureValid == false) child.InvalidateMeasure();
            ConstrainedMeasure.Measure(child, available);
            return child.DesiredSize;
        }
        catch
        {
            child.InvalidateMeasure();
            Child?.InvalidateMeasure();
            throw;
        }
        finally { _nativeMeasureDepth--; }
    }

    internal bool IsNativeContentStale(LookaheadLayoutResult result)
    {
        if (result.LayoutData is not TargetRecord record)
        {
            return true;
        }
        if (record.Revision != InputRevision || !ReferenceEquals(record.Child, Child))
            return true;
        if (Child is not { } child) return false;
        if (!child.IsMeasureValid)
        {
            // An inner approach pass is not a new outer destination. Recheck native inputs
            // at the final constraints and rebuild only if their outward geometry changed.
            // Real content updates still get measured, including ordinary native subtrees.
            MeasureNativeChild(_contentHost, record.ContentConstraints);
            if (record.Revision != InputRevision || !ReferenceEquals(record.Child, Child)) return true;
        }
        return child.IsVisible && child.DesiredSize != record.ChildDesired;
    }

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
    {
        if (Reflow)
        {
            if (!constraints.HasFixedWidth || !constraints.HasFixedHeight)
            {
                throw new NotSupportedException("LookaheadBoundary with Reflow enabled requires a fixed target " +
                    "width and height. Set AnimatedBounds.TargetSize or supply a fixed allocation on both axes.");
            }
            builder.SetLayoutData(this, ReflowAllocation);
            return constraints.MaxSize;
        }
        var padding = EffectivePadding;
        var contentConstraints = constraints.Deflate(padding).MaxSize;
        var childDesired = default(Size);
        if (Child is { IsVisible: true } child)
        {
            builder.MeasureNativeChild(this, _contentHost, contentConstraints);
            childDesired = child.DesiredSize;
        }
        var measured = childDesired.Inflate(padding);
        builder.SetLayoutData(this, new TargetRecord(InputRevision, Child, contentConstraints, childDesired, null));
        return measured;
    }

    private Size MeasureCurrent(LayoutConstraints incoming)
    {
        var context = LookaheadScope.FindParticipatingContext(this);
        if (context is null)
            return LayoutHelper.MeasureChild(_contentHost, incoming.MaxSize, Padding);
        var target = LookaheadRoot.TargetForCurrentPass(this) ??
            throw new InvalidOperationException("LookaheadBoundary requires a complete target layout.");
        var size = incoming.Constrain(target.MeasuredSize);
        if (ReferenceEquals(target.LayoutData, ReflowAllocation))
        {
            if (Child is { } content)
            {
                MeasureActualChild(content, size.Deflate(EffectivePadding));
            }
            return size;
        }
        if (target.LayoutData is not TargetRecord record)
            throw new InvalidOperationException("LookaheadBoundary requires complete target layout data.");
        if (Child is { } child)
        {
            MeasureActualChild(child, record.ContentConstraints);
            if (record.Revision != InputRevision || !ReferenceEquals(record.Child, child) ||
                child.IsVisible && child.DesiredSize != record.ChildDesired)
            {
                if (!ReferenceEquals(record.Child, child) || child.DesiredSize != record.ChildDesired)
                    BumpRevision();
                context.RequestTargetRebuild();
            }
        }
        else if (record.Child is not null || record.Revision != InputRevision)
            context.RequestTargetRebuild();
        return size;
    }

    private void MeasureActualChild(Control child, Size available)
    {
        try
        {
            MeasureNativeChild(_contentHost, available);
        }
        catch (Exception error) when (error is not NotSupportedException)
        {
            InvalidateMeasure();
            InvalidateArrange();
            throw new InvalidOperationException(
                $"LookaheadBoundary native measure failed ({GetType().Name} / {child.GetType().Name}).", error);
        }
    }

    private void OnChildPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Layoutable.DesiredSizeProperty || e.Property == IsVisibleProperty && Reflow)
        {
            NativeContentInvalidated();
        }
    }

    private void NativeContentInvalidated()
    {
        if (_nativeMeasureDepth > 0) return;
        if (!Reflow)
        {
            BumpRevision();
        }
        InvalidateMeasure();
        InvalidateArrange();
        if (!Reflow)
        {
            LookaheadScope.FindParticipatingContext(this)?.RequestTargetRebuild();
        }
    }

    private void BumpRevision() => InputRevision++;

    private Thickness EffectivePadding => UseLayoutRounding
        ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;

    private sealed class BoundaryContentHost(LookaheadBoundary owner) : Control
    {
        private Control? _child;

        internal Control? Child
        {
            get => _child;
            set
            {
                if (ReferenceEquals(_child, value)) return;
                if (_child is not null) VisualChildren.Remove(_child);
                _child = value;
                if (_child is not null) VisualChildren.Add(_child);
                InvalidateMeasure();
            }
        }

        protected override Size MeasureOverride(Size availableSize)
            => Child is { } child ? ConstrainedMeasure.Measure(child, availableSize) : default;

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Child is { } child) LayoutHelper.ArrangeChild(child, finalSize, default);
            return finalSize;
        }

        protected override void OnMeasureInvalidated()
        {
            base.OnMeasureInvalidated();
            owner.NativeContentInvalidated();
        }
    }
}
