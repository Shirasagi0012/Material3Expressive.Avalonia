using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using SmoothScroll.Avalonia.Controls;

namespace Material3Expressive.Components;

/// <summary>Connects a screen's main SmoothScroll viewport to its AppBars. Embedded viewports scroll independently.</summary>
public partial class AppBarScrollScope : Decorator, IAppBarDragScope
{
    /// <summary>Enables the physical main viewer's touch/pen boundary effect after AppBar consumption.
    /// Disabled by default, matching the desktop Compose overscroll factory.</summary>
    public static readonly AttachedProperty<bool> IsOverscrollEnabledProperty =
        AvaloniaProperty.RegisterAttached<AppBarScrollScope, ScrollViewer, bool>("IsOverscrollEnabled");

    public static bool GetIsOverscrollEnabled(ScrollViewer viewer) => viewer.GetValue(IsOverscrollEnabledProperty);
    public static void SetIsOverscrollEnabled(ScrollViewer viewer, bool value) =>
        viewer.SetValue(IsOverscrollEnabledProperty, value);

    public static readonly StyledProperty<TopAppBarScrollBehavior?> TopScrollBehaviorProperty =
        AvaloniaProperty.Register<AppBarScrollScope, TopAppBarScrollBehavior?>(nameof(TopScrollBehavior));

    public static readonly StyledProperty<BottomAppBarScrollBehavior?> BottomScrollBehaviorProperty =
        AvaloniaProperty.Register<AppBarScrollScope, BottomAppBarScrollBehavior?>(nameof(BottomScrollBehavior));

    public static readonly StyledProperty<SearchBarScrollBehavior?> SearchScrollBehaviorProperty =
        AvaloniaProperty.Register<AppBarScrollScope, SearchBarScrollBehavior?>(nameof(SearchScrollBehavior));

    public SearchBarScrollBehavior? SearchScrollBehavior
    {
        get => GetValue(SearchScrollBehaviorProperty);
        set => SetValue(SearchScrollBehaviorProperty, value);
    }

    public TopAppBarScrollBehavior? TopScrollBehavior
    {
        get => GetValue(TopScrollBehaviorProperty);
        set => SetValue(TopScrollBehaviorProperty, value);
    }

    public BottomAppBarScrollBehavior? BottomScrollBehavior
    {
        get => GetValue(BottomScrollBehaviorProperty);
        set => SetValue(BottomScrollBehaviorProperty, value);
    }

    internal Scaffold? Host { get; private set; }

    internal void SetHost(Scaffold? host)
    {
        Interrupt();
        Disconnect();
        Host = host;
        if (host is null)
        {
            SetCurrentValue(TopScrollBehaviorProperty, null);
            SetCurrentValue(BottomScrollBehaviorProperty, null);
            SetCurrentValue(SearchScrollBehaviorProperty, null);
        }
        else
            RefreshBehaviors();
    }

    private void RefreshBehaviors()
    {
        if (Host is not { } scaffold)
            return;
        var bars = new PresentedAppBars(scaffold);
        SetCurrentValue(TopScrollBehaviorProperty, bars.Top?.ScrollBehavior);
        SetCurrentValue(BottomScrollBehaviorProperty, bars.Bottom?.ScrollBehavior);
        SetCurrentValue(SearchScrollBehaviorProperty, bars.Search?.ScrollBehavior);
    }

    private ScrollViewer? _mainViewer;
    internal AppBarSmoothScrollConnection? Connection { get; private set; }
    private readonly HashSet<CancellationTokenSource> _runs = [];
    private bool _scanning;
    private bool _isAttached;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TopScrollBehaviorProperty || change.Property == BottomScrollBehaviorProperty ||
            change.Property == SearchScrollBehaviorProperty)
        {
            if (change.OldValue is AvaloniaObject oldBehavior)
                oldBehavior.PropertyChanged -= BehaviorChanged;
            if (_isAttached && change.NewValue is AvaloniaObject behavior)
                behavior.PropertyChanged += BehaviorChanged;
            Interrupt();
            Disconnect();
            InvalidateMeasure();
        }
    }

    private void BehaviorChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property.OwnerType != typeof(TopAppBarScrollBehavior) &&
            change.Property.OwnerType != typeof(BottomAppBarScrollBehavior) &&
            change.Property.OwnerType != typeof(SearchBarScrollBehavior))
            return;
        if (change.Property != TopAppBarScrollBehavior.CanScrollProperty &&
            change.Property != BottomAppBarScrollBehavior.CanScrollProperty &&
            change.Property != SearchBarScrollBehavior.CanScrollProperty &&
            change.Property != TopAppBarScrollBehavior.IsScrollingContentAtStartProperty &&
            change.Property != TopAppBarScrollBehavior.IsPinnedProperty)
            Interrupt();
        if (change.Property == TopAppBarScrollBehavior.StateProperty ||
            change.Property == BottomAppBarScrollBehavior.StateProperty)
            Disconnect();
        InvalidateMeasure();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        if (TopScrollBehavior is { } top) top.PropertyChanged += BehaviorChanged;
        if (BottomScrollBehavior is { } bottom) bottom.PropertyChanged += BehaviorChanged;
        if (SearchScrollBehavior is { } search) search.PropertyChanged += BehaviorChanged;
        LayoutUpdated += UpdateConnection;
        UpdateConnection(null, EventArgs.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        if (TopScrollBehavior is { } top) top.PropertyChanged -= BehaviorChanged;
        if (BottomScrollBehavior is { } bottom) bottom.PropertyChanged -= BehaviorChanged;
        if (SearchScrollBehavior is { } search) search.PropertyChanged -= BehaviorChanged;
        LayoutUpdated -= UpdateConnection;
        Interrupt();
        Disconnect();
        if (_mainViewer is { })
            _mainViewer.PropertyChanged -= ViewerChanged;

        _mainViewer = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateConnection(object? sender, EventArgs e)
    {
        if (_scanning)
            return;

        _scanning = true;
        try
        {
            RefreshBehaviors();
            var candidates = this.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Where(viewer =>
                {
                    var ancestors = viewer.GetVisualAncestors().ToArray();
                    return ancestors.OfType<AppBarScrollScope>().FirstOrDefault() == this &&
                           !ancestors.OfType<ScrollViewer>().Any() &&
                           ancestors.Any(ancestor => Scaffold.IsBodyPresenter(ancestor, Host));
                })
                .Take(2)
                .ToArray();

            // A scope owns one main body. Ambiguous bodies are not resolved by tree order.
            var viewer = candidates.Length == 1 ? candidates[0] : null;
            if (!ReferenceEquals(viewer, _mainViewer))
            {
                Disconnect();
                if (_mainViewer is { })
                    _mainViewer.PropertyChanged -= ViewerChanged;

                _mainViewer = viewer;
                if (viewer is { })
                    viewer.PropertyChanged += ViewerChanged;
            }

            if (viewer is not { IsArrangeValid: true })
                return;

            var scaffold = Host ?? viewer.GetVisualAncestors()
                .OfType<Scaffold>()
                .FirstOrDefault();
            if (scaffold is not { IsArrangeValid: true })
                return;

            var presenter = viewer.GetVisualDescendants()
                .OfType<ScrollViewerPresenter>()
                .FirstOrDefault(presenter => presenter.TemplatedParent == viewer);
            var bars = new PresentedAppBars(scaffold);
            if (presenter is not { IsPhysicalScrollActive: true } ||
                !AppBarSmoothScrollConnection.IsSupported(this, viewer, bars))
            {
                Disconnect();
                return;
            }

            if (Connection is { } && !Connection.Matches(presenter, bars))
                Disconnect();

            Connection ??= new(this, viewer, presenter, bars);
            Connection.Update();
        }
        finally
        {
            _scanning = false;
        }
    }

    private void ViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TemplatedControl.TemplateProperty || e.Property == StyledElement.ThemeProperty)
            Disconnect();
    }

    private void Disconnect()
    {
        Connection?.Dispose();
        Connection = null;
    }

    /// <summary>Cancel scope-managed content inertia, bar flings and snaps. Independent nested
    /// SmoothScroll viewports retain their own input and animation lifetimes.</summary>
    public void Interrupt()
    {
        InterruptUiAnimations();
        Connection?.Interrupt();
    }

    internal void InterruptUiAnimations()
    {
        SearchScrollBehavior?.Interrupt();
        foreach (var run in _runs.ToArray())
            run.Cancel();
    }

    void IAppBarDragScope.Register(CancellationTokenSource run) => _runs.Add(run);
    void IAppBarDragScope.Unregister(CancellationTokenSource run) => _runs.Remove(run);
}

// Observe the actual template children, including those built by data templates.
// Bar identity is part of the connection. Chrome identity can change independently.
internal readonly record struct PresentedAppBars(Scaffold Host)
{
    internal TopAppBar? Top { get; } = Host.PresentedTopBar as TopAppBar;
    internal BottomAppBar? Bottom { get; } = Host.PresentedBottomBar as BottomAppBar;
    internal AppBarWithSearch? Search { get; } = Host.PresentedTopBar as AppBarWithSearch;

    internal AppBarTopChrome? TopChrome => Top?.GetVisualDescendants().OfType<AppBarTopChrome>().FirstOrDefault();
    internal AppBarWithSearchLayout? SearchLayout => Search?.GetVisualDescendants().OfType<AppBarWithSearchLayout>().FirstOrDefault();
}
