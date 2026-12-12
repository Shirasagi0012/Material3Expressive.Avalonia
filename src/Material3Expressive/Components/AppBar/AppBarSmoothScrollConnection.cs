using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Input;
using SmoothScroll.Avalonia.Controls;
using SmoothScroll.Avalonia.Interaction;
using SmoothScroll.Avalonia.Composition;

namespace Material3Expressive.Components;

// Bridges the standard Scaffold + physical SmoothScroll viewport layout.
// Arbitrary sibling layouts cannot be reconstructed on the compositor.
internal sealed class AppBarSmoothScrollConnection : IDisposable
{
    private readonly AppBarScrollScope _scope;
    private readonly ScrollViewerPresenter _presenter;
    private readonly PresentedAppBars _bars;
    private readonly SearchBarScrollBehavior? _searchBehavior;
    private readonly SearchBarScrollState? _searchState;
    private readonly TopAppBarScrollBehavior? _topBehavior;
    private readonly BottomAppBarScrollBehavior? _bottomBehavior;
    private readonly TopAppBarState? _topState;
    private readonly BottomAppBarState? _bottomState;
    private readonly IDisposable _registration;
    private MaterialScrollCoordinator.Registration? _scrollRegistration;
    private InteractionTracker? _tracker;
    private CompositionVector3Output? _offsets, _appearance;
    private CompositionColorOutput? _color;
    private AppBarCompositionVisuals? _visuals;
    private AppBarTopChrome? _topChrome;
    private AppBarWithSearchLayout? _searchLayout;
    private AppBarScrollConfiguration? _configuration;
    private bool _mirroring, _disposed;
    private long _generation, _lastSequence;
    internal ScrollViewer Viewer { get; }
    internal AppBarScrollSnapshot LastSnapshot { get; private set; }
    internal bool IsConnected => _tracker is { };
    internal InteractionTracker? Tracker => _tracker;

    internal bool Matches(ScrollViewerPresenter presenter, PresentedAppBars bars) =>
        ReferenceEquals(_presenter, presenter) &&
        _scope.TopScrollBehavior == _topBehavior &&
        _scope.BottomScrollBehavior == _bottomBehavior &&
        _scope.SearchScrollBehavior == _searchBehavior &&
        ReferenceEquals(_topState, _topBehavior?.State) &&
        ReferenceEquals(_bottomState, _bottomBehavior?.State) &&
        _bars == bars &&
        (_tracker is null || ReferenceEquals(_topChrome, bars.TopChrome) && ReferenceEquals(_searchLayout, bars.SearchLayout));

    internal static bool IsSupported(AppBarScrollScope scope, ScrollViewer viewer, PresentedAppBars bars)
    {
        // The tracker participant owns the live range. Native snap retargeting
        // is not composable with that range yet; leave the native presenter unmodified.
        if (viewer.VerticalSnapPointsType != Avalonia.Controls.Primitives.SnapPointsType.None ||
            viewer.HorizontalSnapPointsType != Avalonia.Controls.Primitives.SnapPointsType.None)
            return false;
        if (viewer.RenderTransform is { })
            return false;

        // Top and bottom must agree even when a behavior is missing. A search bar
        // participates only when a search behavior was requested by the scope.
        if (bars.Top?.ScrollBehavior != scope.TopScrollBehavior ||
            bars.Bottom?.ScrollBehavior != scope.BottomScrollBehavior)
            return false;
        if (scope.SearchScrollBehavior is { } search &&
            (bars.Search?.ScrollBehavior != search || scope.TopScrollBehavior is not null))
            return false;
        if (scope.TopScrollBehavior is null && scope.BottomScrollBehavior is null && scope.SearchScrollBehavior is null)
            return false;
        if (bars.Top is { IsArrangeValid: true } && bars.TopChrome is null)
            return false;
        if (bars.Search is { IsArrangeValid: true } && bars.SearchLayout is null)
            return false;

        var content = viewer.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .FirstOrDefault(presenter => presenter.Name == "PART_ContentPresenter" &&
                                         presenter.TemplatedParent == viewer)?.Child;
        if (content is Avalonia.Controls.Primitives.ILogicalScrollable { IsLogicalScrollEnabled: true })
            return false;
        // Only the documented fill-size body with Scaffold.ContentPadding follows bar geometry.
        // A fixed viewport, an overlay body or a caller's extra layout must keep native layout.
        // Read layout Bounds, not TranslatePoint: that can include asynchronous compositor motion.
        var scaffold = bars.Host;
        if (viewer.IsArrangeValid && scaffold.Bounds.Height > 0)
        {
            var y = viewer.Bounds.Y;
            foreach (var ancestor in viewer.GetVisualAncestors().TakeWhile(ancestor => ancestor != scaffold))
            {
                if (ancestor.RenderTransform is { })
                    return false;
                y += ancestor.Bounds.Y;
            }

            var tolerance = 1 / LayoutHelper.GetLayoutScale(viewer);
            if (Math.Abs(y - scaffold.ContentPadding.Top) > tolerance ||
                Math.Abs(viewer.Bounds.Height - Math.Max(
                    0,
                    scaffold.Bounds.Height - scaffold.ContentPadding.Top - scaffold.ContentPadding.Bottom)) > tolerance)
                return false;
        }

        return AppBarSpring.TryRead(scope.TopScrollBehavior?.GetSnapAnimationSpec(), out _) &&
               AppBarSpring.TryRead(scope.SearchScrollBehavior?.GetSnapAnimationSpec(), out _) &&
               AppBarSpring.TryRead(scope.BottomScrollBehavior?.GetSnapAnimationSpec(), out _);
    }

    internal AppBarSmoothScrollConnection(AppBarScrollScope scope, ScrollViewer viewer,
        ScrollViewerPresenter presenter, PresentedAppBars bars)
    {
        _scope = scope;
        Viewer = viewer;
        _presenter = presenter;
        _bars = bars;
        _searchBehavior = scope.SearchScrollBehavior;
        _searchState = _searchBehavior?.State;
        _topBehavior = scope.TopScrollBehavior;
        _bottomBehavior = scope.BottomScrollBehavior;
        _topState = _topBehavior?.State;
        _bottomState = _bottomBehavior?.State;
        if (_topState is { })
            _topState.PropertyChanged += StateChanged;
        if (_searchState is { })
            _searchState.PropertyChanged += StateChanged;
        if (_bottomState is { })
            _bottomState.PropertyChanged += StateChanged;
        Viewer.PropertyChanged += ViewerChanged;
        Viewer.AddHandler(InputElement.PointerPressedEvent, BeforeInput, RoutingStrategies.Tunnel, true);
        Viewer.AddHandler(InputElement.PointerWheelChangedEvent, BeforeInput, RoutingStrategies.Tunnel, true);
        _registration = MaterialScrollCoordinator.Register(presenter, scope, Attach, ownsBounds: true);
    }

    private IDisposable Attach(MaterialScrollCoordinator.Registration registration)
    {
        _scrollRegistration = registration;
        var tracker = registration.Tracker;
        ++_generation;
        _tracker = tracker;
        _offsets = CompositionVector3Output.Create(tracker.Compositor);
        _appearance = CompositionVector3Output.Create(tracker.Compositor);
        _color = CompositionColorOutput.Create(tracker.Compositor);
        _visuals = new(_offsets, _appearance, _color);
        _topChrome = _bars.TopChrome;
        _searchLayout = _bars.SearchLayout;
        _topChrome?.SetComposition(_offsets, _appearance, _color);
        var config = ReadConfiguration(refreshGeometry: true);
        _configuration = config;
        var initial = ReadState();
        var weak = new WeakReference<AppBarSmoothScrollConnection>(this);
        void Publish(AppBarScrollSnapshot snapshot) => tracker.DispatchToUI(() =>
        {
            if (weak.TryGetTarget(out var owner))
                owner.ApplySnapshot(snapshot);
        });
        registration.Configure(
            new ParticipantFactory(config, initial, _offsets.Writer, _appearance.Writer, _color.Writer, Publish),
            CanConsumeAtBoundary);
        Update();
        return new DetachRegistration(this);
    }

    private sealed record ParticipantFactory(
        AppBarScrollConfiguration Config,
        AppBarScrollSnapshot Initial,
        CompositionVector3OutputWriter Offsets,
        CompositionVector3OutputWriter Appearance,
        CompositionColorOutputWriter Color,
        Action<AppBarScrollSnapshot> Publish) : IScrollMovementParticipantFactory
    {
        public IScrollMovementParticipant Create() =>
            new AppBarScrollParticipant(Config, Initial, Offsets, Appearance, Color, Publish);
    }

    private sealed class DetachRegistration(AppBarSmoothScrollConnection owner) : IDisposable
    {
        public void Dispose() => owner.Detach();
    }

    private void BeforeInput(object? sender, PointerEventArgs e)
    {
        if (e is PointerPressedEventArgs)
            _scope.Interrupt();
        else if (e is PointerWheelEventArgs)
            _scope.InterruptUiAnimations();
        UpdateConfiguration(); // Capture current bindable configuration before enqueuing input.
    }

    private void ViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ScrollViewer.OffsetProperty)
        {
            _topBehavior?.UpdateContentAtStart(Viewer.Offset.Y == 0);
            UpdateConfiguration();
        }
    }

    private bool CanConsumeAtBoundary(double delta)
    {
        // Bottom ExitAlways observes body movement; it never consumes leftover input.
        // ExitUntilCollapsed can expand in post even though its reverse pre consumes zero.
        if (_configuration is not { TopEnabled: true } config ||
            config.TopKind is null or TopAppBarScrollMode.Pinned)
            return false;
        var collapsed = _searchState is { } search ? -search.ScrollOffset : -_topState!.HeightOffset / config.Density;
        return delta > 0 ? collapsed < config.TopRange : delta < 0 && collapsed > 0;
    }

    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_mirroring || _disposed || _tracker is null)
            return;
        if (e.Property == TopAppBarState.HeightOffsetLimitProperty || e.Property == BottomAppBarState.HeightOffsetLimitProperty ||
            e.Property == SearchBarScrollState.ScrollOffsetLimitProperty)
        {
            UpdateConfiguration();
            return;
        }

        if (e.Property != TopAppBarState.HeightOffsetProperty && e.Property != TopAppBarState.ContentOffsetProperty &&
            e.Property != BottomAppBarState.HeightOffsetProperty && e.Property != BottomAppBarState.ContentOffsetProperty &&
            e.Property != SearchBarScrollState.ScrollOffsetProperty && e.Property != SearchBarScrollState.ContentOffsetProperty)
            return;

        ++_generation;
        var state = ReadState();
        _scrollRegistration!.Run(participant =>
            ((AppBarScrollParticipant)participant).SetState(state));
    }

    private AppBarScrollSnapshot ReadState()
    {
        var density = LayoutHelper.GetLayoutScale(Viewer);
        return new(
            _generation,
            0,
            _searchState is { } search ? -search.ScrollOffset : -(_topState?.HeightOffset ?? 0) / density,
            -(_bottomState?.HeightOffset ?? 0) / density,
            _searchState?.ContentOffset ?? (_topState?.ContentOffset ?? 0) / density,
            (_bottomState?.ContentOffset ?? 0) / density,
            Viewer.Offset.Y,
            Viewer.Viewport.Height);
    }

    private AppBarScrollConfiguration ReadConfiguration(bool refreshGeometry = false)
    {
        _topBehavior?.UpdateContentAtStart(Viewer.Offset.Y == 0);
        var density = LayoutHelper.GetLayoutScale(Viewer);
        double Range(float? value) => value is > -1_000_000 and <= 0 ? -value.Value / density : 0;
        double Hidden(float? value) => -MathUtils.RoundToInt(value ?? 0) / density;
        var colors = _topChrome?.GetCompositionColors() ?? (Colors.Transparent, Colors.Transparent, false);
        AppBarSpring.TryRead(_searchBehavior?.GetSnapAnimationSpec() ?? _topBehavior?.GetSnapAnimationSpec(), out var topSnap);
        AppBarSpring.TryRead(_bottomBehavior?.GetSnapAnimationSpec(), out var bottomSnap);
        var colorSpring = _topChrome is { } chrome
            ? new AppBarSpring(
                chrome.ContainerColorAnimation.DampingRatio,
                chrome.ContainerColorAnimation.Stiffness,
                .01f)
            : default;
        var bottomHidden = _bars.Bottom?.TouchExplorationEnabled == true ? 0 : Hidden(_bottomState?.HeightOffset);
        return new(
            _searchBehavior is null ? _topBehavior?.Mode : TopAppBarScrollMode.EnterAlways,
            _searchState is { } searchState ? Math.Max(0, -searchState.ScrollOffsetLimit) : Range(_topState?.HeightOffsetLimit),
            Range(_bottomState?.HeightOffsetLimit),
            density,
            _searchBehavior?.CanScroll ?? _topBehavior?.CanScroll ?? false,
            _bottomBehavior?.CanScroll ?? false,
            _bars.Bottom?.TouchExplorationEnabled ?? false,
            _topState?.IsScrollingContentAtStart ?? true,
            colors.Item3,
            colors.Item1,
            colors.Item2,
            topSnap,
            bottomSnap,
            colorSpring,
            refreshGeometry || _configuration is null
                ? _presenter.Viewport.Height - TopHidden(density) - bottomHidden
                : _configuration.Value.ExpandedViewport,
            refreshGeometry || _configuration is null
                ? _presenter.Extent.Height
                : _configuration.Value.Extent,
            _searchBehavior is not null,
            _searchBehavior?.ReverseLayout ?? false,
            _searchBehavior?.SnapAnimationSpec is not null ? 1 : density);
    }

    private double TopHidden(double density) => _searchState is { } search
        ? -MathUtils.RoundToInt(search.ScrollOffset * density) / density
        : -MathUtils.RoundToInt(_topState?.HeightOffset ?? 0) / density;

    private void UpdateConfiguration(bool refreshGeometry = false)
    {
        if (_tracker is null || _disposed)
            return;
        var config = ReadConfiguration(refreshGeometry);
        if (_configuration == config)
            return;
        _configuration = config;
        _scrollRegistration!.Run(participant =>
            ((AppBarScrollParticipant)participant).Configure(config));
    }

    internal void Update()
    {
        if (_tracker is null || _visuals is null || _disposed || !Viewer.IsArrangeValid)
            return;
        UpdateConfiguration(refreshGeometry: true);
        var density = LayoutHelper.GetLayoutScale(Viewer);
        var top = TopHidden(density);
        var bottom = _bars.Bottom?.TouchExplorationEnabled == true
            ? 0
            : -MathUtils.RoundToInt(_bottomState?.HeightOffset ?? 0) / density;
        string N(double n) => AppBarCompositionVisuals.Number(n);
        var heightDelta = $"offsets.Value.X + offsets.Value.Y - {N(top + bottom)}";
        if (_searchLayout?.Child is { } searchSurface)
        {
            // The search modifier translates its full-height content inside a shrinking
            // clipped box. The UI layout remains the baseline for each committed batch.
            _visuals.Bind(searchSurface, "Translation", $"Vector3(0, {N(top)} - offsets.Value.X, 0)");
            foreach (var visual in searchSurface.GetVisualAncestors().OfType<Control>()
                         .TakeWhile(control => control is not ScaffoldLayout && control != _bars.Host))
                _visuals.Bind(visual, "Size",
                    $"Vector2({N(visual.Bounds.Width)}, Max(0, {N(visual.Bounds.Height + top)} - offsets.Value.X))");
        }
        _visuals.Bind(Viewer, "Translation", $"Vector3(0, {N(top)} - offsets.Value.X, 0)");
        // Every clipping viewport inside the stock template must expand together. Content itself
        // keeps SmoothScroll's transform; no AppBar displacement is added to the scroll Offset.
        foreach (var visual in new Control[] { Viewer }
                     .Concat(_presenter.GetVisualAncestors()
                         .OfType<Control>()
                         .TakeWhile(control => control != Viewer))
                     .Append(_presenter))
            _visuals.Bind(
                visual,
                "Size",
                $"Vector2({N(visual.Bounds.Width)}, Max(0, {N(visual.Bounds.Height)} + {heightDelta}))");

        if (_bars.Bottom is { })
            _visuals.Bind(_bars.Bottom, "Translation", $"Vector3(0, offsets.Value.Y - {N(bottom)}, 0)");
        var layout = _bars.Host.GetVisualDescendants()
            .OfType<ScaffoldLayout>()
            .FirstOrDefault();
        if (layout is { })
        {
            // Scaffold places FAB/snackbar above the bottom bar. Their visual positions follow
            // the same live bar height until the next real arrange replaces this baseline.
            var slots = layout.Children.OfType<ContentPresenter>().ToArray();
            var fab = slots.FirstOrDefault(slot => slot.Name == "PART_FloatingActionButton");
            var hasFab = fab is { DesiredSize.Width: > 0, DesiredSize.Height: > 0 };
            foreach (var slot in slots.Where(slot => slot.Name is "PART_SnackbarHost" or "PART_FloatingActionButton"))
            {
                var follows = _bars.Host.FloatingActionButtonPosition != FabPosition.EndOverlay ||
                              slot.Name == "PART_SnackbarHost" && !hasFab;
                _visuals.Bind(
                    slot,
                    "Translation",
                    follows ? $"Vector3(0, offsets.Value.Y - {N(bottom)}, 0)" : "Vector3(0, 0, 0)");
            }
        }
    }

    private void ApplySnapshot(AppBarScrollSnapshot snapshot)
    {
        if (_disposed || _tracker is null || snapshot.Generation != _generation || snapshot.Sequence <= _lastSequence)
            return;
        _lastSequence = snapshot.Sequence;
        LastSnapshot = snapshot;
        var density = LayoutHelper.GetLayoutScale(Viewer);
        _mirroring = true;
        try
        {
            if (_topState is { } top)
            {
                top.HeightOffset = (float)(-snapshot.TopCollapsed * density);
                top.ContentOffset = (float)(snapshot.TopContentOffset * density);
            }
            if (_searchState is { } search)
            {
                // A limit-only update does not reclamp SearchBarScrollState. Avoid
                // turning a passive compositor mirror into a new offset mutation.
                var offset = (float)-snapshot.TopCollapsed;
                if (offset != search.ScrollOffset) search.ScrollOffset = offset;
                search.ContentOffset = (float)snapshot.TopContentOffset;
            }

            if (_bottomState is { } bottom)
            {
                bottom.HeightOffset = (float)(-snapshot.BottomHidden * density);
                bottom.ContentOffset = (float)(snapshot.BottomContentOffset * density);
            }
        }
        finally
        {
            _mirroring = false;
        }
        // LayoutUpdated commits the resulting real layout and its matching expression baseline.
        // Do not publish old Offset as a command here; the presenter owns the tracker mirror.
    }

    internal void Interrupt() => _tracker?.CancelScroll();

    private void Detach()
    {
        ++_generation;
        _scrollRegistration = null;
        _tracker = null;
        _topChrome?.SetComposition(null, null);
        _topChrome = null;
        _searchLayout = null;
        _visuals?.Dispose();
        _visuals = null;
        _offsets?.Dispose();
        _appearance?.Dispose();
        _color?.Dispose();
        _offsets = _appearance = null;
        _color = null;
        _configuration = null;
        _lastSequence = 0;
        _topBehavior?.UpdateContentAtStart(true);
        Viewer.InvalidateArrange();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Viewer.RemoveHandler(InputElement.PointerPressedEvent, BeforeInput);
        Viewer.RemoveHandler(InputElement.PointerWheelChangedEvent, BeforeInput);
        Viewer.PropertyChanged -= ViewerChanged;
        if (_topState is { })
            _topState.PropertyChanged -= StateChanged;
        if (_searchState is { })
            _searchState.PropertyChanged -= StateChanged;
        if (_bottomState is { })
            _bottomState.PropertyChanged -= StateChanged;
        _registration.Dispose();
    }
}
