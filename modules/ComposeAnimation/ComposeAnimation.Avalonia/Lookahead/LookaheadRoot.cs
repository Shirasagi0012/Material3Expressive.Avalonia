using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>
/// Owns one predictive layout tree. The root requires a finite viewport on both
/// axes and publishes a complete target before the live child layout runs.
/// </summary>
public sealed class LookaheadRoot : Decorator, ILookaheadPlacementHost
{
    internal LookaheadContext Context { get; }

    public LookaheadRoot()
    {
        Context = new LookaheadContext(this);
        LookaheadEnvironment.SetContext(this, Context);
    }

    /// <summary>Last complete target layout; null before layout or after target invalidation.</summary>
    public LookaheadLayoutSnapshot? Snapshot => Context.IsTargetDirty ? null : Context.Snapshot;
    /// <summary>Raised after a complete target measure/placement and before actual child layout.</summary>
    public event EventHandler<LookaheadTargetLayoutEventArgs> TargetLayoutUpdated
    {
        add => Lookahead.AddTargetLayoutUpdatedHandler(this, value);
        remove => Lookahead.RemoveTargetLayoutUpdatedHandler(this, value);
    }
    internal long ApproachInvalidationPassCount => Context.ApproachInvalidationPassCount;

    // An ongoing pass retains its generation if it schedules a rebuild. External callers
    // use Lookahead.TargetFor, which never exposes an invalidated generation.
    internal static LookaheadLayoutResult? TargetForCurrentPass(Control control)
        => LookaheadScope.FindContext(control)?.Snapshot?.Results.GetValueOrDefault(control);

    /// <summary>Invalidates the target after external layout-policy inputs change.</summary>
    public void InvalidateTargetLayout() => Context.InvalidateTargetLayout();
    /// <summary>Invalidates actual placement without invalidating target layout.</summary>
    public void InvalidateApproachArrange() => Context.InvalidateApproachPlacement();
    /// <summary>Compatibility alias for <see cref="Lookahead.TargetFor"/>.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static LookaheadLayoutResult? TargetFor(Control control) => Lookahead.TargetFor(control);
    /// <summary>Compatibility alias for <see cref="InvalidateApproachArrange"/>.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public void InvalidateApproachPlacement() => InvalidateApproachArrange();

    /// <summary>Synchronously moves existing content within this attached domain, preserving its motion.</summary>
    public void MoveContent(Control content, Action move) => Context.MoveContent(content, move);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (Context is null)
        {
            return;
        }
        if (change.Property == IsVisibleProperty && !IsVisible)
        {
            // An invisible root does not receive another measure pass in which
            // to retire destinations or cancel its participants' motion.
            Context.Suspend();
        }
        else if (change.Property == ChildProperty || change.Property == PaddingProperty ||
                 change.Property == IsVisibleProperty || change.Property == UseLayoutRoundingProperty)
        {
            Context.InvalidateTargetLayout();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Context.Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        try
        {
            Context.Detach();
        }
        finally
        {
            base.OnDetachedFromVisualTree(e);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => Context.Measure(availableSize);

    protected override Size ArrangeOverride(Size finalSize) => Context.Arrange(finalSize);
}
