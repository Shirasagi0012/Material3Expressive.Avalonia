using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Overlays;

internal readonly record struct BackPreview(float Fraction, bool FromLeftEdge, double TouchDeltaY);

// A popup target belongs to one actual host. Mount order in PopupOverlayLayer,
// including ZIndex, decides priority rather than the order of event subscription.
internal interface IOverlayBackTarget
{
    bool HandlesBack { get; }
    bool CanPreviewBack { get; }
    void PreviewBack(BackPreview preview);
    void EndBackPreview(bool committed) => PreviewBack(default);
}

internal static class OverlayBack
{
    internal static readonly AttachedProperty<IOverlayBackTarget?> TargetProperty =
        AvaloniaProperty.RegisterAttached<Popup, IOverlayBackTarget?>("Target", typeof(OverlayBack));

    internal static OverlayPopupHost? TopHost(Visual layer, bool forBack = false) =>
        layer.GetVisualChildren().OfType<OverlayPopupHost>()
            .Where(host => !forBack || host.Parent is Popup popup &&
                (popup.Child is ModalPresenter || popup.GetValue(TargetProperty)?.HandlesBack == true))
            .OrderBy(host => host.ZIndex).LastOrDefault();

    // Avalonia keeps PopupOverlayLayer internal. Enter the layer through one
    // of its live hosts instead of depending on a template name or a private API.
    internal static Visual? Layer(TopLevel window) =>
        window.GetVisualDescendants().OfType<OverlayPopupHost>().FirstOrDefault()?.GetVisualParent();

    internal static Popup? ActivePopup(TopLevel window) =>
        Layer(window) is { } layer ? TopHost(layer, forBack: true)?.Parent as Popup : null;

    internal static bool HasPriorityOver(Visual content)
    {
        var host = content.GetVisualAncestors().OfType<OverlayPopupHost>().FirstOrDefault();
        var layer = host?.GetVisualParent() ?? (TopLevel.GetTopLevel(content) is { } window ? Layer(window) : null);
        return layer is not null && TopHost(layer, forBack: true) is { } top && top != host;
    }
}
