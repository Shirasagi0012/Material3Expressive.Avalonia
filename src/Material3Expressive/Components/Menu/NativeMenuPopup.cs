using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

/// <summary>Separates the owner's logical open request from the template popup lifetime.</summary>
internal class NativeMenuPopup : Popup
{
    public static readonly StyledProperty<bool> RequestedOpenProperty =
        AvaloniaProperty.Register<NativeMenuPopup, bool>(nameof(RequestedOpen));

    public bool RequestedOpen { get => GetValue(RequestedOpenProperty); set => SetValue(RequestedOpenProperty, value); }
    protected override Type StyleKeyOverride => typeof(Popup);

    private NativeMenuMotion? _motion;
    private IDisposable? _ignorePointer;
    private bool _closing;

    protected virtual bool Animate => TemplatedParent is MenuItem item && MenuAppearance.GetAnimateSubmenus(item);

    public NativeMenuPopup()
    {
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
        if (_motion is null)
        {
            if (RequestedOpen)
            {
                if (Animate) OverlayOverflowStyle.Install(this);
                Open();
            }
            else Close();
            return;
        }

        // MenuItem clears selection immediately. Do not let a painted exit
        // intercept sibling input or activate a command after dismissal.
        if (RequestedOpen)
        {
            RestorePointer();
            if (TemplatedParent is MenuItem) _motion.PrepareForSelection();
        }
        else
        {
            _ignorePointer ??= SetValue(IsHitTestVisibleProperty, false, BindingPriority.Animation);
            if (TemplatedParent is MenuItem parent && Child is { IsKeyboardFocusWithin: true })
                parent.Focus();
        }
        _motion?.QueueTarget();
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (!RequestedOpen) SetCurrentValue(RequestedOpenProperty, true);
        if (Animate && TemplatedParent is Control anchor && Child is { } layer)
            _motion = new NativeMenuMotion(anchor, layer, () => RequestedOpen, FinishClose,
                nativePlacement: Placement != PlacementMode.Custom);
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
        RestorePointer();
        if (RequestedOpen) SetCurrentValue(RequestedOpenProperty, false);
    }

    private void RestorePointer()
    {
        _ignorePointer?.Dispose();
        _ignorePointer = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        FinishClose();
        base.OnDetachedFromVisualTree(e);
    }
}
