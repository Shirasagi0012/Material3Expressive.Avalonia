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

    private struct TrackerOperation
    {
        public int? RequestId;
        public int? CorrelationId;
        public bool WaitForIdle;

        public readonly bool CompletesOnChange(int requestId) => RequestId == requestId && !WaitForIdle;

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
        ScrollChangeSource source,
        bool completeOnIdle = false)
    {
        CompleteScrollOperation(ScrollingOperationResult.Interrupted);
        // ScrollViewer has no ScrollView operation owner, but its tracker animation still
        // needs to remain pending until idle (including across ValuesChanged callbacks).
        _scroll.WaitForIdle = isAnimated || completeOnIdle;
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
        ScrollChangeSource source,
        bool completeOnIdle = false)
    {
        CompleteZoomOperation(ScrollingOperationResult.Interrupted);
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
        _zoom.WaitForIdle = isAnimated || completeOnIdle;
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

    private void InterruptOperations()
    {
        CompleteScrollOperation(ScrollingOperationResult.Interrupted);
        CompleteZoomOperation(ScrollingOperationResult.Interrupted);
    }

    // Snapshot this before completion callbacks can start another operation. Even an
    // immediate replacement must wait for Idle when a tracker request is in flight.
    private bool InterruptOperationsForTrackerRequest()
    {
        var pending = _scroll.RequestId is not null || _zoom.RequestId is not null
            || _interactionState is ScrollingInteractionState.Inertia or ScrollingInteractionState.Animation;
        if (pending) InterruptOperations();
        return pending;
    }

    internal int SetOffsetFromOwner(Vector startingOffset, Vector offset, ScrollChangeSource source)
    {
        offset = ClampOffsetToEnabledAxes(offset);
        if (Offset.NearlyEquals(offset) || _interactionState is ScrollingInteractionState.Interaction)
            return ScrollView.NoCorrelationId;

        var completeOnIdle = InterruptOperationsForTrackerRequest();
        var correlationId = BeginScrollOperation(
            startingOffset,
            offset,
            isAnimated: false,
            source,
            completeOnIdle);
        if (_scrollViewOwner is { } owner && !owner.IsScrollOperationActive(correlationId))
            return correlationId;

        _changeSource = source;
        SetCurrentValue(OffsetProperty, offset);
        _scroll.RequestId = _requestId;
        if (_scroll.RequestId is null)
        {
            SynchronizeScrollViewOwner(source);
            Dispatcher.UIThread.Post(
                () => CompleteScrollOperation(ScrollingOperationResult.Completed),
                DispatcherPriority.Render);
        }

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
        if (Offset.NearlyEquals(offset) || _interactionState is ScrollingInteractionState.Interaction)
            return ScrollView.NoCorrelationId;

        var completeOnIdle = InterruptOperationsForTrackerRequest();
        var correlationId = BeginScrollOperation(
            startingOffset ?? Offset,
            offset,
            isAnimated,
            source,
            completeOnIdle);
        if (_scrollViewOwner is { } owner && !owner.IsScrollOperationActive(correlationId))
            return correlationId;

        _changeSource = source;

        if (_interactionTracker is null || GetCompositionVisual() is not { } visual)
        {
            SetCurrentValue(OffsetProperty, offset);
            SynchronizeScrollViewOwner(source);
            Dispatcher.UIThread.Post(
                () => CompleteScrollOperation(ScrollingOperationResult.Completed),
                DispatcherPriority.Render);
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
            || _interactionState is ScrollingInteractionState.Interaction)
            return ScrollView.NoCorrelationId;

        var resolvedCenterPoint = centerPoint ?? new Point(Viewport.Width * 0.5, Viewport.Height * 0.5);
        var completeOnIdle = InterruptOperationsForTrackerRequest();
        var correlationId = BeginZoomOperation(
            currentScale,
            newScale,
            resolvedCenterPoint,
            isAnimated,
            source,
            completeOnIdle);
        if (_scrollViewOwner is { } owner && !owner.IsZoomOperationActive(correlationId))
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

            SynchronizeScrollViewOwner(source);
            Dispatcher.UIThread.Post(
                () => CompleteZoomOperation(ScrollingOperationResult.Completed),
                DispatcherPriority.Render);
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
