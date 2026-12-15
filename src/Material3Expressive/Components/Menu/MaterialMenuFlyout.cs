// Menu.kt at the fixed Material3 baseline; native lifetime adapter for Avalonia 12.1.5.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

/// <summary>A native menu flyout with Material scale and opacity transitions.</summary>
public class MaterialMenuFlyout : MenuFlyout
{
    public static readonly DirectProperty<MaterialMenuFlyout, bool> IsPresentedProperty =
        AvaloniaProperty.RegisterDirect<MaterialMenuFlyout, bool>(nameof(IsPresented), owner => owner.IsPresented);
    private bool _isPresented;
    /// <summary>Gets whether the native popup is presented. After an accepted close request, <see cref="FlyoutBase.IsOpen"/> becomes false
    /// while this property stays true until the exit transition finishes.</summary>
    public bool IsPresented { get => _isPresented; private set => SetAndRaise(IsPresentedProperty, ref _isPresented, value); }

    private MotionPresenter? _presenter;
    private NativeMenuMotion? _motion;
    private bool _targetOpen, _changingTarget, _finalizing;
    internal float AppearanceScale => (float)((_presenter?.RenderTransform as ScaleTransform)?.ScaleX ?? .8);
    internal float AppearanceAlpha => (float)(_presenter?.Opacity ?? 0);

    protected override Control CreatePresenter()
    {
        OverlayOverflowStyle.Install(Popup);
        _presenter = new MotionPresenter(this)
        {
            ItemsSource = Items,
            [!ItemsControl.ItemTemplateProperty] = this[!ItemTemplateProperty],
            [!ItemsControl.ItemContainerThemeProperty] = this[!ItemContainerThemeProperty],
            Opacity = 0,
            RenderTransform = new ScaleTransform(.8, .8)
        };
        return _presenter;
    }

    protected override bool ShowAtCore(Control placementTarget, bool showAtPointer = false)
    {
        if (_changingTarget) return true;
        if (_finalizing) return false;
        if (IsPresented && ReferenceEquals(Target, placementTarget))
        {
            if (_targetOpen) return true;
            var opening = new CancelEventArgs();
            base.OnOpening(opening);
            if (opening.Cancel) return false;
            SetTarget(true);
            return true;
        }
        if (IsPresented) CompleteClose();
        _targetOpen = true;
        // Register before Popup installs its light-dismiss handlers. Avalonia still
        // reports the anchor as attached while its detach notification is running.
        placementTarget.DetachedFromVisualTree += AnchorDetached;
        try { return base.ShowAtCore(placementTarget, showAtPointer); }
        finally
        {
            if (!IsPresented)
            {
                placementTarget.DetachedFromVisualTree -= AnchorDetached;
                _targetOpen = false;
            }
        }
    }

    private void AnchorDetached(object? sender, VisualTreeAttachmentEventArgs args)
    {
        if (IsPresented && ReferenceEquals(sender, Target)) CompleteClose();
    }

    protected override void OnOpened()
    {
        IsPresented = true;
        _motion = new NativeMenuMotion(Target!, Popup, () => _targetOpen, CompleteClose);
        base.OnOpened();
    }

    protected override bool HideCore(bool canCancel = true)
    {
        if (_changingTarget) return true;
        if (_finalizing) return false;
        if (!IsPresented) return base.HideCore(canCancel);
        if (Target?.IsAttachedToVisualTree() != true || !Popup.IsOpen)
        {
            CompleteClose();
            return true;
        }
        if (!_targetOpen) return true;
        if (canCancel)
        {
            var closing = new CancelEventArgs();
            base.OnClosing(closing);
            if (closing.Cancel) return false;
        }
        SetTarget(false);
        // The stock presenter closes its children on detach. Our visual tree
        // remains alive until the exit ends, so finish their logical dismissal now.
        foreach (var item in _presenter!.GetRealizedContainers().OfType<MenuItem>().Where(i => i.IsSubMenuOpen).ToArray())
            item.Close();
        return true;
    }

    protected override void OnClosing(CancelEventArgs args)
    {
        if (_finalizing) return;
        if (!IsPresented) { base.OnClosing(args); return; }
        // Native light-dismiss and Popup.Close reach this hook. Cancel native removal while
        // retaining the accepted close target; HideCore raises the user's Closing once.
        if (Target?.IsAttachedToVisualTree() != true) { CompleteClose(); return; }
        if (!Popup.IsOpen) Popup.SetCurrentValue(Avalonia.Controls.Primitives.Popup.IsOpenProperty, true);
        _ = HideCore();
        args.Cancel = IsPresented;
    }

    private void SetTarget(bool open)
    {
        _targetOpen = open;
        _motion?.RequestChanged();
        _changingTarget = true;
        try { SetCurrentValue(IsOpenProperty, open); }
        finally { _changingTarget = false; }
    }

    private void CompleteClose()
    {
        if (_finalizing) return;
        _finalizing = true;
        try
        {
            if (Target is { } anchor) anchor.DetachedFromVisualTree -= AnchorDetached;
            _motion?.Dispose();
            _motion = null;
            _targetOpen = false;
            IsPresented = false;
            _ = base.HideCore(false);
        }
        finally { _finalizing = false; }
    }

    private sealed class MotionPresenter(MaterialMenuFlyout owner) : MenuFlyoutPresenter
    {
        protected override Type StyleKeyOverride => typeof(MenuFlyoutPresenter);
        public override void Close() { SelectedIndex = -1; owner.Hide(); }
    }
}
