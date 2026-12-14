// WideNavigationRail.kt / ModalWideNavigationRailContent, pinned AndroidX and Core.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

public partial class ModalWideNavigationRail
{
    private Control? _backContent;
    private AnimationChildScope? _backScope;
    private Animatable<float>? _backProgress;
    private bool _edgeMatches, _backCommitted;
    private ScaleTransform? _outerScale, _innerScale;
    private IDisposable? _surfaceTransform, _contentTransform;

    bool IOverlayBackTarget.HandlesBack => true;
    bool IOverlayBackTarget.CanPreviewBack => IsModalVisible && ShouldDismissOnBackPress &&
        State.TargetValue == WideNavigationRailValue.Expanded && !_dragging && !_dismissAtAnchor &&
        _surface is not null && _backContent is not null && _attachScope is { Lifetime.IsCancellationRequested: false };

    void IOverlayBackTarget.PreviewBack(BackPreview preview)
    {
        if (_backProgress is null)
        {
            _backScope = _attachScope!.CreateChild("Modal rail back");
            _backProgress = new Animatable<float>(new FloatConverter(), 0f, .01f);
            _backScope.SubscribeValue(_backProgress, _ => _overlay?.InvalidateArrange());
        }
        _edgeMatches = preview.FromLeftEdge != (FlowDirection == FlowDirection.RightToLeft);
        _ = _backProgress.SnapToAsync(preview.Fraction);
        _overlay?.InvalidateArrange(); // The edge can change at the same fraction.
    }

    void IOverlayBackTarget.EndBackPreview(bool committed)
    {
        if (_backProgress is null || _backScope is null || _backScope.Lifetime.IsCancellationRequested) return;
        // The platform invokes the ordinary dismissal first. An application
        // may consume BackRequested while choosing to leave the rail open.
        _backCommitted = committed && State.TargetValue == WideNavigationRailValue.Collapsed;
        if (!_backCommitted) _ = _backProgress.AnimateToAsync(_backScope, 0f);
    }

    internal void ArrangeBackPreview(float density)
    {
        if (_backProgress is null || _surface is null || _backContent is null) return;
        var progress = _backProgress.Value;
        if (progress <= 0f)
        {
            ClearBackTransforms();
            return;
        }

        // Avalonia mirrors both logical pivots. The outer surface pivots at
        // Start, and the inner layout preserves aspect ratio at the opposite edge.
        var outer = Scale(_surface.Bounds.Size);
        var inner = Scale(_backContent.Bounds.Size);
        _outerScale ??= new ScaleTransform();
        _innerScale ??= new ScaleTransform();
        _outerScale.ScaleX = outer.X;
        _outerScale.ScaleY = outer.Y;
        _innerScale.ScaleX = inner.X == 0 ? 1 : inner.Y / inner.X;
        _surfaceTransform ??= _surface.SetValue(RenderTransformProperty, _outerScale, BindingPriority.Animation);
        _contentTransform ??= _backContent.SetValue(RenderTransformProperty, _innerScale, BindingPriority.Animation);

        (float X, float Y) Scale(Size size)
        {
            var width = (float)size.Width * density;
            var height = (float)size.Height * density;
            var dx = Math.Min(24f * density, width) * progress;
            var dy = Math.Min(48f * density, height) * progress;
            return (width > 0 ? 1f + (_edgeMatches ? dx : -dx) / width : 1f,
                height > 0 ? 1f - dy / height : 1f);
        }
    }

    private void ClearBackTransforms()
    {
        _surfaceTransform?.Dispose(); _surfaceTransform = null;
        _contentTransform?.Dispose(); _contentTransform = null;
    }

    private void ReleaseBackPreview()
    {
        _backScope?.Dispose(); _backScope = null;
        _backProgress = null;
        _backCommitted = false;
        OverlayBackGesture.CancelFor(_popup);
        ClearBackTransforms();
    }
}
