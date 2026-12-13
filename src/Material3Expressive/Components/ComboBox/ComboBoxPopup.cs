// ExposedDropdownMenu / DropdownMenuContent at the fixed Material3 baseline.
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal sealed class ComboBoxPopup : Popup
{
    public static readonly StyledProperty<bool> RequestedOpenProperty =
        AvaloniaProperty.Register<ComboBoxPopup, bool>(nameof(RequestedOpen));

    public bool RequestedOpen { get => GetValue(RequestedOpenProperty); set => SetValue(RequestedOpenProperty, value); }
    protected override Type StyleKeyOverride => typeof(Popup);

    private NativeMenuMotion? _motion;
    private bool _closing;

    public ComboBoxPopup()
    {
        CustomPopupPlacementCallback = PlaceMenu;
        Opened += OnOpened;
        Closed += OnClosed;
        AddClosing(this, OnClosing);
    }

    // The native item-selection and light-dismiss paths call nonvirtual Popup.Close().
    // Avalonia 12.1.5 uses this same cancellable event for PopupFlyoutBase.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "add_Closing")]
    private static extern void AddClosing(Popup popup, EventHandler<CancelEventArgs> handler);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RequestedOpenProperty) return;
        if (RequestedOpen && !IsOpen) Open();
        else if (!RequestedOpen && _motion is null) Close();
        else _motion?.QueueTarget();
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _motion = new NativeMenuMotion((Control)TemplatedParent!, Child!, () => RequestedOpen, FinishClose, nativePlacement: false);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closing || _motion is null || !this.IsAttachedToVisualTree()) return;
        e.Cancel = true;
        if (!IsOpen) SetCurrentValue(IsOpenProperty, true);
        SetCurrentValue(RequestedOpenProperty, false);
        _motion?.QueueTarget();
    }

    private void FinishClose()
    {
        _closing = true;
        try { Close(); }
        finally { _closing = false; }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _motion?.Dispose();
        _motion = null;
        if (RequestedOpen) SetCurrentValue(RequestedOpenProperty, false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        FinishClose();
        base.OnDetachedFromVisualTree(e);
    }

    private void PlaceMenu(CustomPopupPlacement placement)
    {
        if (TopLevel.GetTopLevel(placement.Target) is not { } window) return;
        var density = window.RenderScaling;
        int Pixel(double dip) => MathUtils.DipToPx(dip, density);
        var anchor = placement.AnchorRectangle;
        var rtl = placement.Target.FlowDirection == FlowDirection.RightToLeft;
        var provider = new ExposedDropdownMenuPositionProvider(density);
        var position = provider.CalculatePosition(
            new(Pixel(anchor.X), Pixel(anchor.Y), Pixel(anchor.Width), Pixel(anchor.Height)),
            new(Pixel(window.ClientSize.Width), Pixel(window.ClientSize.Height)), rtl,
            new(Pixel(placement.PopupSize.Width), Pixel(placement.PopupSize.Height)));
        if (Child is { } layer)
            layer.RenderTransformOrigin = rtl
                ? new RelativePoint(1 - provider.TransformOrigin.Point.X, provider.TransformOrigin.Point.Y, RelativeUnit.Relative)
                : provider.TransformOrigin;
        placement.AnchorRectangle = new Rect(position.X / density, position.Y / density, 0, 0);
        placement.Anchor = rtl ? PopupAnchor.TopRight : PopupAnchor.TopLeft;
        placement.Gravity = rtl ? PopupGravity.BottomLeft : PopupGravity.BottomRight;
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
    }
}
