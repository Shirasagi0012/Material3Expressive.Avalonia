// BottomSheet.kt / PredictiveBackHandler and internal/BackHandler.kt at the pinned baseline.
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

public partial class BottomSheet
{
    private Animatable<float>? _backProgress;
    private bool _trackingBack;
    internal float BackProgress => _backProgress?.Value ?? 0f;

    /// <summary>Applies a host back gesture sample in [0, 1]. Returns false if this sheet
    /// cannot handle back. The physical swipe edge does not affect a bottom sheet.</summary>
    public bool TryUpdateBackProgress(float progress) => PreviewBack(PredictiveBack.Transform(progress));

    internal bool CanPreviewBack => _effects is not null && StandardPeekHeight is null && State.IsVisible &&
        (TemplatedParent is ModalBottomSheet modal ? modal.CanTrackBack : BackHandlerEnabled);

    internal bool PreviewBack(float fraction)
    {
        if (!CanPreviewBack || _effects is null) return false;
        if (_backProgress is null)
        {
            _backProgress = new Animatable<float>(new FloatConverter(), 0f, .01f, "Bottom sheet back progress");
            _effects.SubscribeValue(_backProgress, _ => _layout?.InvalidateArrange());
        }
        _trackingBack = true;
        _ = _backProgress.SnapToAsync(fraction);
        return true;
    }

    /// <summary>Springs the active preview back to its original size, keeping the sheet at its anchor.</summary>
    public Task CancelBackProgressAsync()
    {
        if (!_trackingBack || _effects is null || _backProgress is null) return Task.CompletedTask;
        _trackingBack = false;
        return _backProgress.AnimateToAsync(_effects, 0f);
    }

    /// <summary>Commits the active preview. An expanded sheet with a partial anchor retracts to
    /// that anchor. Otherwise the sheet retains its preview scale during dismissal.</summary>
    public Task CompleteBackProgressAsync() => _trackingBack ? SettleBackAsync() : Task.CompletedTask;

    internal Task SettleBackAsync()
    {
        _trackingBack = false;
        if (State.CurrentValue != SheetValue.Expanded || !State.HasPartiallyExpandedState)
            return Dismiss(confirmBeforeHide: false);
        var collapse = State.PartialExpandAsync();
        return _backProgress is not null && _effects is not null
            ? Task.WhenAll(collapse, _backProgress.AnimateToAsync(_effects, 0f))
            : collapse;
    }

    private void ReleaseBackProgress()
    {
        _trackingBack = false;
        _backProgress = null;
    }
}
