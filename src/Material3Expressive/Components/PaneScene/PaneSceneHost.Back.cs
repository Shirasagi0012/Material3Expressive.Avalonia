// Fixed ThreePaneScaffoldScene.kt and desktop BackNavigationEventInput.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

public sealed partial class PaneSceneHost
{
    private static readonly CubicBezierEasing BackEasing = new(.1f, .1f, 0f, 1f);
    private TopLevel? _window;
    private bool _trackingBack;

    /// <summary>Remove one entry from the application back stack. One back action can request several pops.</summary>
    public event EventHandler? PopEntryRequested;

    private bool CanHandleBack => IsEffectivelyVisible && IsEffectivelyEnabled && _window is not null &&
        Scene?.PreviousScaffoldValue is not null && PopEntryRequested is not null;

    public bool TryUpdateBackProgress(float progress)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(progress));
        if (!CanHandleBack || Scene is not { PreviousScaffoldValue: { } previous } scene || ScaffoldState is not { } state) return false;
        CancelScheduledTarget();
        _trackingBack = true;
        var count = Enum.GetValues<ThreePaneScaffoldRole>().Count(role => scene.ScaffoldValue[role] == PaneAdaptedValue.Expanded);
        var ratio = count switch { 1 => .1f, 2 => .15f, _ => .2f };
        // Scene navigation seeks the normal pane transition. The separate navigator API
        // explicitly requests predictive scaling, while this upstream call leaves it off.
        _ = state.SeekToAsync((float)BackEasing.Ease(progress) * ratio, previous);
        return true;
    }

    public bool TryCancelBackProgress()
    {
        if (!_trackingBack) return false;
        _trackingBack = false;
        ScheduleSceneTarget(true);
        return true;
    }

    public bool TryCompleteBack()
    {
        if (!CanHandleBack || Scene is not { } scene || PopEntryRequested is not { } pop) return false;
        var wasTracking = _trackingBack;
        _trackingBack = false;
        for (var i = 0; i < scene.PopCount; i++) pop(this, EventArgs.Empty);
        // LaunchedEffect(Idle) settles towards the latest scene, including when the
        // application keeps its stack or updates it synchronously during a pop callback.
        if (wasTracking) ScheduleSceneTarget(true);
        return true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        if (_window is null) return;
        _window.BackRequested += WindowBack;
        _window.AddHandler(KeyDownEvent, WindowKeyDown, RoutingStrategies.Bubble);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null)
        {
            _window.BackRequested -= WindowBack;
            _window.RemoveHandler(KeyDownEvent, WindowKeyDown);
        }
        _window = null;
        _trackingBack = false;
        CancelScheduledTarget();
        if (Scene is { } scene && ScaffoldState is { } state) _ = state.SnapToAsync(scene.ScaffoldValue);
        base.OnDetachedFromVisualTree(e);
    }

    private bool IsActiveBackHost()
    {
        if (!CanHandleBack || _window is null) return false;
        var modal = _window.GetVisualDescendants().OfType<ModalPresenter>().LastOrDefault(m => m.IsPresented);
        var scope = (Visual?)modal ?? _window;
        return scope.GetVisualDescendants().OfType<PaneSceneHost>().LastOrDefault(host => host.CanHandleBack) == this;
    }

    private void WindowBack(object? sender, RoutedEventArgs e)
    {
        if (!e.Handled && IsActiveBackHost()) e.Handled = TryCompleteBack();
    }

    private void WindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Escape && IsActiveBackHost()) e.Handled = TryCompleteBack();
    }
}
