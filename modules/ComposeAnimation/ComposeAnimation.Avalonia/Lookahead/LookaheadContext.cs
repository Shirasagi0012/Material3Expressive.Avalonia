using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace ComposeAnimation;

// Runs before observing/building a target generation; pure policy callbacks never realize templates.
internal interface ILookaheadPreparationParticipant
{
    void PrepareLookahead();
}

/// <summary>Coordinates one explicit root's target and live passes.</summary>
internal sealed class LookaheadContext(LookaheadRoot owner)
{
    internal LookaheadRoot Owner { get; } = owner;
    internal bool Contains(Control control) => control == Owner || _observed.ContainsKey(control);
    internal long MembershipEpoch { get; private set; }
    internal bool IsTargetDirty => _targetDirty;
    private Control? Child => Owner.Child;

    // Each entry carries properties read by this node and its predictive parent.
    // The predictive parent can differ from the visual parent across template bridges.
    private readonly Dictionary<Control, AvaloniaProperty[]> _observed = new(ReferenceEqualityComparer.Instance);
    // Motion survives replacement of the observation set. Reconcile after a
    // complete build so a move within this root never looks like a removal.
    private readonly HashSet<Control> _approaches = new(ReferenceEqualityComparer.Instance);
    private readonly List<INotifyCollectionChanged> _collections = [];
    private readonly List<LookaheadBoundary> _nativeProbes = [];
    private bool _targetDirty = true;
    private long _version;
    private bool _attached;
    private double _scale;
    private Size? _offer;
    private Size _viewport;
    private bool _movingContent;
    private bool _moveLayoutAttempted;
    private bool _approachPlacementPending;
    private enum Step { Idle, Preparing, Predicting, Publishing, Applying }
    private Step _step;
    private bool _buildInvalidated;
    internal bool IsBuildingTarget => _step == Step.Predicting;

    private Dictionary<Control, LookaheadLayoutResult>? _unplaced;
    // Deterministic work counter for regression tests; no per-frame public diagnostics API.
    internal long ApproachInvalidationPassCount { get; private set; }

    // An invalidation may leave this generation available to the current pass.
    // Public queries additionally require a clean target.
    internal LookaheadLayoutSnapshot? Snapshot { get; private set; }

    internal bool TryPreparationMeasure(Control control, out LookaheadLayoutResult result)
    {
        // A policy may measure an alternative but omit it during placement.
        // Its size remains usable in the actual pass without publishing a target.
        result = null!;
        return _step == Step.Applying && _unplaced != null && _unplaced.TryGetValue(control, out result!);
    }

    internal event Action? TargetInvalidated;

    /// <summary>
    /// Experimental synchronous tree edit preserving initialized AnimatedBounds instances in content's
    /// visual subtree. Update the actual parent collections inside move; content and retained nodes must
    /// remain in this attached domain with the same coordinate reference. Do not await, pump frames/layout,
    /// or nest MoveContent in this domain. Failures release retained motion; tree edits are not rolled back.
    /// Ordinary removal (outside MoveContent) releases animations at the next scope drain, or resumes them
    /// there when the control is re-attached in the same pass with an unchanged motion-frame basis.
    /// This is not keyed content or exit retention.
    /// </summary>
    public void MoveContent(Control content, Action move)
    {
        Owner.VerifyAccess();
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(move);
        if (_movingContent) throw new InvalidOperationException("MoveContent cannot be nested in the same domain.");
        if (!_attached || content == Owner || LookaheadScope.FindParticipatingContext(content) != this)
            throw new InvalidOperationException("MoveContent requires content in this attached domain.");
        if (Attribute.IsDefined(move.Method, typeof(System.Runtime.CompilerServices.AsyncStateMachineAttribute)))
            throw new ArgumentException("MoveContent requires a synchronous callback, not async void.", nameof(move));
        var topLevel = TopLevel.GetTopLevel(Owner);
        var states = new List<ILookaheadMoveState>();
        var committed = false;
        // No scope drain while the move is open (its basis is uncommitted); re-armed on dispose.
        var drainGate = AnimationScope.BeginMove(Owner);
        _movingContent = true;
        _moveLayoutAttempted = false;
        try
        {
            foreach (var node in new Visual[] { content }.Concat(content.GetVisualDescendants()).OfType<ILookaheadMoveParticipant>())
                if (node.CaptureMove(this) is { } state) states.Add(state);
            move();
            if (_moveLayoutAttempted)
                Fail("layout ran inside the move callback; do not pump layout or the dispatcher during the move");
            if (!_attached)
                Fail("the Lookahead domain was detached during the move");
            if (TopLevel.GetTopLevel(Owner) != topLevel)
                Fail("the Lookahead domain moved to another window during the move");
            if (LookaheadScope.FindParticipatingContext(content) != this)
                Fail("the content ended outside this Lookahead domain");
            foreach (var state in states)
                if (state.CommitBlocker() is { } reason) Fail(reason);
            foreach (var state in states) state.Commit();
            committed = true;
        }
        finally
        {
            if (!committed)
                foreach (var state in states) state.Cancel();
            _movingContent = false;
            drainGate?.Dispose();
            InvalidateTargetLayout();
            InvalidateApproachPlacement();
        }
    }

    private static void Fail(string reason)
        => throw new InvalidOperationException($"MoveContent failed: {reason}. Tree edits are not rolled back.");

    /// <summary>Invalidates the target after external layout-policy inputs change.</summary>
    public void InvalidateTargetLayout() => InvalidateTarget(retainSnapshot: false);

    // Native boundary dependencies can change during layout-manager-driven
    // remeasurement, outside the root's own recursive approach pass.
    internal void RequestTargetRebuild() => InvalidateTarget(retainSnapshot: true);

    private void InvalidateTarget(bool retainSnapshot)
    {
        Owner.VerifyAccess();
        _targetDirty = true;
        if (IsBuildingTarget)
        {
            _buildInvalidated = true;
        }
        // Mid-pass invalidation (e.g. template realization changing inherited inputs) must not
        // pull the snapshot from under the running approach pass; the scheduled repass rebuilds it.
        else if (!retainSnapshot && _step is not (Step.Publishing or Step.Applying))
        {
            Snapshot = null;
            _unplaced = null;
        }
        Owner.InvalidateMeasure();
        TargetInvalidated?.Invoke();
    }

    internal void Attach()
    {
        _attached = true;
        InvalidateTargetLayout();
    }

    internal void Detach()
    {
        _attached = false;
        Suspend();
    }

    internal void Suspend()
    {
        _offer = null;
        Unsubscribe();
        EndTarget();
    }

    internal Size Measure(Size availableSize)
    {
        // Child.DesiredSize can invalidate the root while it adopts a different
        // final slot. Keep that slot on repeat measures for the same native offer,
        // or target and live constraints would oscillate between the two sizes.
        if (_offer != availableSize)
        {
            _offer = availableSize;
            _viewport = availableSize;
        }
        Layout(_viewport, arrange: false);
        return availableSize;
    }

    internal Size Arrange(Size finalSize)
    {
        // An invalidation during placement requests the following pass.
        _approachPlacementPending = false;
        _viewport = finalSize;
        Layout(_viewport, arrange: true);
        return finalSize;
    }

    private void Layout(Size viewport, bool arrange)
    {
        VerifyLayoutAllowed();
        if (_step != Step.Idle)
        {
            throw new InvalidOperationException("A LookaheadRoot cannot re-enter its own layout.");
        }

        try
        {
            _step = Step.Preparing;
            EnsureTarget(viewport);
            // A listener may have changed the participating tree while handling
            // publication. Only apply a destination that still belongs to that tree.
            if (_targetDirty || Snapshot is null || Child is not { } child)
            {
                return;
            }

            _step = Step.Applying;
            // A native parent can arrange a smaller viewport than it offered in
            // Measure. A rebuilt target must also update the child's live constraints
            // before its alignment or placement origin are calculated.
            if (!arrange || !child.IsMeasureValid)
            {
                ConstrainedMeasure.MeasureChild(child, LayoutConstraints.AtMost(viewport));
            }
            if (arrange)
            {
                LookaheadPlacement.ArrangeChild(Owner, child, new Rect(viewport));
            }
        }
        catch (Exception error)
        {
            // Even a live measure or placement can fail after scheduling motion.
            // Retire the generation and invalidate Avalonia's optimistic cache.
            EndTarget(error);
            throw;
        }
        finally
        {
            _step = Step.Idle;
        }
    }

    private void EnsureTarget(Size viewport)
    {
        if (Owner.Padding != default)
        {
            throw new NotSupportedException("LookaheadRoot does not support Padding. Use Margin on its child.");
        }
        if (!double.IsFinite(viewport.Width) || !double.IsFinite(viewport.Height))
        {
            throw new NotSupportedException("LookaheadRoot requires a finite viewport. Set Width/Height on axes unconstrained by its parent.");
        }
        var scale = LayoutHelper.GetLayoutScale(Owner);
        if (!_targetDirty && Snapshot?.Viewport == viewport && _scale == scale)
        {
            // A native dependency check can invalidate the target synchronously.
            if (!HasStaleBoundaryContent() && !_targetDirty)
            {
                return;
            }
        }

        Unsubscribe();
        _targetDirty = true;
        Snapshot = null;
        _unplaced = null;
        if (Child is { } child)
        {
            Observe(child, []);
        }

        var inputs = CaptureBoundaryInputs();
        var builder = new LookaheadLayoutBuilder(this);
        _step = Step.Predicting;
        _buildInvalidated = false;
        if (Child is { } content)
        {
            builder.MeasureChild(content, LayoutConstraints.AtMost(viewport));
            builder.Place(content, new Rect(viewport));
        }
        if (IsBuildStale(inputs))
        {
            Owner.InvalidateMeasure();
            Owner.InvalidateArrange();
            return;
        }

        var snapshot = builder.Build(++_version, viewport);
        List<Exception>? failures = null;
        ResetApproaches(snapshot, ref failures);
        if (failures is not null)
        {
            throw new AggregateException("Lookahead approach cleanup failed.", failures);
        }

        // A new destination must reach nested approach policies even when their
        // ordinary measure constraints have not changed.
        foreach (var control in _observed.Keys)
        {
            control.InvalidateMeasure();
        }
        if (_buildInvalidated)
        {
            Owner.InvalidateMeasure();
            Owner.InvalidateArrange();
            return;
        }

        _unplaced = builder.Unplaced(snapshot);
        Snapshot = snapshot;
        _scale = scale;
        _targetDirty = false;

        _step = Step.Publishing;
        Owner.RaiseEvent(new LookaheadTargetLayoutEventArgs(snapshot));
        foreach (var participant in snapshot.Results.Keys)
        {
            if (Snapshot != snapshot)
            {
                // A prior listener detached or hid this root.
                break;
            }
            if (participant is ILookaheadLayoutNode && participant.IsEffectivelyVisible &&
                LookaheadScope.FindParticipatingContext(participant) == this &&
                (!_targetDirty || Owner.IsVisualAncestorOf(participant)))
            {
                participant.RaiseEvent(new LookaheadTargetLayoutEventArgs(snapshot));
            }
        }
    }

    // Avalonia can revisit a participant outside the root's recursive layout.
    // Only the outermost call owns rollback. An inner fault must first unwind
    // through presentation hosts that have their own session failure handling.
    internal LookaheadContext? BeginDirectApproach()
    {
        if (_step != Step.Idle || Snapshot is null)
        {
            return null;
        }
        _step = Step.Applying;
        return this;
    }

    internal void EndDirectApproach(Exception? failure)
    {
        try
        {
            if (failure is not null)
            {
                EndTarget(failure);
            }
        }
        finally
        {
            _step = Step.Idle;
        }
    }

    private void EndTarget(Exception? cause = null)
    {
        _targetDirty = true;
        _buildInvalidated = true;
        Snapshot = null;
        _unplaced = null;
        List<Exception>? failures = null;

        // A throwing listener must not prevent other participants from releasing
        // their frame subscriptions or shared presentations.
        foreach (var handler in TargetInvalidated?.GetInvocationList() ?? [])
        {
            try
            {
                ((Action)handler)();
            }
            catch (Exception error)
            {
                (failures ??= []).Add(error);
            }
        }
        ResetApproaches(null, ref failures);
        Owner.InvalidateMeasure();
        Owner.InvalidateArrange();
        if (failures is not null)
        {
            var cleanup = new AggregateException("Lookahead target cleanup failed.", failures);
            if (cause is null)
            {
                throw cleanup;
            }
            cause.Data["LookaheadCleanupException"] = cleanup;
        }
    }

    private void ResetApproaches(LookaheadLayoutSnapshot? keep, ref List<Exception>? failures)
    {
        foreach (var control in _approaches.ToArray())
        {
            if (keep is not null && control.IsVisible && keep.Results.ContainsKey(control))
            {
                continue;
            }
            // Remove before calling user code. A detach during reset can end this
            // generation recursively, or another root may already own the control.
            if (!_approaches.Remove(control) ||
                LookaheadScope.FindParticipatingContext(control) is { } current && current != this)
            {
                continue;
            }
            try
            {
                ((ILookaheadApproach)control).ResetApproach();
            }
            catch (Exception error)
            {
                (failures ??= []).Add(error);
            }
        }
    }

    internal void VerifyLayoutAllowed()
    {
        if (_movingContent)
        {
            _moveLayoutAttempted = true;
            throw new InvalidOperationException("Layout cannot run during MoveContent; finish the synchronous tree edit first.");
        }
        if (_step is not (Step.Idle or Step.Applying))
        {
            throw new InvalidOperationException("A lookahead domain cannot re-enter layout during target measurement, dependency checks, or target notification.");
        }
    }

    private void Observe(Control control, AvaloniaProperty[] parentInputs)
    {
        if (!_observed.TryAdd(control, parentInputs))
        {
            throw new InvalidOperationException("LookaheadChildren must form a tree: a control was registered more than once.");
        }
        if (control is ILookaheadApproach)
        {
            _approaches.Add(control);
        }
        // Reflow has a fixed destination and reads no native content during prediction.
        if (control is LookaheadBoundary { Reflow: false } boundary)
        {
            _nativeProbes.Add(boundary);
        }
        if (_attached) control.PropertyChanged += InputChanged;
        if (control is ILookaheadPreparationParticipant participant)
        {
            participant.PrepareLookahead();
        }
        if (_attached && control is ILookaheadMotionFrameProvider motion)
            motion.MotionFrameChanged += MotionFrameChanged;
        if (control is ILookaheadLayoutNode node)
        {
            // Materialize declared dependencies once. A Bounds or animation sample
            // change must not allocate an enumerable for every observed node.
            var ownInputs = node.LookaheadProperties.ToArray();
            if (ownInputs.Length != 0)
            {
                _observed[control] = parentInputs.Length == 0 ? ownInputs : [.. parentInputs, .. ownInputs];
            }
            if (_attached && control is ILookaheadTargetInvalidationSource source)
                source.TargetMeasureInvalidated += TargetInputChanged;
            if (_attached && node.LookaheadChildrenChanged is { } collection)
            {
                collection.CollectionChanged += ChildrenChanged;
                _collections.Add(collection);
            }
            var inputs = node.LookaheadChildProperties.ToArray();
            foreach (var child in node.LookaheadChildren)
            {
                Observe(child, inputs);
            }
        }
    }

    private bool HasStaleBoundaryContent()
    {
        var snapshot = Snapshot;
        if (snapshot is null) return false;
        foreach (var boundary in _nativeProbes)
        {
            // Unplaced candidates can still influence selection. Hidden or
            // unmeasured alternatives have no destination content to recheck.
            var measure = snapshot.Results.GetValueOrDefault(boundary) ?? _unplaced?.GetValueOrDefault(boundary);
            if (boundary.IsVisible && measure != null && boundary.IsNativeContentStale(measure))
            {
                return true;
            }
        }
        return false;
    }

    private (long Revision, Control? Child)[] CaptureBoundaryInputs()
    {
        if (_nativeProbes.Count == 0)
        {
            return [];
        }
        var inputs = new (long, Control?)[_nativeProbes.Count];
        for (var i = 0; i < inputs.Length; ++i)
        {
            var boundary = _nativeProbes[i];
            inputs[i] = (boundary.InputRevision, boundary.Child);
        }
        return inputs;
    }

    private bool IsBuildStale((long Revision, Control? Child)[] inputs)
    {
        if (_buildInvalidated || _nativeProbes.Count != inputs.Length)
        {
            return true;
        }
        for (var i = 0; i < inputs.Length; i++)
        {
            var boundary = _nativeProbes[i];
            if (inputs[i].Revision != boundary.InputRevision || !ReferenceEquals(inputs[i].Child, boundary.Child))
            {
                return true;
            }
        }
        return false;
    }

    private void InputChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        var p = e.Property;
        if (p == Control.WidthProperty || p == Control.HeightProperty || p == Control.MinWidthProperty || p == Control.MaxWidthProperty ||
            p == Control.MinHeightProperty || p == Control.MaxHeightProperty || p == Control.MarginProperty || p == Control.IsVisibleProperty ||
            p == Control.HorizontalAlignmentProperty || p == Control.VerticalAlignmentProperty || p == Control.UseLayoutRoundingProperty ||
            p == Control.FlowDirectionProperty || p == Decorator.ChildProperty || p == ContentControl.ContentProperty || p == ContentControl.ContentTemplateProperty ||
            p == Avalonia.Controls.Primitives.TemplatedControl.TemplateProperty ||
            p == ContentControl.PaddingProperty || p == Decorator.PaddingProperty || p == ContentControl.BorderThicknessProperty ||
            p == ContentControl.HorizontalContentAlignmentProperty || p == ContentControl.VerticalContentAlignmentProperty ||
            sender is Control control && _observed.TryGetValue(control, out var inputs) && inputs.Contains(p))
        {
            InvalidateTargetLayout();
        }
    }

    private void ChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateTargetLayout();

    private void TargetInputChanged(object? sender, EventArgs e) => InvalidateTargetLayout();

    private void MotionFrameChanged(object? sender, EventArgs e)
    {
        Owner.VerifyAccess();
        foreach (var observer in _observed.Keys.OfType<ILookaheadMotionFrameObserver>())
        {
            observer.InvalidateMotionFrame();
        }
        InvalidateApproachPlacement();
    }

    /// <summary>
    /// Invalidates actual placement throughout this scope without invalidating target layout.
    /// Use when an approach sample changes descendant origins, even with unchanged local slots.
    /// Repeated requests before the next root arrange share one traversal. Requests during
    /// placement still invalidate the following pass; hosts must continue arranging descendants.
    /// </summary>
    public void InvalidateApproachPlacement()
    {
        Owner.VerifyAccess();
        if (_approachPlacementPending) return;
        _approachPlacementPending = true;
        ApproachInvalidationPassCount++;
        Owner.InvalidateArrange();
        foreach (var control in _observed.Keys)
        {
            control.InvalidateArrange();
        }
    }

    private void Unsubscribe()
    {
        MembershipEpoch++;
        _approachPlacementPending = false;
        foreach (var control in _observed.Keys)
        {
            control.PropertyChanged -= InputChanged;
            if (control is ILookaheadMotionFrameProvider motion) motion.MotionFrameChanged -= MotionFrameChanged;
            if (control is ILookaheadTargetInvalidationSource source)
                source.TargetMeasureInvalidated -= TargetInputChanged;
        }
        foreach (var collection in _collections) collection.CollectionChanged -= ChildrenChanged;
        _observed.Clear();
        _collections.Clear();
        _nativeProbes.Clear();
    }
}
