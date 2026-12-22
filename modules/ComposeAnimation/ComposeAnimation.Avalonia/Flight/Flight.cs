using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Coordinates one or more A-to-B visual connections on a shared progress timeline without Lookahead layout.
/// Each endpoint can independently run <see cref="Live(Control)"/> in place or as a static
/// <see cref="Snapshot(Control, double?)"/> in the overlay, while explicit shuttles control every frame.
/// </summary>
public sealed class Flight : IDisposable
{
    private static readonly DoubleConverter ProgressConverter = new();

    private readonly Control _host;
    private readonly Panel? _explicitOverlay;
    private readonly List<Connection> _connections = [];
    private readonly List<Func<FlightAlongsideContext, Action<double>>> _alongside = [];
    private Action<double>[] _alongsideSamplers = [];
    private readonly HashSet<Control> _registeredEndpoints = new(ReferenceEqualityComparer.Instance);
    private readonly List<FlightOverlayLayer> _overlayLayers = [];
    private readonly List<FlightLayer> _allLayers = [];
    private (FlightSnapshotVisual? A, FlightSnapshotVisual? B)[] _snapshots = [];

    private AnimationChildScope? _scope;
    private IDisposable? _scopeCleanup;
    private FlightPropertyScope? _propertyScope;
    private FlightOverlayHost? _overlayHost;
    private Animatable<double>? _animatable;

    private Task? _prepareTask;
    private bool _prepared;
    private bool _disposed;
    private bool _boundsDirty;
    private bool _layoutSubscribed;
    private bool _animatableNeedsSync;
    private double _progressValue;
    private int _nextOverlayZIndex;
    private int _requestId;
    private int _driverGeneration;

    private Flight(Control host, double initialProgress, Panel? overlay)
    {
        _host = host;
        _explicitOverlay = overlay;
        _progressValue = initialProgress;
    }

    /// <summary>
    /// Creates a new <see cref="Flight"/> session anchored to <paramref name="host"/>'s coordinate
    /// space and animation scope. An overlay is mounted lazily only when snapshots or
    /// <see cref="FlightContext.AddOverlay"/> controls are used.
    /// </summary>
    /// <param name="host">Coordinate and scope host control (must be attached to a TopLevel when prepared).</param>
    /// <param name="overlay">
    /// Optional explicit <see cref="Panel"/> to host snapshots and temporary overlay controls (useful
    /// when interleaving Z-order between sibling layers). When null, the host's <see cref="Avalonia.Controls.Primitives.AdornerLayer"/> is used.
    /// </param>
    public static Flight Create(Control host, Panel? overlay = null)
        => Create(host, initialProgress: 0, overlay);

    /// <summary>
    /// Creates a session whose first sample and playback start at the given progress.
    /// Use 1 to return from B to A after disposing the opening session.
    /// </summary>
    /// <param name="host">Coordinate and animation scope host.</param>
    /// <param name="initialProgress">Initial timeline position. Finite values are clamped to [0, 1].</param>
    /// <param name="overlay">Optional panel for snapshots and temporary controls.</param>
    public static Flight Create(Control host, double initialProgress, Panel? overlay = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.VerifyAccess();
        return new Flight(host, NormalizeProgress(initialProgress, nameof(initialProgress)), overlay);
    }

    /// <summary>Creates a live endpoint that animates <paramref name="control"/> in place.</summary>
    public static FlightEndpoint Live(Control control)
        => new(control, FlightEndpointMode.Live, rasterScale: null);

    /// <summary>
    /// Creates a snapshot endpoint that captures <paramref name="control"/> once during preparation
    /// into a bitmap placed in the overlay, while temporarily hiding the in-place control and keeping its layout.
    /// </summary>
    public static FlightEndpoint Snapshot(Control control, double? rasterScale = null)
        => new(control, FlightEndpointMode.Snapshot, rasterScale);

    /// <summary>
    /// Linearly interpolates all four edges between <paramref name="from"/> and <paramref name="to"/>.
    /// Allows extrapolation for spring overshoot while clamping negative width or height to zero.
    /// </summary>
    public static Rect Lerp(Rect from, Rect to, double progress)
        => FlightGeometry.LerpRect(from, to, progress);

    internal Control Host => _host;

    /// <summary>Shared linear timeline position in [0, 1], with A at 0 and B at 1.</summary>
    public double Progress
    {
        get
        {
            _host.VerifyAccess();
            return _progressValue;
        }
    }

    /// <summary>Whether <see cref="PrepareAsync"/> has completed successfully and the session is active.</summary>
    public bool IsPrepared
    {
        get
        {
            _host.VerifyAccess();
            return _prepared && !_disposed;
        }
    }

    /// <summary>Whether an <see cref="AnimateToAsync"/> run is currently driving progress.</summary>
    public bool IsRunning
    {
        get
        {
            _host.VerifyAccess();
            return !_disposed && _animatable is { IsRunning: true };
        }
    }

    /// <summary>
    /// Connects endpoints <paramref name="a"/> and <paramref name="b"/> with a per-frame shuttle
    /// callback. Must be called before <see cref="PrepareAsync"/> or playback.
    /// </summary>
    public void Connect(FlightEndpoint a, FlightEndpoint b, Action<FlightFrame> shuttle)
    {
        ArgumentNullException.ThrowIfNull(shuttle);
        Connect(a, b, new FlightShuttle(shuttle));
    }

    /// <summary>
    /// Connects endpoints <paramref name="a"/> and <paramref name="b"/> with an explicit
    /// <paramref name="shuttle"/>. Must be called before <see cref="PrepareAsync"/> or playback.
    /// </summary>
    public void Connect(FlightEndpoint a, FlightEndpoint b, FlightShuttle shuttle)
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_prepared || _prepareTask is not null)
            throw new InvalidOperationException("Cannot call Connect after Flight preparation has started.");
        if (!a.IsValid)
            throw new ArgumentException("Endpoint A is not initialized.", nameof(a));
        if (!b.IsValid)
            throw new ArgumentException("Endpoint B is not initialized.", nameof(b));
        if (shuttle.IsEmpty)
            throw new ArgumentException("A shuttle must be specified for every Flight connection.", nameof(shuttle));
        if (ReferenceEquals(a.Control, b.Control))
            throw new ArgumentException("Endpoints A and B must refer to distinct controls.", nameof(b));
        if (_registeredEndpoints.Contains(a.Control))
            throw new InvalidOperationException($"Control '{a.Control.GetType().Name}' is already registered in this Flight.");
        if (_registeredEndpoints.Contains(b.Control))
            throw new InvalidOperationException($"Control '{b.Control.GetType().Name}' is already registered in this Flight.");

        _registeredEndpoints.Add(a.Control);
        _registeredEndpoints.Add(b.Control);
        _connections.Add(new Connection(a, b, shuttle));
    }

    /// <summary>
    /// Registers animation of unpaired visuals before preparation starts. Each preparation runs
    /// <paramref name="setup"/> once. Its sampler receives the same linear progress in [0, 1] as the
    /// shuttles, including the initial frame, seeks and reversals.
    /// </summary>
    public void Alongside(Func<FlightAlongsideContext, Action<double>> setup)
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(setup);
        if (_prepared || _prepareTask is not null)
            throw new InvalidOperationException("Cannot call Alongside after Flight preparation has started.");
        _alongside.Add(setup);
    }

    /// <summary>
    /// Waits for valid layout, measures baseline geometry, captures required snapshots, runs each
    /// shuttle's one-time setup, and applies the initial frame at current <see cref="Progress"/>.
    /// </summary>
    public Task PrepareAsync(CancellationToken cancellationToken = default)
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_prepared) return Task.CompletedTask;

        if (_prepareTask is { } existing)
            return cancellationToken.CanBeCanceled ? existing.WaitAsync(cancellationToken) : existing;

        // Layout, setup and the first commit can all reenter PrepareAsync synchronously.
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _prepareTask = completion.Task;
        _ = PrepareCoreAsync(completion, cancellationToken);
        return completion.Task;
    }

    /// <summary>
    /// Clamps finite <paramref name="progress"/> to [0, 1] and samples the frame synchronously,
    /// stopping any active <see cref="AnimateToAsync"/> run (which reports <see cref="AnimationEndReason.Interrupted"/>).
    /// </summary>
    public void Seek(double progress)
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        progress = NormalizeProgress(progress, nameof(progress));
        if (!_prepared)
            throw new InvalidOperationException("Call PrepareAsync() before Seek().");

        _requestId++;
        if (_animatable is { IsRunning: true } running)
        {
            _driverGeneration++;
            running.Stop();
            _animatable = null;
            _animatableNeedsSync = false;
        }
        else if (_animatable is not null)
        {
            _animatableNeedsSync = true;
        }

        _progressValue = progress;
        SampleFrameOrCleanup(progress);
    }

    /// <summary>
    /// Plays linearly to <paramref name="targetProgress"/>, clamped to [0, 1].
    /// <paramref name="duration"/> is the nonnegative duration of a full traversal.
    /// A partial run takes that duration times the distance from the current progress.
    /// Automatically prepares the session and interrupts any previous run with
    /// <see cref="AnimationEndReason.Interrupted"/>.
    /// </summary>
    public Task<AnimationEndReason> AnimateToAsync(
        double targetProgress,
        TimeSpan duration,
        CancellationToken cancellationToken = default)
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        targetProgress = NormalizeProgress(targetProgress, nameof(targetProgress));
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        var myRequestId = ++_requestId;
        return AnimateToCoreAsync(myRequestId, targetProgress, duration, cancellationToken);
    }

    /// <summary>Stops any active playback in place without reverting the current visual frame.</summary>
    public void Stop()
    {
        _host.VerifyAccess();
        if (_disposed) return;

        _requestId++;
        _animatable?.Stop();
    }

    /// <summary>Re-measures resting endpoint bounds immediately and re-samples the current frame.</summary>
    public void RefreshBounds()
    {
        _host.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_prepared)
            throw new InvalidOperationException("Call PrepareAsync() before RefreshBounds().");

        _boundsDirty = false;
        RefreshBoundsCore();
        SampleFrameOrCleanup(_progressValue);
    }

    /// <summary>
    /// Ends any active playback, removes overlay controls, disposes snapshot bitmaps, revokes all
    /// Animation-priority property contributions, and unsubscribes listeners. Safe to call repeatedly.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _host.VerifyAccess();
        _disposed = true;
        _requestId++;
        _driverGeneration++;

        CleanupResources();
    }

    internal FlightOverlayLayer AddOverlayInternal(Control control, Size? size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var overlayHost = _overlayHost!;
        var propertyScope = _propertyScope!;
        var zIndex = _nextOverlayZIndex++;

        overlayHost.AddItem(control, size, zIndex);
        var opacitySlot = propertyScope.AddOpacity(control);
        var transformSlot = propertyScope.AcquireHostTransform(control);

        var layer = new FlightOverlayLayer(control, size, opacitySlot, transformSlot, overlayHost, zIndex);
        _overlayLayers.Add(layer);
        _allLayers.Add(layer);
        return layer;
    }

    internal FlightPropertyHandle<T> AcquirePropertyInternal<T>(Control target, StyledProperty<T> property)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var slot = _propertyScope!.AcquireProperty(target, property);
        return new FlightPropertyHandle<T>(slot);
    }

    internal Rect MeasureBoundsInternal(Visual visual)
    {
        if (!FlightGeometry.TryMeasureResting(
                visual,
                _host,
                _propertyScope,
                skipVisualOwnTransform: false,
                out var geometry))
        {
            throw new InvalidOperationException(
                $"Visual '{visual.GetType().Name}' cannot be mapped to Flight host '{_host.GetType().Name}'.");
        }

        return geometry.HostBounds;
    }

    private async Task PrepareCoreAsync(TaskCompletionSource completion, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var topLevel = TopLevel.GetTopLevel(_host) ??
                throw new InvalidOperationException(
                    $"Flight host '{_host.GetType().Name}' must be attached to a TopLevel before preparation.");

            if (_explicitOverlay is not null && !ReferenceEquals(TopLevel.GetTopLevel(_explicitOverlay), topLevel))
            {
                throw new InvalidOperationException(
                    "Explicit Flight overlay panel must be attached to the same TopLevel as the host.");
            }

            // Wait for layout readiness if any endpoint is newly mounted or pending arrange.
            await WaitForLayoutReadyAsync(topLevel, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(_disposed, this);

            ValidateNoNestedLiveEndpoints();

            _scope = AnimationScope.CreateAttachment(_host, "Flight");
            _scopeCleanup = _scope.RegisterResource(OnScopeEnded);
            _propertyScope = new FlightPropertyScope();
            _overlayHost = new FlightOverlayHost(_host, _explicitOverlay, _propertyScope);

            // Step 1: Measure baseline geometry of every endpoint before mutating any visual property.
            var geometries = new (FlightRestingGeometry A, FlightRestingGeometry B)[_connections.Count];
            for (var i = 0; i < _connections.Count; i++)
            {
                var conn = _connections[i];
                geometries[i] = (
                    MeasureEndpointRestingOrThrow(conn.EndpointA.Control),
                    MeasureEndpointRestingOrThrow(conn.EndpointB.Control));
            }

            // Step 2: Capture all required snapshots BEFORE suppressing any source control's Opacity.
            var snapshots = _snapshots = new (FlightSnapshotVisual? A, FlightSnapshotVisual? B)[_connections.Count];
            for (var i = 0; i < _connections.Count; i++)
            {
                var conn = _connections[i];
                snapshots[i].A = Capture(conn.EndpointA);
                snapshots[i].B = Capture(conn.EndpointB);
            }

            FlightSnapshotVisual? Capture(FlightEndpoint endpoint)
            {
                if (endpoint.Mode == FlightEndpointMode.Live) return null;
                var snapshot = FlightSnapshot.Capture(endpoint.Control, topLevel, endpoint.RasterScale);
                // Render can invoke application code before the caller can register the bitmap.
                if (_disposed)
                {
                    snapshot.Dispose();
                    throw new ObjectDisposedException(nameof(Flight));
                }
                return snapshot;
            }

            // Step 3: Mount snapshots and acquire Animation-priority property slots.
            for (var i = 0; i < _connections.Count; i++)
            {
                var conn = _connections[i];
                var (geomA, geomB) = geometries[i];
                var (snapA, snapB) = snapshots[i];

                conn.LayerA = CreateEndpointLayer(conn.EndpointA, geomA, snapA);
                conn.LayerB = CreateEndpointLayer(conn.EndpointB, geomB, snapB);
                _allLayers.Add(conn.LayerA);
                _allLayers.Add(conn.LayerB);
            }

            // Step 4: Run one-time setup callbacks for each shuttle.
            for (var i = 0; i < _connections.Count; i++)
            {
                var conn = _connections[i];
                var context = new FlightContext(this, conn.LayerA!, conn.LayerB!);
                try
                {
                    var sampler = conn.Shuttle.Prepare(context);
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    conn.Sampler = sampler;
                }
                finally
                {
                    context.Seal();
                }
            }

            // All endpoints and temporary overlays are now reserved for the shuttles.
            if (_alongside.Count > 0)
            {
                var transformsBeforeAlongside = _propertyScope.TransformCount;
                _alongsideSamplers = new Action<double>[_alongside.Count];
                for (var i = 0; i < _alongside.Count; i++)
                {
                    var context = new FlightAlongsideContext(_propertyScope);
                    try
                    {
                        var sampler = _alongside[i](context);
                        ObjectDisposedException.ThrowIf(_disposed, this);
                        _alongsideSamplers[i] = sampler ??
                            throw new InvalidOperationException("Alongside setup callback returned null.");
                    }
                    finally
                    {
                        context.Seal();
                    }
                }

                // Refresh resting geometries if Alongside claimed any ancestor transforms so frame 0
                // excludes previously committed transforms just like RefreshBounds and MeasureBounds.
                if (_propertyScope.TransformCount > transformsBeforeAlongside)
                    RefreshEndpointGeometries(preserveLiveLayoutSize: false);
            }

            // Step 5: Lay out all temporary controls before the first sample.
            if (_overlayHost.IsMounted)
            {
                _overlayHost.MeasureAndArrangeMounted();
                ObjectDisposedException.ThrowIf(_disposed, this);
                for (var i = 0; i < _overlayLayers.Count; i++)
                    _overlayLayers[i].CaptureInitialSize();
            }

            // Step 6: Subscribe to host layout changes for lazy clean geometry refresh.
            _host.LayoutUpdated += OnHostLayoutUpdated;
            _layoutSubscribed = true;

            // Publish success only after every contribution to the initial frame is in place.
            SampleFrameCore(_progressValue);
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            _prepared = true;
            _prepareTask = null;
            completion.SetResult();
        }
        catch (Exception error)
        {
            try
            {
                CleanupResources();
            }
            catch (Exception cleanupError)
            {
                error = new AggregateException(error, cleanupError);
            }

            _prepareTask = null;
            if (error is OperationCanceledException canceled)
                completion.SetCanceled(canceled.CancellationToken);
            else
                completion.SetException(error);
        }
    }

    private async Task WaitForLayoutReadyAsync(TopLevel topLevel, CancellationToken cancellationToken)
    {
        if (AreEndpointsReady(out _)) return;

        // First try an immediate synchronous layout pass (common when B was just added to the tree).
        topLevel.UpdateLayout();
        if (AreEndpointsReady(out _)) return;

        // Allow one rendered/loaded dispatcher cycle for templates and async layout to settle.
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => tcs.TrySetResult();

        _host.DetachedFromVisualTree += OnDetached;
        using var reg = cancellationToken.Register(static state => ((TaskCompletionSource)state!).TrySetCanceled(), tcs);
        try
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed && !cancellationToken.IsCancellationRequested && TopLevel.GetTopLevel(_host) is { } currentTop)
                    currentTop.UpdateLayout();
                tcs.TrySetResult();
            }, DispatcherPriority.Render);

            await tcs.Task;
        }
        finally
        {
            _host.DetachedFromVisualTree -= OnDetached;
        }

        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!AreEndpointsReady(out var reason))
            throw new InvalidOperationException(reason!);
    }

    private bool AreEndpointsReady(out string? reason)
    {
        if (_disposed || TopLevel.GetTopLevel(_host) is null)
        {
            reason = $"Flight host '{_host.GetType().Name}' is not attached to a visual tree.";
            return false;
        }

        if (!_host.IsArrangeValid || _host.Bounds.Width <= 0 || _host.Bounds.Height <= 0)
        {
            reason = $"Flight host '{_host.GetType().Name}' does not have valid non-empty layout bounds ({_host.Bounds.Size}).";
            return false;
        }

        for (var i = 0; i < _connections.Count; i++)
        {
            var conn = _connections[i];
            if (!IsEndpointReady(conn.EndpointA.Control, out reason)) return false;
            if (!IsEndpointReady(conn.EndpointB.Control, out reason)) return false;
        }

        reason = null;
        return true;
    }

    private bool IsEndpointReady(Control control, out string? reason)
    {
        if (TopLevel.GetTopLevel(control) is null)
        {
            reason = $"Flight endpoint '{control.GetType().Name}' is not attached to a visual tree.";
            return false;
        }

        if (!FlightGeometry.IsEffectivelyVisible(control))
        {
            reason = $"Flight endpoint '{control.GetType().Name}' or one of its ancestors has IsVisible == false.";
            return false;
        }

        if (!control.IsArrangeValid ||
            !double.IsFinite(control.Bounds.Width) || !double.IsFinite(control.Bounds.Height) ||
            control.Bounds.Width <= 0 || control.Bounds.Height <= 0)
        {
            reason = $"Flight endpoint '{control.GetType().Name}' does not have valid non-empty layout bounds ({control.Bounds.Size}).";
            return false;
        }

        if (!FlightGeometry.TryMeasureResting(control, _host, propertyScope: null, skipVisualOwnTransform: true, out _))
        {
            reason = $"Flight endpoint '{control.GetType().Name}' cannot be mapped to host '{_host.GetType().Name}'.";
            return false;
        }

        reason = null;
        return true;
    }

    private void ValidateNoNestedLiveEndpoints()
    {
        List<Control>? liveControls = null;
        for (var i = 0; i < _connections.Count; i++)
        {
            var conn = _connections[i];
            if (conn.EndpointA.Mode == FlightEndpointMode.Live) (liveControls ??= []).Add(conn.EndpointA.Control);
            if (conn.EndpointB.Mode == FlightEndpointMode.Live) (liveControls ??= []).Add(conn.EndpointB.Control);
        }

        if (liveControls is null || liveControls.Count < 2) return;

        for (var i = 0; i < liveControls.Count; i++)
        {
            for (var j = i + 1; j < liveControls.Count; j++)
            {
                if (FlightGeometry.IsAncestorOrDescendant(liveControls[i], liveControls[j]))
                {
                    throw new InvalidOperationException(
                        $"Controls '{liveControls[i].GetType().Name}' and '{liveControls[j].GetType().Name}' cannot both be " +
                        "registered as separate Live endpoints because one is a visual ancestor of the other. Connect the outer " +
                        "container and manipulate child controls inside its shuttle, or split them into sibling visual subtrees.");
                }
            }
        }
    }

    private FlightRestingGeometry MeasureEndpointRestingOrThrow(Control control)
    {
        if (!FlightGeometry.TryMeasureResting(control, _host, _propertyScope, skipVisualOwnTransform: true, out var geom))
            throw new InvalidOperationException($"Endpoint '{control.GetType().Name}' cannot be mapped to Flight host.");
        return geom;
    }

    private FlightEndpointLayer CreateEndpointLayer(
        FlightEndpoint endpoint,
        FlightRestingGeometry geometry,
        FlightSnapshotVisual? snapshotVisual)
    {
        var propertyScope = _propertyScope!;
        if (endpoint.Mode == FlightEndpointMode.Live)
        {
            var opacitySlot = propertyScope.AddOpacity(endpoint.Control);
            var transformSlot = propertyScope.AcquireHostTransform(endpoint.Control);
            return new FlightEndpointLayer(endpoint.Control, opacitySlot, transformSlot, geometry);
        }

        var snap = snapshotVisual!;
        var overlayHost = _overlayHost!;
        var zIndex = _nextOverlayZIndex++;

        var originalOpacity = propertyScope.AddOpacity(endpoint.Control, defaultFrameValue: 0);

        overlayHost.AddItem(snap, snap.LogicalSize, zIndex);
        var snapOpacity = propertyScope.AddOpacity(snap);
        var snapTransform = propertyScope.AcquireHostTransform(snap);
        return new FlightEndpointLayer(snap, snapOpacity, originalOpacity, snapTransform, geometry, overlayHost, zIndex);
    }

    private async Task<AnimationEndReason> AnimateToCoreAsync(
        int myRequestId,
        double targetProgress,
        TimeSpan duration,
        CancellationToken cancellationToken)
    {
        if (!_prepared)
            await PrepareAsync(cancellationToken);

        if (_disposed || _scope is null || _scope.IsEnding)
            return AnimationEndReason.ScopeEnded;
        if (cancellationToken.IsCancellationRequested)
            return AnimationEndReason.Canceled;
        if (myRequestId != _requestId)
            return AnimationEndReason.Interrupted;

        if (_animatable is null)
        {
            _animatable = CreateAnimatable(_progressValue);
            _animatableNeedsSync = false;
        }
        else if (_animatableNeedsSync)
        {
            _animatableNeedsSync = false;
            if (_animatable.IsRunning)
            {
                _driverGeneration++;
                _animatable.Stop();
                _animatable = CreateAnimatable(_progressValue);
            }
            else
            {
                _ = _animatable.SnapToAsync(_progressValue);
            }
        }

        var driverGen = _driverGeneration;
        var animatable = _animatable;

        void OnFrame(Animatable<double> state)
        {
            if (_disposed || driverGen != _driverGeneration) return;
            _progressValue = state.Value;
            SampleFrameOrCleanup(state.Value);
        }

        var remaining = duration * Math.Abs(targetProgress - _progressValue);
        var result = await animatable.AnimateToAsync(
            _scope,
            targetProgress,
            new TweenSpec<double>(remaining, easing: ComposeEasings.Linear),
            block: OnFrame,
            cancellationToken: cancellationToken);

        return result.EndReason;
    }

    private void SampleFrameOrCleanup(double progress)
    {
        try
        {
            SampleFrameCore(progress);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void SampleFrameCore(double progress)
    {
        if (_disposed) return;

        if (_boundsDirty)
        {
            _boundsDirty = false;
            RefreshBoundsCore();
        }

        var propertyScope = _propertyScope!;
        var hostToOverlay = _overlayHost?.HostToOverlay ?? Matrix.Identity;

        // 1. Reset every staged value to its frame default so Seek(t) is order-independent.
        propertyScope.ResetForFrame();
        for (var i = 0; i < _allLayers.Count; i++)
            _allLayers[i].ResetForFrame();

        // 2. Sample the connections and accompanying animations before committing either.
        for (var i = 0; i < _connections.Count; i++)
        {
            var conn = _connections[i];
            conn.Sampler!(new FlightFrame(conn.LayerA!, conn.LayerB!, progress));
            if (_disposed) return;
        }
        foreach (var sample in _alongsideSamplers)
        {
            sample(progress);
            if (_disposed) return;
        }

        // 3. Translate host-space layer transforms and commit changed properties via Animation priority.
        for (var i = 0; i < _allLayers.Count; i++)
            _allLayers[i].PrepareCommit(hostToOverlay);

        propertyScope.CommitFrame();
    }

    private void RefreshBoundsCore()
    {
        if (_disposed || !_prepared) return;

        _overlayHost?.RefreshHostToOverlay();
        RefreshEndpointGeometries(preserveLiveLayoutSize: true);
    }

    private void RefreshEndpointGeometries(bool preserveLiveLayoutSize)
    {
        var propertyScope = _propertyScope!;
        for (var i = 0; i < _connections.Count; i++)
        {
            var conn = _connections[i];
            if (FlightGeometry.TryMeasureResting(
                    conn.EndpointA.Control, _host, propertyScope, skipVisualOwnTransform: true, out var geomA) &&
                geomA.LocalSize.Width > 0 && geomA.LocalSize.Height > 0)
            {
                if (preserveLiveLayoutSize &&
                    conn.EndpointA.Mode == FlightEndpointMode.Live &&
                    propertyScope.OwnsLayoutSize(conn.EndpointA.Control))
                    conn.LayerA!.UpdateLiveParentTransform(geomA);
                else
                    conn.LayerA!.UpdateRestingGeometry(geomA);
            }

            if (FlightGeometry.TryMeasureResting(
                    conn.EndpointB.Control, _host, propertyScope, skipVisualOwnTransform: true, out var geomB) &&
                geomB.LocalSize.Width > 0 && geomB.LocalSize.Height > 0)
            {
                if (preserveLiveLayoutSize &&
                    conn.EndpointB.Mode == FlightEndpointMode.Live &&
                    propertyScope.OwnsLayoutSize(conn.EndpointB.Control))
                    conn.LayerB!.UpdateLiveParentTransform(geomB);
                else
                    conn.LayerB!.UpdateRestingGeometry(geomB);
            }
        }
    }

    private void OnHostLayoutUpdated(object? sender, EventArgs e)
    {
        _boundsDirty = true;
    }

    private void OnScopeEnded()
    {
        // Disposing the registration during rollback also invokes this callback.
        if (_disposed || _scope?.IsEnding != true) return;
        _disposed = true;
        _requestId++;
        _driverGeneration++;
        CleanupResources(fromScopeEnd: true);
    }

    private void CleanupResources(bool fromScopeEnd = false)
    {
        _prepared = false;
        _boundsDirty = false;

        if (_layoutSubscribed)
        {
            _host.LayoutUpdated -= OnHostLayoutUpdated;
            _layoutSubscribed = false;
        }

        try { _animatable?.Stop(); }
        catch { /* ignore thread/state errors during teardown */ }

        try { _propertyScope?.Dispose(); }
        finally
        {
            _propertyScope = null;
            try { _overlayHost?.Dispose(); }
            finally
            {
                _overlayHost = null;
                foreach (var (a, b) in _snapshots)
                {
                    a?.Dispose();
                    b?.Dispose();
                }
                _snapshots = [];
                _nextOverlayZIndex = 0;
                _overlayLayers.Clear();
                _allLayers.Clear();
                _alongsideSamplers = [];

                for (var i = 0; i < _connections.Count; i++)
                {
                    _connections[i].LayerA = null;
                    _connections[i].LayerB = null;
                    _connections[i].Sampler = null;
                }

                _scopeCleanup?.Dispose();
                _scopeCleanup = null;

                var scope = _scope;
                _scope = null;
                if (!fromScopeEnd)
                    scope?.Dispose();
            }
        }
    }

    private static double NormalizeProgress(double progress, string paramName)
    {
        if (!double.IsFinite(progress))
            throw new ArgumentOutOfRangeException(paramName, "Progress must be a finite number.");
        return Math.Clamp(progress, 0, 1);
    }

    private static Animatable<double> CreateAnimatable(double initialProgress)
        => new(ProgressConverter, initialProgress, label: "Flight");

    private sealed class Connection(FlightEndpoint endpointA, FlightEndpoint endpointB, FlightShuttle shuttle)
    {
        internal FlightEndpoint EndpointA { get; } = endpointA;
        internal FlightEndpoint EndpointB { get; } = endpointB;
        internal FlightShuttle Shuttle { get; } = shuttle;
        internal FlightEndpointLayer? LayerA { get; set; }
        internal FlightEndpointLayer? LayerB { get; set; }
        internal Action<FlightFrame>? Sampler { get; set; }
    }
}
