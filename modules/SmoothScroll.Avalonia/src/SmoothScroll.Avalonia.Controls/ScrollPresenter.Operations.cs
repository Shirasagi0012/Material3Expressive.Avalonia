using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Threading;
using Avalonia.Utilities;

namespace SmoothScroll.Avalonia.Controls;

public partial class ScrollPresenter
{
    // ScrollView owns event correlation, while the compositing tracker has its own request IDs.
    // A ScrollViewer can have a pending tracker request without a ScrollView operation.
    private TrackerOperation _scroll;
    private TrackerOperation _zoom;
    private bool _stoppingNavigation;
    private bool HasActiveTrackerRequest => _scroll.RequestId is not null || _zoom.RequestId is not null;

    private struct TrackerOperation
    {
        public int? RequestId;
        public int? CorrelationId;
        public bool IsAnimated;

        public readonly bool CompletesOnChange(int requestId, bool userInput) =>
            !IsAnimated && (RequestId is null ? userInput : RequestId == requestId);

        public readonly ScrollingOperationResult ResultOnIdle(int requestId) =>
            RequestId is null || RequestId == requestId ? ScrollingOperationResult.Completed : ScrollingOperationResult.Interrupted;

        public int Reset()
        {
            var correlationId = CorrelationId ?? ScrollView.NoCorrelationId;
            this = default; // Clear before raising completion events, which can navigate again.
            return correlationId;
        }
    }

    private int BeginScrollOperation(
        Vector startingOffset,
        Vector targetOffset,
        bool isAnimated,
        ScrollChangeSource source)
    {
        // ScrollViewer has no ScrollView operation owner, but its tracker animation still
        // needs to remain pending until idle (including across ValuesChanged callbacks).
        _scroll.IsAnimated = isAnimated;
        if (_scrollViewOwner is not { } owner)
            return ScrollView.NoCorrelationId;

        var correlationId = owner.BeginScrollOperation(
            startingOffset,
            targetOffset,
            isAnimated,
            source);
        if (!owner.IsScrollOperationActive(correlationId))
            return correlationId;

        _scroll.CorrelationId = correlationId;
        return correlationId;
    }

    private int BeginZoomOperation(
        double startingZoomFactor,
        double targetZoomFactor,
        Point? centerPoint,
        bool isAnimated,
        ScrollChangeSource source)
    {
        if (_scrollViewOwner is not { } owner)
            return ScrollView.NoCorrelationId;

        var correlationId = owner.BeginZoomOperation(
            startingZoomFactor,
            targetZoomFactor,
            centerPoint,
            isAnimated,
            source);
        if (!owner.IsZoomOperationActive(correlationId))
            return correlationId;

        _zoom.CorrelationId = correlationId;
        _zoom.IsAnimated = isAnimated;
        return correlationId;
    }

    private void EnsureUserScrollOperation(Vector startingOffset, Vector targetOffset)
    {
        if (_scroll.CorrelationId is not null)
            return;

        _ = BeginScrollOperation(
            startingOffset,
            targetOffset,
            isAnimated: false,
            ScrollChangeSource.User);
    }

    private void EnsureUserZoomOperation(double startingZoomFactor, double targetZoomFactor)
    {
        if (_zoom.CorrelationId is not null)
            return;

        var center = new Point(Viewport.Width * 0.5, Viewport.Height * 0.5);
        _ = BeginZoomOperation(
            startingZoomFactor,
            targetZoomFactor,
            center,
            isAnimated: false,
            ScrollChangeSource.User);
    }

    private void CompleteScrollOperation(ScrollingOperationResult result)
    {
        var correlationId = _scroll.Reset();
        _scrollViewOwner?.CompleteScrollOperation(correlationId, result);
    }

    private void CompleteZoomOperation(ScrollingOperationResult result)
    {
        var correlationId = _zoom.Reset();
        _scrollViewOwner?.CompleteZoomOperation(correlationId, result);
    }

    private void PublishImmediateChange(ScrollView? owner, int correlationId, ScrollChangeSource source)
    {
        if (owner is null || owner != _scrollViewOwner) return;
        SynchronizeScrollViewOwner(source);
        // Before the first composition visual, the presenter itself supplies
        // completion. Both axes share a counter, but each view starts at 1.
        Dispatcher.Post(() =>
        {
            if (_scrollViewOwner != owner) return;
            if (_scroll.CorrelationId == correlationId)
                CompleteScrollOperation(ScrollingOperationResult.Completed);
            else if (_zoom.CorrelationId == correlationId)
                CompleteZoomOperation(ScrollingOperationResult.Completed);
        }, DispatcherPriority.Render);
    }

    // During Starting, the view already owns the ID but the presenter
    // hasn't returned from Begin yet. Teardown must include that ID too.
    private void StopNavigation()
    {
        if (_stoppingNavigation) return;
        _stoppingNavigation = true;
        try
        {
            var owner = _scrollViewOwner;
            _changeSource = ScrollChangeSource.Layout;
            InterruptOperations();
            owner?.UpdateInteractionState(ScrollingInteractionState.Idle);
        }
        finally { _stoppingNavigation = false; }
    }

    private void InterruptOperations()
    {
        _scroll = _zoom = default;
        _scrollViewOwner?.InterruptOperations();
    }

    private void CompleteOnIdle(int requestId)
    {
        var scrollResult = _scroll.ResultOnIdle(requestId);
        var zoomResult = _zoom.ResultOnIdle(requestId);
        var scrollId = _scroll.Reset();
        var zoomId = _zoom.Reset();
        _interactionState = ScrollingInteractionState.Idle;
        _changeSource = ScrollChangeSource.Layout;
        _scrollViewOwner?.CompleteOperations(scrollId, zoomId, scrollResult, zoomResult, enterIdle: true);
    }

    private bool PrepareNavigation(bool zoom)
    {
        if (_stoppingNavigation || _interactionState is ScrollingInteractionState.Interaction) return false;
        var tracker = _interactionTracker;
        var owner = _scrollViewOwner;
        // A tracker has one destination even while the view is still raising
        // Starting. Without a tracker the two immediate axes are independent.
        if (tracker is not null)
            InterruptOperations();
        else if (zoom)
            CompleteZoomOperation(ScrollingOperationResult.Interrupted);
        else
            CompleteScrollOperation(ScrollingOperationResult.Interrupted);

        // An interruption handler may have closed the window or navigated
        // again. This outer request has not yet raised Starting.
        return tracker == _interactionTracker && owner == _scrollViewOwner
            && !HasActiveTrackerRequest && (zoom ? _zoom : _scroll).CorrelationId is null;
    }

    internal int SetOffsetFromOwner(Vector startingOffset, Vector offset, ScrollChangeSource source)
    {
        offset = ClampOffsetToEnabledAxes(offset);
        if (Offset.NearlyEquals(offset) || !PrepareNavigation(zoom: false))
            return ScrollView.NoCorrelationId;

        var owner = _scrollViewOwner;
        var correlationId = BeginScrollOperation(
            startingOffset,
            offset,
            isAnimated: false,
            source);
        if (_scrollViewOwner != owner || owner is not null && !owner.IsScrollOperationActive(correlationId))
            return correlationId;

        _changeSource = source;
        SetCurrentValue(OffsetProperty, offset);
        if (_scrollViewOwner != owner || _scroll.CorrelationId != correlationId)
            return correlationId;
        _scroll.RequestId = _requestId;
        if (_scroll.RequestId is null)
            PublishImmediateChange(owner, correlationId, source);

        return correlationId;
    }

    /// <summary>
    /// Scrolls to a logical content offset.
    /// </summary>
    /// <param name="offset">The requested logical offset.</param>
    /// <param name="isAnimated"><see langword="true"/> to animate the transition.</param>
    /// <returns>
    /// The attached <see cref="ScrollView"/> operation identifier, or <see cref="ScrollView.NoCorrelationId"/>
    /// when no ScrollView operation is created.
    /// </returns>
    /// <remarks>
    /// Public calls are reported to an attached <see cref="ScrollView"/> as
    /// <see cref="ScrollChangeSource.Programmatic"/> changes.
    /// </remarks>
    public int ScrollTo(Vector offset, bool isAnimated = false) =>
        ScrollTo(offset, isAnimated, ScrollChangeSource.Programmatic);

    internal int ScrollTo(
        Vector offset,
        bool isAnimated,
        ScrollChangeSource source,
        Vector? startingOffset = null)
    {
        offset = ClampOffsetToEnabledAxes(offset);
        if (Offset.NearlyEquals(offset) || !PrepareNavigation(zoom: false))
            return ScrollView.NoCorrelationId;

        var owner = _scrollViewOwner;
        var correlationId = BeginScrollOperation(
            startingOffset ?? Offset,
            offset,
            isAnimated,
            source);
        if (_scrollViewOwner != owner || owner is not null && !owner.IsScrollOperationActive(correlationId))
            return correlationId;

        _changeSource = source;

        if (_interactionTracker is null || GetCompositionVisual() is not { } visual)
        {
            SetCurrentValue(OffsetProperty, offset);
            PublishImmediateChange(owner, correlationId, source);
            return correlationId;
        }

        var trackerPosition = ToTrackerPosition(offset, CalculateScrollableArea(ZoomFactor));
        _trackerPosition = trackerPosition;
        var position = new Vector3D(trackerPosition.X, trackerPosition.Y, 0);

        if (isAnimated)
        {
            var animation = visual.Compositor.CreateVector3DKeyFrameAnimation();
            animation.Duration = TimeSpan.FromMilliseconds(300);
            animation.InsertKeyFrame(1, position, new CircularEaseOut());
            _scroll.RequestId = _interactionTracker.TryUpdatePositionWithAnimation(animation);
        }
        else
        {
            _scroll.RequestId = _interactionTracker.TryUpdatePosition(position);
            InvalidateArrange();
        }

        _requestId = _scroll.RequestId;
        return correlationId;
    }

    private Vector ClampOffsetToEnabledAxes(Vector offset)
    {
        var scrollableArea = CalculateScrollableArea(ZoomFactor);
        var canScrollHorizontally = CanScrollHorizontally(
            scrollableArea.MaxPosition.X > scrollableArea.MinPosition.X);
        var canScrollVertically = CanScrollVertically(
            scrollableArea.MaxPosition.Y > scrollableArea.MinPosition.Y);
        return new(
            canScrollHorizontally ? offset.X : 0,
            canScrollVertically ? offset.Y : 0);
    }

    /// <summary>
    /// Resolves whether the horizontal axis accepts scrolling requests.
    /// </summary>
    protected virtual bool CanScrollHorizontally(bool hasScrollableRange) =>
        ScrollView.CanScroll(HorizontalScrollMode, hasScrollableRange);

    /// <summary>
    /// Resolves whether the vertical axis accepts scrolling requests.
    /// </summary>
    protected virtual bool CanScrollVertically(bool hasScrollableRange) =>
        ScrollView.CanScroll(VerticalScrollMode, hasScrollableRange);

    /// <summary>
    /// Changes the zoom factor by an additive amount.
    /// </summary>
    /// <param name="zoomFactorDelta">The amount added to the current zoom factor.</param>
    /// <param name="isAnimated"><see langword="true"/> to animate the transition.</param>
    /// <returns>The attached <see cref="ScrollView"/> operation identifier, or <see cref="ScrollView.NoCorrelationId"/>.</returns>
    public int ZoomBy(double zoomFactorDelta, bool isAnimated = true) =>
        ZoomBy(zoomFactorDelta, centerPoint: null, isAnimated: isAnimated);

    /// <summary>
    /// Changes the zoom factor by an additive amount around a viewport-relative point.
    /// </summary>
    /// <param name="zoomFactorDelta">The amount added to the current zoom factor.</param>
    /// <param name="centerPoint">
    /// The viewport-relative point that remains visually stationary, or <see langword="null"/> to use the viewport center.
    /// </param>
    /// <param name="isAnimated"><see langword="true"/> to animate the transition.</param>
    /// <returns>The attached <see cref="ScrollView"/> operation identifier, or <see cref="ScrollView.NoCorrelationId"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="centerPoint"/> contains a non-finite coordinate.
    /// </exception>
    public int ZoomBy(double zoomFactorDelta, Point? centerPoint, bool isAnimated = true)
    {
        ScrollGeometry.ValidateZoomCenter(centerPoint);
        var currentScale = _interactionTracker?.Scale ?? ZoomFactor;
        return ZoomTo(
            currentScale + zoomFactorDelta,
            centerPoint,
            isAnimated);
    }

    /// <summary>
    /// Changes the zoom factor to an absolute value.
    /// </summary>
    /// <param name="zoomFactor">The requested zoom factor.</param>
    /// <param name="isAnimated"><see langword="true"/> to animate the transition.</param>
    /// <returns>The attached <see cref="ScrollView"/> operation identifier, or <see cref="ScrollView.NoCorrelationId"/>.</returns>
    /// <remarks>
    /// Public calls are reported to an attached <see cref="ScrollView"/> as
    /// <see cref="ScrollChangeSource.Programmatic"/> changes.
    /// </remarks>
    public int ZoomTo(double zoomFactor, bool isAnimated = true) =>
        ZoomTo(
            zoomFactor,
            centerPoint: null,
            isAnimated: isAnimated,
            source: ScrollChangeSource.Programmatic);

    /// <summary>
    /// Changes the zoom factor to an absolute value around a viewport-relative point.
    /// </summary>
    /// <param name="zoomFactor">The requested zoom factor.</param>
    /// <param name="centerPoint">
    /// The viewport-relative point that remains visually stationary, or <see langword="null"/> to use the viewport center.
    /// </param>
    /// <param name="isAnimated"><see langword="true"/> to animate the transition.</param>
    /// <returns>The attached <see cref="ScrollView"/> operation identifier, or <see cref="ScrollView.NoCorrelationId"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="centerPoint"/> contains a non-finite coordinate.
    /// </exception>
    public int ZoomTo(double zoomFactor, Point? centerPoint, bool isAnimated = true) =>
        ZoomTo(
            zoomFactor,
            centerPoint,
            isAnimated,
            source: ScrollChangeSource.Programmatic);

    internal int ZoomTo(
        double zoomFactor,
        Point? centerPoint,
        bool isAnimated,
        ScrollChangeSource source)
    {
        ScrollGeometry.ValidateZoomCenter(centerPoint);
        var minimumScale = _interactionTracker?.MinScale ?? MinZoomFactor;
        var maximumScale = _interactionTracker?.MaxScale ?? MaxZoomFactor;
        var newScale = Math.Clamp(zoomFactor, minimumScale, maximumScale);
        var currentScale = _interactionTracker?.Scale ?? ZoomFactor;
        if (MathUtilities.AreClose(currentScale, newScale)
            || !PrepareNavigation(zoom: true))
            return ScrollView.NoCorrelationId;

        var resolvedCenterPoint = centerPoint ?? new Point(Viewport.Width * 0.5, Viewport.Height * 0.5);
        var owner = _scrollViewOwner;
        var correlationId = BeginZoomOperation(
            currentScale,
            newScale,
            resolvedCenterPoint,
            isAnimated,
            source);
        if (_scrollViewOwner != owner || owner is not null && !owner.IsZoomOperationActive(correlationId))
            return correlationId;

        var visual = GetCompositionVisual();
        if (_interactionTracker is null || visual is null)
        {
            try
            {
                _compositionUpdate = true;
                SetCurrentValue(ZoomFactorProperty, newScale);
            }
            finally
            {
                _compositionUpdate = false;
            }

            PublishImmediateChange(owner, correlationId, source);
            return correlationId;
        }

        var zoomCenter = new Vector3D(resolvedCenterPoint.X, resolvedCenterPoint.Y, 0);
        _changeSource = source;

        if (isAnimated)
        {
            var compositor = visual.Compositor;
            var animation = compositor.CreateDoubleKeyFrameAnimation();
            animation.Duration = TimeSpan.FromMilliseconds(300);
            animation.InsertKeyFrame(1.0f, newScale, new CircularEaseOut());
            _zoom.RequestId = _interactionTracker.TryUpdateScaleWithAnimation(animation, zoomCenter);
        }
        else
        {
            _zoom.RequestId = _interactionTracker.TryUpdateScale(newScale, zoomCenter);
        }

        _requestId = _zoom.RequestId;
        return correlationId;
    }
}
