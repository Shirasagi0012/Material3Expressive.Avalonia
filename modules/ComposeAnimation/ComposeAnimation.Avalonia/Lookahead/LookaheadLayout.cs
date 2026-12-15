using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>An experimental target layout result. Bounds exclude render transforms and use the snapshot root as their origin.</summary>
public sealed record LookaheadLayoutResult(
    LayoutConstraints Constraints, Size MeasuredSize, Size DesiredSize, Rect Bounds)
{
    /// <summary>
    /// Parent allocation in root coordinates before the child's margin, alignment
    /// and layout rounding are applied. Bounds is the final resolved rectangle.
    /// </summary>
    public Rect Slot { get; init; }

    /// <summary>Compatibility view of the effective maximum. Use <see cref="Constraints"/> for both limits.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Size MeasureConstraints => Constraints.MaxSize;

    /// <summary>Optional immutable policy data belonging to this target generation, never actual samples.</summary>
    public object? LayoutData { get; init; }
    internal bool HasLayoutFootprint { get; init; } = true;
}

/// <summary>A complete, immutable target layout generation; never contains animation samples.</summary>
public sealed class LookaheadLayoutSnapshot
{
    internal LookaheadLayoutSnapshot(long version, Size viewport, LookaheadRoot root,
        Dictionary<Control, LookaheadLayoutResult> results)
    {
        Version = version;
        Viewport = viewport;
        Root = root;
        Results = new ReadOnlyDictionary<Control, LookaheadLayoutResult>(results);
    }

    public long Version { get; }
    public Size Viewport { get; }
    /// <summary>The owner and coordinate origin of every result in this generation.</summary>
    public LookaheadRoot Root { get; }

    /// <summary>For an explicit prediction tree the entry is always <see cref="Root"/>.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Control Entry => Root;
    /// <summary>The root is also the origin of every published rectangle.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Visual CoordinateReference => Root;

    /// <summary>
    /// Visible participants placed in this generation, including zero-size placements.
    /// Hidden and measured-only candidates have no published result.
    /// </summary>
    public IReadOnlyDictionary<Control, LookaheadLayoutResult> Results { get; }
}

/// <summary>
/// Experimental independent target policy. Ordinary implementations must not measure/arrange live
/// controls or read DesiredSize/Bounds in these callbacks. LookaheadBoundary is the built-in
/// exception: it measures its direct native Child through the builder's native entry. Child slots
/// and bounds use the root's coordinate space.
/// </summary>
public interface ILookaheadLayoutNode : IConstrainedLayout
{
    IEnumerable<Control> LookaheadChildren { get; }
    /// <summary>Stable collection notification source; override when children are projected by an iterator.</summary>
    INotifyCollectionChanged? LookaheadChildrenChanged => LookaheadChildren as INotifyCollectionChanged;
    /// <summary>Additional target inputs. Common Layoutable geometry properties are observed automatically.</summary>
    IEnumerable<AvaloniaProperty> LookaheadProperties => [];
    /// <summary>Direct child properties read by this parent's policy, such as an attached layout weight.</summary>
    IEnumerable<AvaloniaProperty> LookaheadChildProperties => [];
    Size MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints);
    void ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds);
}

/// <summary>
/// Experimental notification for non-property target inputs or child collection replacement.
/// Raise even when actual layout is already dirty, and never for animation samples.
/// </summary>
public interface ILookaheadTargetInvalidationSource
{
    event EventHandler? TargetMeasureInvalidated;
}

/// <summary>
/// Evaluates independent layout policies. Ordinary Measure/Place paths do not call
/// Control.Measure/Arrange, create templates, or read DesiredSize/Bounds. The native child
/// entry is reserved for LookaheadBoundary during an active domain target build.
/// LayoutHelper operations on the independent path are pure geometry.
/// </summary>
public sealed class LookaheadLayoutBuilder
{
    internal LookaheadLayoutBuilder(LookaheadContext context) => _context = context;
    private readonly LookaheadContext _context;
    private readonly Dictionary<Control, LookaheadLayoutResult> _results = [];
    private readonly Dictionary<Control, object?> _layoutData = [];
    private readonly Dictionary<Control, (LookaheadPolicyPass Pass, LookaheadMeasureResult Result)> _policyResults = [];
    private readonly HashSet<Control> _placed = new(ReferenceEqualityComparer.Instance);
    private Point? _parentOrigin;

    /// <summary>Store immutable policy data during target measure/place. Later generations must not mutate it.</summary>
    public void SetLayoutData(Control control, object? data)
    {
        _layoutData[control] = data;
        if (_results.TryGetValue(control, out var result)) _results[control] = result with { LayoutData = data };
    }

    public object? GetLayoutData(Control control) => _layoutData.GetValueOrDefault(control);

    /// <summary>Read the desired size from the current prediction pass.</summary>
    public Size Desired(Control control) => _results[control].DesiredSize;

    /// <summary>Measure a cooperative child using its independent layout policy.</summary>
    public Size Measure(Control control, LayoutConstraints constraints)
    {
        if (control is not ILookaheadLayoutNode node)
        {
            throw new NotSupportedException($"{control.GetType().Name} does not implement ILookaheadLayoutNode. " +
                "Use LookaheadBoundary for native content.");
        }

        if (!control.IsVisible)
        {
            _results.Add(control, new(constraints, default, default, default));
            return default;
        }

        var margin = ConstrainedMeasure.Margin(control);
        var effective = constraints.Deflate(margin).ApplyTo(control);
        var measured = node.MeasureLookahead(this, effective);
        var footprint = HasLayoutFootprint(control);
        var desired = ConstrainedMeasure.Desired(control, measured, effective, constraints, margin, footprint);
        _results.Add(control, new(effective, measured, desired, default)
        {
            LayoutData = GetLayoutData(control),
            HasLayoutFootprint = footprint
        });
        return desired;
    }

    /// <summary>
    /// Measures a LookaheadBoundary's private content host with native Size semantics during a
    /// target build. The host and its Child remain outside the truncated target tree.
    /// </summary>
    internal Size MeasureNativeChild(LookaheadBoundary host, Control child, Size available)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(child);
        host.VerifyAccess();
        if (!_context.IsBuildingTarget)
        {
            throw new InvalidOperationException("Native boundary measurement requires an active lookahead domain target build.");
        }
        if (!host.IsNativeContentHost(child) || !ReferenceEquals(child.GetVisualParent(), host))
            throw new InvalidOperationException("LookaheadBoundary can only natively measure its content host.");
        if (_results.ContainsKey(child))
            throw new InvalidOperationException("Native boundary content must remain outside the truncated target tree.");
        try { return host.MeasureNativeChild(child, available); }
        catch (Exception error) when (error is not NotSupportedException)
        {
            throw new InvalidOperationException(
                $"LookaheadBoundary native measure failed ({host.GetType().Name} / {child.GetType().Name}).", error);
        }
    }

    /// <summary>
    /// Allow a fixed-size native non-panel as an opaque leaf under loose constraints.
    /// A native subtree with a content-dependent size requires a LookaheadBoundary.
    /// </summary>
    public Size MeasureChild(Control control, LayoutConstraints constraints)
    {
        if (control is ILookaheadLayoutNode)
        {
            return Measure(control, constraints);
        }
        if (constraints.HasMinimum)
        {
            throw new NotSupportedException($"Cannot pass minimum constraints to {control.GetType().Name}. " +
                "Use LookaheadBoundary or loosen the child constraints explicitly.");
        }
        if (!control.IsVisible)
        {
            _results.Add(control, new(constraints, default, default, default));
            return default;
        }
        if (control is Panel or LookaheadRoot || !double.IsFinite(control.Width) || !double.IsFinite(control.Height))
        {
            throw new NotSupportedException($"Lookahead cannot independently measure {control.GetType().Name} " +
                $"'{control.Name}'. Use a predictive layout policy or LookaheadBoundary for native content.");
        }

        // An opaque leaf can support full native constraints without a predictive
        // policy. Its fixed preference is then clamped to the incoming range.
        var margin = ConstrainedMeasure.Margin(control);
        if (control is IConstrainedLayout)
        {
            var effective = constraints.Deflate(margin).ApplyTo(control);
            var fixedSize = effective.MinSize;
            var fixedDesired = ConstrainedMeasure.Desired(control, fixedSize, effective, constraints, margin,
                hasLayoutFootprint: true);
            _results.Add(control, new(effective, fixedSize, fixedDesired, default));
            return fixedDesired;
        }

        // Ordinary Avalonia hard sizes can overflow the slot.
        var size = LayoutHelper.ApplyLayoutConstraints(control, constraints.MaxSize.Deflate(margin));
        var desired = ConstrainedMeasure.NativeDesired(control, size, constraints.MaxSize, margin);
        _results.Add(control, new(LayoutConstraints.Fixed(size), size, desired, default));
        return desired;
    }

    internal Size MeasurePolicy(Control owner, ILookaheadLayoutPolicy policy, LayoutConstraints constraints)
    {
        var pass = new LookaheadPolicyPass(owner, policy, LookaheadLayoutPhase.Target,
            (child, childConstraints) =>
            {
                ResetPolicySubtree(child);
                return MeasureChild(child, childConstraints);
            },
            (child, slot) => Place(child, slot.Translate((Vector)_parentOrigin!.Value)),
            null);
        var result = pass.RunMeasure(constraints);
        SetLayoutData(owner, result.LayoutData);
        _policyResults[owner] = (pass, result);
        return result.Size;
    }

    internal void ArrangePolicy(Control owner, Size finalSize)
    {
        if (!_policyResults.TryGetValue(owner, out var state))
            throw new InvalidOperationException("Target placement requires the current policy measurement.");
        state.Pass.RunPlacement(state.Result, finalSize);
    }

    /// <summary>
    /// Place a measured child in a root-space slot. Hidden children are skipped.
    /// A visible child placed into a zero-size slot still has a destination.
    /// </summary>
    public void Place(Control control, Rect slot)
    {
        if (_parentOrigin is null)
        {
            // Repeating top-level placement selects afresh from the same measurements.
            _placed.Clear();
        }
        if (!control.IsVisible)
        {
            return;
        }

        var result = _results[control];
        var bounds = ConstrainedMeasure.ResolveBounds(control, slot, result.DesiredSize,
            _parentOrigin.GetValueOrDefault(),
            control is IConstrainedLayout ? result.Constraints : null, result.HasLayoutFootprint);
        _results[control] = result with { Slot = slot, Bounds = bounds };
        _placed.Add(control);
        if (control is ILookaheadLayoutNode node)
        {
            var previousOrigin = _parentOrigin;
            _parentOrigin = bounds.TopLeft;
            try
            {
                node.ArrangeLookahead(this, bounds);
            }
            finally
            {
                _parentOrigin = previousOrigin;
            }
        }
    }

    private bool HasLayoutFootprint(Control control)
        => !_policyResults.TryGetValue(control, out var state) || state.Result.HasLayoutFootprint;

    private void ResetPolicySubtree(Control control)
    {
        // Only a second measurement of this child needs to discard descendants.
        if (!_results.Remove(control))
        {
            return;
        }
        _layoutData.Remove(control);
        _policyResults.Remove(control);
        if (control is ILookaheadLayoutNode node)
        {
            foreach (var child in node.LookaheadChildren)
            {
                ResetPolicySubtree(child);
            }
        }
    }

    internal LookaheadLayoutSnapshot Build(long version, Size viewport)
    {
        // Preserve measurement order for target notifications, even when placement
        // visits children in a different order or omits a candidate subtree.
        var published = new Dictionary<Control, LookaheadLayoutResult>(_placed.Count);
        foreach (var (control, result) in _results)
        {
            if (_placed.Contains(control))
            {
                published.Add(control, result);
            }
        }
        return new(version, viewport, _context.Owner, published);
    }

    // Keep unplaced measurements private to the committed pass. In particular the
    // context need not keep any placement closures or target policy handles alive.
    internal Dictionary<Control, LookaheadLayoutResult>? Unplaced(LookaheadLayoutSnapshot snapshot)
    {
        if (snapshot.Results.Count == _results.Count)
        {
            return null;
        }
        return _results.Where(pair => !snapshot.Results.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
    }
}
