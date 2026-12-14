using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Foundation.Overlays;

/// <summary>
/// A host-supplied continuous back gesture on the frontmost participating overlay.
/// Call on the UI thread. Dispose to cancel. A gesture never transfers to another popup.
/// </summary>
public sealed class OverlayBackGesture : IDisposable
{
    private static readonly AttachedProperty<OverlayBackGesture?> CurrentProperty =
        AvaloniaProperty.RegisterAttached<Popup, OverlayBackGesture?>("Current", typeof(OverlayBackGesture));

    private readonly TopLevel _window;
    private readonly Panel _layer;
    private readonly Popup _popup;
    private readonly IOverlayBackTarget _target;
    private double? _firstTouchY;
    private bool _committing;

    private OverlayBackGesture(TopLevel window, Panel layer, Popup popup, IOverlayBackTarget target)
    {
        _window = window;
        _layer = layer;
        _popup = popup;
        _target = target;
        popup.SetValue(CurrentProperty, this);
        popup.Closed += Closed;
        layer.Children.CollectionChanged += LayerChanged;
        window.AddHandler(TopLevel.BackRequestedEvent, NativeBack, handledEventsToo: true);
    }

    /// <summary>Start only if the frontmost back handler accepts a preview and has no other gesture.</summary>
    public static bool TryBegin(TopLevel window, [NotNullWhen(true)] out OverlayBackGesture? gesture)
    {
        gesture = null;
        if (OverlayBack.Layer(window) is not Panel layer ||
            OverlayBack.TopHost(layer, forBack: true)?.Parent is not Popup { IsOpen: true } popup ||
            popup.GetValue(OverlayBack.TargetProperty) is not { CanPreviewBack: true } target ||
            popup.GetValue(CurrentProperty) is not null)
            return false;
        gesture = new(window, layer, popup, target);
        return true;
    }

    /// <summary>Supply raw progress in [0, 1]. Returns false after cancellation or loss of the target.</summary>
    public bool Update(float progress) => Update(progress, fromLeftEdge: false, touchY: 0);

    /// <summary>Supply the physical swipe edge and the window-relative touch height in DIP.
    /// Use this overload for every sample, including the first point.</summary>
    public bool Update(float progress, bool fromLeftEdge, double touchY)
    {
        var fraction = PredictiveBack.Transform(progress);
        if (!double.IsFinite(touchY)) throw new ArgumentOutOfRangeException(nameof(touchY));
        if (!CheckTarget()) return false;
        _firstTouchY ??= touchY;
        _target.PreviewBack(new(fraction, fromLeftEdge, touchY - _firstTouchY.Value));
        return true;
    }

    /// <summary>
    /// Dispatch one ordinary back request. True means handled, including an application veto.
    /// Omit this call when the platform already raises BackRequested on completion.
    /// </summary>
    public bool Commit()
    {
        if (!CheckTarget()) return false;
        // Keep ownership during callbacks. A reentrant request must not
        // start a second preview that the first one would then reset.
        _committing = true;
        var request = new RoutedEventArgs(TopLevel.BackRequestedEvent);
        try
        {
            _window.RaiseEvent(request);
            return request.Handled;
        }
        finally { Finish(request.Handled); }
    }

    /// <summary>Restore the current entrance frame without requesting dismissal.</summary>
    public void Cancel() => Finish(false);

    public void Dispose() => Cancel();

    internal static void CancelFor(Popup popup) => popup.GetValue(CurrentProperty)?.Cancel();

    private void NativeBack(object? sender, RoutedEventArgs e)
    {
        if (!_committing) Finish(e.Handled);
    }
    private void Closed(object? sender, EventArgs e) => Cancel();
    private void LayerChanged(object? sender, NotifyCollectionChangedEventArgs e) => CheckTarget();

    private bool CheckTarget()
    {
        if (_committing || _popup.GetValue(CurrentProperty) != this) return false;
        if (_target.CanPreviewBack && OverlayBack.TopHost(_layer, forBack: true)?.Parent == _popup) return true;
        Cancel();
        return false;
    }

    private void Finish(bool committed)
    {
        if (_popup.GetValue(CurrentProperty) != this) return;
        _popup.ClearValue(CurrentProperty);
        _popup.Closed -= Closed;
        _layer.Children.CollectionChanged -= LayerChanged;
        _window.RemoveHandler(TopLevel.BackRequestedEvent, NativeBack);
        _target.EndBackPreview(committed);
    }
}
