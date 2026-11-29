// NavigationDrawer.kt / DrawerPredictiveBackHandler and internal/BackHandler.kt, pinned AndroidX.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public abstract partial class DrawerSheet
{
    private static readonly CubicBezierEasing BackEasing = new(.1f, .1f, 0f, 1f);
    private AnimationChildScope? _backAnimation;
    private bool _edgeMatches = true;
    private bool _backTracking;
    private float _backX, _backY;

    internal bool UpdateBackProgress(float progress, bool fromLeftEdge)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(progress));
        if (!this.IsAttachedToVisualTree() || AnimationState?.TargetValue != DrawerValue.Open) return false;
        _backAnimation?.Dispose();
        _backAnimation = null;
        _backTracking = true;
        _edgeMatches = fromLeftEdge != (FlowDirection == FlowDirection.RightToLeft);
        var eased = (float)BackEasing.Ease(progress);
        var density = (float)LayoutHelper.GetLayoutScale(this);
        _backX = (_edgeMatches ? 12f : 24f) * density * eased;
        _backY = 48f * density * eased;
        UpdateScale();
        return true;
    }

    internal void ResetBackProgress()
    {
        _backAnimation?.Dispose();
        _backAnimation = null;
        _backTracking = false;
        _edgeMatches = true;
        _backX = _backY = 0;
        UpdateScale();
    }

    internal Task CancelTrackedBackAsync()
    {
        if (!_backTracking || AnimationState is not { } state) return Task.CompletedTask;
        ResetBackProgress();
        // DrawerPredictiveBackHandler clears in catch, then closes in finally.
        return state.CloseAsync();
    }

    internal Task FinishBackProgressAsync(DrawerState state)
    {
        _backTracking = false;
        if (_edgeMatches && _backX != 0)
        {
            _backAnimation?.Dispose();
            var scope = _backAnimation = AnimationScope.Get(this).CreateChild("Drawer back stretch");
            var animation = new AnimationState<float>(new FloatConverter(), _backX);
            _ = scope.Launch(async ct =>
            {
                await SuspendAnimation.AnimateToAsync(scope, animation, 0f, new SpringSpec<float>(),
                    block: frame => { _backX = frame.Value; UpdateScale(); }, cancellationToken: ct);
                if (!ct.IsCancellationRequested && _backAnimation == scope) ResetBackProgress();
            }, "Release drawer stretch");
        }
        return state.CloseAsync();
    }
}

public partial class DismissibleDrawerSheet
{
    /// <summary>Applies a host back gesture sample from the physical left or right edge.</summary>
    public bool TryUpdateBackProgress(float progress, bool fromLeftEdge) => UpdateBackProgress(progress, fromLeftEdge);

    /// <summary>Clears the active gesture's stretch immediately, then closes the drawer.</summary>
    public Task CancelBackProgressAsync() => CancelTrackedBackAsync();

    /// <summary>Closes the open drawer and releases any horizontal stretch from the matching edge.</summary>
    public Task CompleteBackProgressAsync() => this.IsAttachedToVisualTree() && State is { TargetValue: DrawerValue.Open } state
        ? FinishBackProgressAsync(state) : Task.CompletedTask;
}
