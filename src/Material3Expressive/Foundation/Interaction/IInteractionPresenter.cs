using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Foundation.Interaction;

/// <summary>The attached visual owns the live style values and the effects driven by its controller.</summary>
internal interface IInteractionPresenter
{
    Control Visual { get; }
    bool ObserveHandledFocus { get; }
    bool IsRippleMirrored { get; }
    double StateLayerOpacity(InteractionState interaction);
    void OnInteractionFrame();
    void OnInteractionChanged();
    void DeferShapeInteraction();
    void UpdateElevation(Control owner, MaterialInteractionController controller, bool updateInteraction,
        AvaloniaProperty? changedProperty = null);
    void ResetMotion();
}
