// BottomSheet.kt / PredictiveBackHandler and internal/BackHandler.kt at the pinned baseline.
using System.ComponentModel;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public partial class BottomSheet
{
    private static readonly CubicBezierEasing BackEasing = new(.1f, .1f, 0f, 1f);
    private Animatable<float>? _backProgress;
    private bool _trackingBack;
    internal float BackProgress => _backProgress?.Value ?? 0f;

    /// <summary>Applies a host back gesture sample in [0, 1]. Returns false if this sheet
    /// cannot handle back. The physical swipe edge does not affect a bottom sheet.</summary>
    public bool TryUpdateBackProgress(float progress)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        if (_effects is null || StandardPeekHeight is not null || !State.IsVisible ||
            !(TemplatedParent is ModalBottomSheet modal ? modal.CanTrackBack : BackHandlerEnabled)) return false;
        if (_backProgress is null)
        {
            _backProgress = new Animatable<float>(new FloatConverter(), 0f, .01f, "Bottom sheet back progress");
            _backProgress.PropertyChanged += BackProgressChanged;
        }
        _trackingBack = true;
        _ = _backProgress.SnapToAsync((float)BackEasing.Ease(progress));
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

    private void BackProgressChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Animatable<float>.Value)) _layout?.InvalidateArrange();
    }

    private void ReleaseBackProgress()
    {
        _trackingBack = false;
        if (_backProgress is not null) _backProgress.PropertyChanged -= BackProgressChanged;
        _backProgress = null;
    }
}
