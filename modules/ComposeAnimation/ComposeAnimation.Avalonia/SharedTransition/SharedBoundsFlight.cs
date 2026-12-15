using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

public partial class SharedBounds
{
    private readonly record struct Flight(SharedTransitionMotion Motion, Rect Bounds, long Generation,
        LookaheadContext? Context, long? TargetVersion);

    private Flight? _flight;
    internal bool Remeasures => ResizeMode == SharedBoundsResizeMode.RemeasureToBounds;
    internal bool IsTargetLayoutPending => Remeasures && Context?.IsTargetDirty == true;
    internal Rect? FlightBounds => _flight?.Bounds;

    internal void SetFlight(SharedTransitionMotion motion, Rect bounds)
    {
        if (!Remeasures)
        {
            return;
        }
        if (SharedHost == null || TopLevel.GetTopLevel(this) is not { } top || top != TopLevel.GetTopLevel(SharedHost))
        {
            throw new InvalidOperationException("SharedBounds requires a mounted endpoint in the same top level as its host.");
        }
        var context = Context;
        var version = context?.Snapshot?.Version;
        if (context != null && context.Snapshot?.Results.ContainsKey(this) != true)
        {
            // During an edit a running flight may continue displaying its last
            // committed generation. A new flight has no such destination.
            if (_flight is not { } active || active.Motion != motion || active.Context != context)
            {
                throw new InvalidOperationException("SharedBounds needs a complete target layout.");
            }
            version = active.TargetVersion;
        }
        var normalized = new Rect(bounds.TopLeft, new Size(Math.Max(0, bounds.Width), Math.Max(0, bounds.Height)));
        if (!double.IsFinite(normalized.X) || !double.IsFinite(normalized.Y) ||
            !double.IsFinite(normalized.Width) || !double.IsFinite(normalized.Height) ||
            !double.IsFinite(normalized.Right) || !double.IsFinite(normalized.Bottom))
        {
            throw new InvalidOperationException("Shared bounds must be finite.");
        }

        var prior = _flight;
        _flight = new Flight(motion, normalized, motion.Session.Generation, context, version);
        if (prior is { } current && current.Motion == motion && current.Bounds == normalized)
        {
            return;
        }
        if (prior?.Bounds.Size != normalized.Size)
        {
            InvalidateMeasure();
        }
        else
        {
            InvalidateArrange();
        }
        context?.InvalidateApproachPlacement();
    }

    internal void PrepareHandoff(SharedTransitionMotion motion)
    {
        // A longer fade can outlive the last size sample. A content change
        // constrained to that size may not have invalidated the outer request.
        if (_flight is { Context: null } native && native.Motion == motion)
        {
            InvalidateMeasure();
        }
    }

    internal void ClearFlight(SharedTransitionMotion motion)
    {
        if (_flight?.Motion != motion)
        {
            return;
        }
        _flight = null;
        InvalidateMeasure();
        Context?.InvalidateApproachPlacement();
    }

    internal bool IsFlightLayoutReady(SharedTransitionMotion motion, SharedTransitionHandoff? handoff = null)
    {
        if (!Remeasures)
        {
            return true;
        }
        if (_flight is not { } flight || flight.Motion != motion || motion.Session.IsClosed ||
            motion.Session.Generation != flight.Generation || Context != flight.Context ||
            Capture is not { IsMeasureValid: true, IsArrangeValid: true } capture || SharedHost == null)
        {
            return false;
        }
        // A sample can draw against the last target during a rebuild. Handoff
        // requires the new layout, even when its destination rectangle is equal.
        if (handoff != null && !IsFlightTargetCurrent(motion))
        {
            return false;
        }

        if (flight.Context == null)
        {
            if (!IsMeasureValid || !IsArrangeValid || Suppress is not { IsMeasureValid: true, IsArrangeValid: true } layer)
            {
                return false;
            }
            if (layer.Bounds == NativeSlot(flight.Bounds) && capture.Bounds.Size == flight.Bounds.Size)
            {
                return true;
            }
        }
        else if (SharedLayoutBounds.LookaheadTranslation(capture, SharedHost) is { } origin &&
            Math.Abs(origin.X - flight.Bounds.X) <= .000001 && Math.Abs(origin.Y - flight.Bounds.Y) <= .000001 &&
            Math.Abs(capture.Bounds.Width - flight.Bounds.Width) <= .000001 &&
            Math.Abs(capture.Bounds.Height - flight.Bounds.Height) <= .000001)
        {
            return true;
        }

        InvalidateArrange();
        flight.Context?.InvalidateApproachPlacement();
        return false;
    }

    internal bool IsFlightTargetCurrent(SharedTransitionMotion motion)
    {
        if (!Remeasures)
        {
            return true;
        }
        if (_flight is not { } flight || flight.Motion != motion || motion.Session.Generation != flight.Generation ||
            flight.Context != Context)
        {
            return false;
        }
        return flight.Context == null ||
            (!flight.Context.IsTargetDirty && flight.Context.Snapshot is { } snapshot &&
             snapshot.Version == flight.TargetVersion && snapshot.Results.ContainsKey(this));
    }

    private void FailFlight(Exception error)
    {
        SharedHost?.Scope?.ReportSessionError(error);
        _flight?.Motion.Session.Cancel(SharedSessionEndReason.Failed);
        InvalidateMeasure();
        InvalidateArrange();
    }
}
