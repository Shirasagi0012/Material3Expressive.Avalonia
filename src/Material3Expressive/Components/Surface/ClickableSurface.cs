using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>A Material surface with click and command handling, without button padding or shape defaults.</summary>
public class ClickableSurface : Button
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<ClickableSurface>();
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly StyledProperty<double> TonalElevationProperty = MaterialSurface.TonalElevationProperty.AddOwner<ClickableSurface>();
    public static readonly StyledProperty<double> ShadowElevationProperty = MaterialSurface.ShadowElevationProperty.AddOwner<ClickableSurface>();
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<ClickableSurface, MaterialInteractionSource?>(nameof(InteractionSource));

    public double TonalElevation { get => GetValue(TonalElevationProperty); set => SetValue(TonalElevationProperty, value); }
    public double ShadowElevation { get => GetValue(ShadowElevationProperty); set => SetValue(ShadowElevationProperty, value); }
    /// <summary>The shared input and feedback stream. Null uses a private source.</summary>
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }

    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionSource? _source;
    private SelectableKeyActivation _activation;

    static ClickableSurface() => TemplateProperty.OverrideDefaultValue<ClickableSurface>(null);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ConnectSource();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _activation.Cancel();
        MaterialInteraction.GetOrCreate(this).ConnectSource(null);
        _source = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InteractionSourceProperty) ConnectSource();
        if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled) _activation.Cancel();
    }

    private void ConnectSource()
    {
        if (!this.IsAttachedToVisualTree()) return;
        var source = InteractionSource ?? _localSource;
        if (ReferenceEquals(source, _source)) return;
        var replacing = _source is not null;
        if (replacing && _activation.IsActive)
        {
            _activation.Cancel();
            // AbstractClickableNode.disposeInteractions cancels pending key activation on
            // source replacement. Reset Button's pressed flag without moving actual focus.
            base.OnLostFocus(new FocusChangedEventArgs(LostFocusEvent));
        }
        var controller = MaterialInteraction.GetOrCreate(this);
        controller.ConnectSource(null);
        _source = source;
        controller.ConnectSource(source);
        if (replacing) controller.ResetSourceIndication();
    }

    protected override void OnKeyDown(KeyEventArgs e) => _activation.KeyDown(this, e, base.OnKeyDown);
    protected override void OnKeyUp(KeyEventArgs e) => _activation.KeyUp(this, e, base.OnKeyUp, OnClick);

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        _activation.Cancel();
        base.OnLostFocus(e);
    }

    protected override void OnClick()
    {
        if (!_activation.SuppressClick && IsEffectivelyEnabled) base.OnClick();
    }

    internal bool CanRequestActivation => !_activation.SuppressClick && IsEffectivelyEnabled;
    protected override AutomationPeer OnCreateAutomationPeer() => new SurfacePeer(this);
    private protected class SurfacePeer(ClickableSurface owner) : ButtonAutomationPeer(owner)
    {
        // Surface does not prescribe a semantic role. Its invoke pattern remains available.
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
    }
}
