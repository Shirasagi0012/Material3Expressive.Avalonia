using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ComposeAnimation;

public enum LookaheadLayoutPhase
{
    Native,
    Target,
    Approach
}

/// <summary>
/// Supplies an independent target layout and an optional approach policy. Outside
/// an explicit LookaheadRoot only the native layout runs.
/// </summary>
public interface ILookaheadLayoutPolicy : ILookaheadLayoutNode, ILookaheadPlacementHost
{
    /// <summary>Measure native layout or compute a target without reading live layout geometry.</summary>
    LookaheadMeasureResult MeasureLayout(LookaheadMeasureContext context, LayoutConstraints constraints);

    /// <summary>Lay out live content against a committed target, reusing the target policy by default.</summary>
    LookaheadMeasureResult MeasureApproach(LookaheadMeasureContext context, LayoutConstraints constraints)
        => MeasureLayout(context, constraints);

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
        => builder.MeasurePolicy((Control)this, this, constraints);

    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
        => LookaheadPolicyRuntime.MeasureActual((Control)this, this,
            LookaheadPolicyRuntime.ActualPhase((Control)this), constraints);

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
        => builder.ArrangePolicy((Control)this, bounds.Size);
}

public sealed class LookaheadMeasureContext
{
    private readonly LookaheadPolicyPass _pass;

    internal LookaheadMeasureContext(LookaheadPolicyPass pass) => _pass = pass;

    public LookaheadLayoutPhase Phase => _pass.Phase;

    /// <summary>Owner's committed target during approach measurement, otherwise null.</summary>
    public LookaheadLayoutResult? Target => _pass.Target;

    /// <summary>
    /// During approach measurement, returns the child's resolved destination relative
    /// to the owner's target origin. The rectangle lies inside the margin and omits
    /// motion-frame offsets. Returns null for hidden or unplaced children.
    /// </summary>
    public Rect? TargetBounds(Control child) => TargetRect(child, slot: false);

    /// <summary>
    /// During approach measurement, returns the child's allocation relative to the
    /// owner's target origin, before applying margin, alignment and rounding.
    /// Use this rectangle when arranging the child into its destination slot.
    /// Returns null for hidden or unplaced children.
    /// </summary>
    public Rect? TargetSlot(Control child) => TargetRect(child, slot: true);

    private Rect? TargetRect(Control child, bool slot)
    {
        if (!TryGetTarget(child, out var result) || Target is not { } owner)
        {
            return null;
        }
        var rect = slot ? result.Slot : result.Bounds;
        return rect.Translate(new Vector(-owner.Bounds.X, -owner.Bounds.Y));
    }

    /// <summary>Measure a declared direct child. A second measurement supersedes the previous placeable.</summary>
    public LookaheadPlaceable Measure(Control child, LayoutConstraints constraints)
        => _pass.Measure(child, constraints);

    /// <summary>
    /// Read a direct child's placed target in root coordinates during approach measurement.
    /// Hidden and measured-only children have no target.
    /// </summary>
    public bool TryGetTarget(Control child, out LookaheadLayoutResult result)
        => _pass.TryGetTarget(child, out result);

    /// <summary>
    /// Report a finite size and optional placement callback. Only immutable target
    /// layout data should be carried forward into a published snapshot.
    /// </summary>
    public LookaheadMeasureResult Layout(Size size,
        Action<LookaheadPlacementContext>? placement = null, object? layoutData = null)
        => _pass.Layout(size, placement, layoutData);

    // Visibility retains its measured children while removing only the outer footprint.
    internal LookaheadMeasureResult LayoutWithoutFootprint(
        Action<LookaheadPlacementContext>? placement = null)
        => _pass.Layout(default, placement, null, hasLayoutFootprint: false);
}

public sealed class LookaheadMeasureResult
{
    private readonly LookaheadPolicyPass _pass;

    internal LookaheadMeasureResult(LookaheadPolicyPass pass, Size size,
        Action<LookaheadPlacementContext>? placement, object? layoutData, bool hasLayoutFootprint = true)
    {
        _pass = pass;
        Size = size;
        Placement = placement;
        LayoutData = layoutData;
        HasLayoutFootprint = hasLayoutFootprint;
    }

    public Size Size { get; }
    public object? LayoutData { get; }
    internal bool HasLayoutFootprint { get; }
    internal Action<LookaheadPlacementContext>? Placement { get; }
    internal bool BelongsTo(LookaheadPolicyPass pass) => ReferenceEquals(_pass, pass);
}

public sealed class LookaheadPlaceable
{
    private readonly LookaheadPolicyPass _pass;

    internal LookaheadPlaceable(LookaheadPolicyPass pass, Control child, Size desiredSize, int revision)
    {
        _pass = pass;
        Child = child;
        DesiredSize = desiredSize;
        Revision = revision;
    }

    public Size DesiredSize { get; }
    internal Control Child { get; }
    internal int Revision { get; }
    internal bool BelongsTo(LookaheadPolicyPass pass) => ReferenceEquals(_pass, pass);
}

public sealed class LookaheadPlacementContext
{
    private readonly LookaheadPolicyPass _pass;
    private readonly long _token;

    internal LookaheadPlacementContext(LookaheadPolicyPass pass, Size finalSize, long token)
    {
        _pass = pass;
        _token = token;
        FinalSize = finalSize;
    }

    public LookaheadLayoutPhase Phase => _pass.Phase;
    public Size FinalSize { get; }

    /// <summary>Place the latest measurement in a parent-local slot, including room for the child's margin.</summary>
    public void Arrange(LookaheadPlaceable child, Rect slot) => _pass.Arrange(child, slot, _token);
}

internal sealed class LookaheadPolicyPass
{
    private readonly Control _owner;
    private readonly ILookaheadLayoutPolicy _policy;
    private readonly Func<Control, LayoutConstraints, Size> _measure;
    private readonly Action<Control, Rect> _arrange;
    private LookaheadLayoutSnapshot? _target;
    private readonly Control[] _children;
    private readonly Dictionary<Control, int> _revisions = [];
    private readonly HashSet<Control> _placed = new(ReferenceEqualityComparer.Instance);
    private bool _measuring = true;
    private bool _placing;
    private long _placementToken;

    internal LookaheadPolicyPass(Control owner, ILookaheadLayoutPolicy policy, LookaheadLayoutPhase phase,
        Func<Control, LayoutConstraints, Size> measure, Action<Control, Rect> arrange,
        LookaheadLayoutSnapshot? target)
    {
        _owner = owner;
        _policy = policy;
        Phase = phase;
        _measure = measure;
        _arrange = arrange;
        _target = target;
        _children = policy.LookaheadChildren.ToArray();
        if (_children.Distinct(ReferenceEqualityComparer.Instance).Count() != _children.Length)
            throw new InvalidOperationException("LookaheadChildren must not contain the same control more than once.");
    }

    internal LookaheadLayoutPhase Phase { get; }

    internal LookaheadLayoutResult? Target =>
        _measuring && Phase == LookaheadLayoutPhase.Approach ? _target?.Results.GetValueOrDefault(_owner) : null;

    internal LookaheadMeasureResult RunMeasure(LayoutConstraints constraints)
    {
        LookaheadMeasureResult result;
        try
        {
            var context = new LookaheadMeasureContext(this);
            result = Phase == LookaheadLayoutPhase.Approach
                ? _policy.MeasureApproach(context, constraints)
                : _policy.MeasureLayout(context, constraints);
        }
        finally
        {
            _measuring = false;
            // Placement callbacks only retain values explicitly captured by the policy.
            _target = null;
        }
        if (result is null || !result.BelongsTo(this))
            throw new InvalidOperationException("MeasureLayout must return a result created by the current context.Layout call.");
        ValidateSize(result.Size);
        VerifyChildrenUnchanged();
        return result;
    }

    internal LookaheadPlaceable Measure(Control child, LayoutConstraints constraints)
    {
        if (!_measuring || _placing)
            throw new InvalidOperationException("Children may only be measured while MeasureLayout is running.");
        ArgumentNullException.ThrowIfNull(child);
        if (!_children.Contains(child, ReferenceEqualityComparer.Instance))
            throw new InvalidOperationException("Measure can only be used with a declared direct LookaheadChild.");
        var desired = _measure(child, constraints);
        var revision = _revisions.GetValueOrDefault(child) + 1;
        _revisions[child] = revision;
        return new LookaheadPlaceable(this, child, desired, revision);
    }

    internal bool TryGetTarget(Control child, out LookaheadLayoutResult result)
    {
        ArgumentNullException.ThrowIfNull(child);
        result = null!;
        if (!_measuring || Phase != LookaheadLayoutPhase.Approach || _target is null ||
            !_children.Contains(child, ReferenceEqualityComparer.Instance)) return false;
        var value = _target.Results.GetValueOrDefault(child);
        if (value is null) return false;
        result = value;
        return true;
    }

    internal LookaheadMeasureResult Layout(Size size,
        Action<LookaheadPlacementContext>? placement, object? layoutData, bool hasLayoutFootprint = true)
    {
        if (!_measuring || _placing)
            throw new InvalidOperationException("Layout may only be created while MeasureLayout is running.");
        ValidateSize(size);
        return new LookaheadMeasureResult(this, size, placement, layoutData, hasLayoutFootprint);
    }

    internal void RunPlacement(LookaheadMeasureResult result, Size finalSize)
    {
        if (!result.BelongsTo(this))
            throw new InvalidOperationException("A layout result cannot be used across phases or layout generations.");
        ValidateSize(finalSize);
        VerifyChildrenUnchanged();
        _placed.Clear();
        _placing = true;
        var token = ++_placementToken;
        try
        {
            result.Placement?.Invoke(new LookaheadPlacementContext(this, finalSize, token));
        }
        finally
        {
            _placing = false;
        }
        VerifyChildrenUnchanged();
    }

    internal void Arrange(LookaheadPlaceable placeable, Rect slot, long token)
    {
        if (!_placing || token != _placementToken)
        {
            throw new InvalidOperationException("Arrange may only be called by the active placement callback.");
        }
        ArgumentNullException.ThrowIfNull(placeable);
        if (!placeable.BelongsTo(this) ||
            !_revisions.TryGetValue(placeable.Child, out var current) || current != placeable.Revision)
            throw new InvalidOperationException("The placeable is stale or belongs to another phase or layout generation.");
        if (!_placed.Add(placeable.Child))
            throw new InvalidOperationException("A visible child may be arranged at most once per placement pass.");
        ValidateRect(slot);
        _arrange(placeable.Child, slot);
    }

    private void VerifyChildrenUnchanged()
    {
        var current = _policy.LookaheadChildren.ToArray();
        if (current.Length != _children.Length ||
            current.Where((child, index) => !ReferenceEquals(child, _children[index])).Any())
            throw new InvalidOperationException("A layout policy must not modify its child tree during measurement or placement.");
    }

    private static void ValidateSize(Size size)
    {
        if (!double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width < 0 || size.Height < 0)
            throw new InvalidOperationException("A layout policy must return a finite non-negative size.");
    }

    private static void ValidateRect(Rect rect)
    {
        if (!double.IsFinite(rect.X) || !double.IsFinite(rect.Y) ||
            !double.IsFinite(rect.Width) || !double.IsFinite(rect.Height) ||
            rect.Width < 0 || rect.Height < 0)
            throw new InvalidOperationException("A layout policy must arrange children into finite non-negative rectangles.");
    }
}

internal static class LookaheadPolicyRuntime
{
    private sealed class ActualState
    {
        internal required LookaheadPolicyPass Pass;
        internal required LookaheadMeasureResult Result;
    }

    private static readonly ConditionalWeakTable<Control, ActualState> ActualStates = new();

    internal static LookaheadLayoutPhase ActualPhase(Control owner)
    {
        var context = LookaheadScope.FindParticipatingContext(owner);
        return context?.Snapshot is not null
            ? LookaheadLayoutPhase.Approach
            : LookaheadLayoutPhase.Native;
    }

    internal static Size MeasureActual(Control owner, ILookaheadLayoutPolicy policy,
        LookaheadLayoutPhase phase, LayoutConstraints constraints)
    {
        if (phase == LookaheadLayoutPhase.Target)
            throw new ArgumentOutOfRangeException(nameof(phase));
        ActualStates.Remove(owner);
        var context = LookaheadScope.FindParticipatingContext(owner);
        var pass = new LookaheadPolicyPass(owner, policy, phase,
            (child, childConstraints) =>
            {
                if (phase != LookaheadLayoutPhase.Native || child is IConstrainedLayout)
                {
                    return ConstrainedMeasure.MeasureChild(child, childConstraints);
                }
                // Outside a prediction tree, preserve the ordinary native child protocol.
                // Only the size reported to the parent can be clamped to its minimum.
                return childConstraints.Constrain(ConstrainedMeasure.Measure(child, childConstraints.MaxSize));
            },
            (child, slot) => LookaheadPlacement.ArrangeChild(owner, child, slot),
            phase == LookaheadLayoutPhase.Approach ? context?.Snapshot : null);
        var result = pass.RunMeasure(constraints);
        ActualStates.Add(owner, new ActualState { Pass = pass, Result = result });
        return result.Size;
    }

    internal static Size ArrangeActual(Control owner, Size finalSize)
    {
        if (!ActualStates.TryGetValue(owner, out var state))
            throw new InvalidOperationException("Arrange requires a successful policy measurement in the same phase and generation.");
        state.Pass.RunPlacement(state.Result, finalSize);
        return finalSize;
    }

    internal static bool HasLayoutFootprint(Control owner)
        => !ActualStates.TryGetValue(owner, out var state) || state.Result.HasLayoutFootprint;

    internal static void Forget(Control owner) => ActualStates.Remove(owner);
}

/// <summary>Low-level bridge for controls that cannot derive from the supplied helper bases.</summary>
public static class LookaheadLayout
{
    public static bool TryMeasureCore(Control owner, Size availableSize, out Size desiredSize)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.VerifyAccess();
        desiredSize = default;
        return owner is ILookaheadLayoutPolicy &&
            ConstrainedMeasure.TryMeasureCore(owner, availableSize, out desiredSize);
    }

    public static bool TryArrangeCore(Control owner, Rect finalRect, out Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.VerifyAccess();
        bounds = owner.Bounds;
        return owner is ILookaheadLayoutPolicy && ConstrainedMeasure.TryArrangeCore(
            owner, finalRect, size => LookaheadPolicyRuntime.ArrangeActual(owner, size), out bounds);
    }

    public static void Forget(Control owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.VerifyAccess();
        LookaheadPolicyRuntime.Forget(owner);
        ConstrainedMeasure.Forget(owner);
    }

    internal static void VisualParentChanged(Control owner) => Forget(owner);
}

public abstract class LookaheadPanel : Panel, ILookaheadLayoutPolicy
{
    protected virtual IEnumerable<Control> LookaheadChildren => Children;
    protected virtual INotifyCollectionChanged? LookaheadChildrenChanged => Children;
    protected virtual IEnumerable<AvaloniaProperty> LookaheadProperties => [];
    /// <summary>
    /// Properties read from direct children when computing the destination. Keep
    /// native invalidation separate, for example AffectsParentMeasure on a panel.
    /// </summary>
    protected virtual IEnumerable<AvaloniaProperty> LookaheadChildProperties => [];
    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => LookaheadChildren;
    INotifyCollectionChanged? ILookaheadLayoutNode.LookaheadChildrenChanged => LookaheadChildrenChanged;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => LookaheadProperties;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadChildProperties => LookaheadChildProperties;
    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureApproach(context, constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureLayout"/>
    protected abstract LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureApproach"/>
    protected virtual LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    protected override Size MeasureOverride(Size availableSize)
        => LookaheadPolicyRuntime.MeasureActual(this, this, LookaheadPolicyRuntime.ActualPhase(this),
            LayoutConstraints.AtMost(availableSize));

    protected override Size ArrangeOverride(Size finalSize) => LookaheadPolicyRuntime.ArrangeActual(this, finalSize);

    protected override Size MeasureCore(Size availableSize)
        => LookaheadLayout.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (LookaheadLayout.TryArrangeCore(this, finalRect, out var bounds)) Bounds = bounds;
        else base.ArrangeCore(finalRect);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == VisualParentProperty) LookaheadLayout.VisualParentChanged(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookaheadLayout.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }
}

public abstract class LookaheadDecorator : Decorator, ILookaheadLayoutPolicy
{
    protected virtual IEnumerable<Control> LookaheadChildren
        => Child is { } child ? [child] : [];
    protected virtual INotifyCollectionChanged? LookaheadChildrenChanged => null;
    protected virtual IEnumerable<AvaloniaProperty> LookaheadProperties => [];
    /// <summary>
    /// Properties read from direct children when computing the destination. Keep
    /// native invalidation separate, for example AffectsParentMeasure on a panel.
    /// </summary>
    protected virtual IEnumerable<AvaloniaProperty> LookaheadChildProperties => [];
    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => LookaheadChildren;
    INotifyCollectionChanged? ILookaheadLayoutNode.LookaheadChildrenChanged => LookaheadChildrenChanged;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => LookaheadProperties;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadChildProperties => LookaheadChildProperties;
    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureApproach(context, constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureLayout"/>
    protected abstract LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureApproach"/>
    protected virtual LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    protected override Size MeasureOverride(Size availableSize)
        => LookaheadPolicyRuntime.MeasureActual(this, this, LookaheadPolicyRuntime.ActualPhase(this),
            LayoutConstraints.AtMost(availableSize));

    protected override Size ArrangeOverride(Size finalSize) => LookaheadPolicyRuntime.ArrangeActual(this, finalSize);

    protected override Size MeasureCore(Size availableSize)
        => LookaheadLayout.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (LookaheadLayout.TryArrangeCore(this, finalRect, out var bounds)) Bounds = bounds;
        else base.ArrangeCore(finalRect);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == VisualParentProperty) LookaheadLayout.VisualParentChanged(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookaheadLayout.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }
}

public abstract class LookaheadControl : Control, ILookaheadLayoutPolicy
{
    protected virtual IEnumerable<Control> LookaheadChildren => [];
    protected virtual INotifyCollectionChanged? LookaheadChildrenChanged => null;
    protected virtual IEnumerable<AvaloniaProperty> LookaheadProperties => [];
    /// <summary>
    /// Properties read from direct children when computing the destination. Keep
    /// native invalidation separate, for example AffectsParentMeasure on a panel.
    /// </summary>
    protected virtual IEnumerable<AvaloniaProperty> LookaheadChildProperties => [];
    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => LookaheadChildren;
    INotifyCollectionChanged? ILookaheadLayoutNode.LookaheadChildrenChanged => LookaheadChildrenChanged;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties => LookaheadProperties;
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadChildProperties => LookaheadChildProperties;
    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureApproach(context, constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureLayout"/>
    protected abstract LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints);

    /// <inheritdoc cref="ILookaheadLayoutPolicy.MeasureApproach"/>
    protected virtual LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints) => MeasureLayout(context, constraints);

    protected override Size MeasureOverride(Size availableSize)
        => LookaheadPolicyRuntime.MeasureActual(this, this, LookaheadPolicyRuntime.ActualPhase(this),
            LayoutConstraints.AtMost(availableSize));

    protected override Size ArrangeOverride(Size finalSize) => LookaheadPolicyRuntime.ArrangeActual(this, finalSize);

    protected override Size MeasureCore(Size availableSize)
        => LookaheadLayout.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (LookaheadLayout.TryArrangeCore(this, finalRect, out var bounds)) Bounds = bounds;
        else base.ArrangeCore(finalRect);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == VisualParentProperty) LookaheadLayout.VisualParentChanged(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookaheadLayout.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }
}
