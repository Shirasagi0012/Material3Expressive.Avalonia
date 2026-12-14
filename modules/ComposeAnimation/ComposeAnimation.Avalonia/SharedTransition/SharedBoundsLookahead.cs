using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ComposeAnimation;

public partial class SharedBounds : ILookaheadLayoutNode, ILookaheadPlacementHost, ILookaheadApproach
{
    private LookaheadContext? Context => LookaheadScope.FindParticipatingContext(this);
    internal bool SharesPrediction(SharedBounds ancestor) =>
        Context is { } context && context == ancestor.Context;

    private void ValidateLookahead()
    {
        ValidateCoordinateChain();
        if (!ReferenceEquals(Template, DefaultSharedTemplate) || !CanPassConstraints || Content is not ILookaheadLayoutNode)
        {
            throw new NotSupportedException("SharedBounds in a LookaheadRoot requires its default template, direct predictive Control content, " +
                "stretch content alignment, and no ContentTemplate/Padding/BorderThickness. Put ordinary content inside a LookaheadBoundary.");
        }
    }

    private void ValidateCoordinateChain()
    {
        for (Visual? visual = this; visual is not null && visual != Context?.Owner; visual = visual.GetVisualParent())
        {
            if (visual.HasMirrorTransform || visual.RenderTransform?.Value is { } transform && transform != Matrix.Identity)
            {
                throw new NotSupportedException("SharedBounds lookahead requires layout translations between the endpoint and its coordinate reference.");
            }
        }
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => Content is Control child ? [child] : [];

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
    {
        ValidateLookahead();
        return constraints.Constrain(builder.Measure((Control)Content!, constraints));
    }

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds) =>
        builder.Place((Control)Content!, bounds);

    private Size MeasurePredictedContent(LayoutConstraints constraints)
    {
        ValidateLookahead();
        var target = LookaheadRoot.TargetForCurrentPass(this) ??
            throw new InvalidOperationException("SharedBounds needs a complete target layout.");
        var requested = _flight is { } sample ? LayoutConstraints.Fixed(sample.Bounds.Size) : target.Constraints;
        ConstrainedMeasure.Measure(Suppress!, requested);
        return constraints.Constrain(target.MeasuredSize);
    }

    private Size ArrangePredictedContent(LookaheadContext root, Size finalSize)
    {
        ValidateCoordinateChain();
        var slot = new Rect(finalSize);
        if (_flight is { } flight)
        {
            var rootOrigin = SharedLayoutBounds.LookaheadTranslation(root.Owner, SharedHost!)
                ?? throw new InvalidOperationException("SharedBounds lost its host coordinate space.");
            var origin = LookaheadPlacement.RootPosition(this);
            slot = new Rect(flight.Bounds.TopLeft - new Vector(rootOrigin.X + origin.X, rootOrigin.Y + origin.Y), flight.Bounds.Size);
        }
        LookaheadPlacement.ArrangeChild(this, Suppress!, slot);
        return finalSize;
    }

    private Rect? ReadPredictedBounds(LookaheadContext root)
    {
        if (SharedHost == null || root.IsTargetDirty || !root.Owner.IsMeasureValid || !root.Owner.IsArrangeValid ||
            !LookaheadCoordinates.TryGetTargetBounds(this, out var target))
        {
            return null;
        }
        ValidateCoordinateChain();
        var origin = SharedLayoutBounds.LookaheadTranslation(root.Owner, SharedHost);
        if (origin == null)
        {
            return null;
        }
        return SharedLayoutBounds.Valid(target.Translate((Vector)origin.Value));
    }

    void ILookaheadApproach.ResetApproach() => _flight?.Motion.Session.Cancel(SharedSessionEndReason.Cancelled);
}
