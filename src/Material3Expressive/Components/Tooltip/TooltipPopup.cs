using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

// BasicTooltipBox and Label share one nonfocusable, unclipped popup.
// The owners still decide when to compose it and which content to animate.
internal sealed class TooltipPopup : Popup
{
    private readonly Control _owner;
    private readonly TooltipPresenter _presenter;
    private readonly List<Visual> _ancestors = [];
    private PlatformWindowInsets? _insets;
    private TopLevel? _window;
    private Thickness _padding;

    protected override Type StyleKeyOverride => typeof(Popup);
    internal TooltipAnchorPosition? CaretPosition { get; set; } = TooltipAnchorPosition.Above;

    internal TooltipPopup(Control owner, TooltipPresenter presenter, Control root)
    {
        _owner = owner;
        _presenter = presenter;
        Child = root;
        ShouldUseOverlayLayer = true;
        IsLightDismissEnabled = false;
        TakesFocusFromNativeControl = false;
        Placement = PlacementMode.Custom;
        CustomPopupPlacementCallback = PlacePopup;
        OverlayOverflowStyle.Install(this);
        Closed += OnClosed;
    }

    internal void ShowFor(TopLevel window)
    {
        if (IsOpen) { UpdatePosition(); return; }
        PlacementTarget = _owner;
        _window = window;
        _insets = new PlatformWindowInsets(window, UpdateViewport);
        _presenter.PropertyChanged += OnPresenterChanged;
        _owner.LayoutUpdated += OnLayout;
        foreach (var ancestor in _owner.GetVisualAncestors())
        {
            _ancestors.Add(ancestor);
            ancestor.PropertyChanged += OnAncestorChanged;
            if (ancestor.RenderTransform is IMutableTransform transform) transform.Changed += OnTransformChanged;
        }
        UpdateViewport();
        Open();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _insets?.Dispose();
        _insets = null;
        _window = null;
        _presenter.PropertyChanged -= OnPresenterChanged;
        if (_presenter.Child is { } child) MaterialWindowInsets.SetSceneInsets(child, null);
        _owner.LayoutUpdated -= OnLayout;
        foreach (var ancestor in _ancestors)
        {
            ancestor.PropertyChanged -= OnAncestorChanged;
            if (ancestor.RenderTransform is IMutableTransform transform) transform.Changed -= OnTransformChanged;
        }
        _ancestors.Clear();
    }

    private void OnAncestorChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == Visual.RenderTransformProperty)
        {
            if (change.OldValue is IMutableTransform old) old.Changed -= OnTransformChanged;
            if (change.NewValue is IMutableTransform next) next.Changed += OnTransformChanged;
        }
        if (change.Property == Visual.RenderTransformProperty || change.Property == Visual.RenderTransformOriginProperty
            || change.Property == Visual.BoundsProperty || change.Property == Visual.HasMirrorTransformProperty)
            UpdatePosition();
    }

    private void OnTransformChanged(object? sender, EventArgs e) => UpdatePosition();

    private void OnLayout(object? sender, EventArgs e) => UpdatePosition();

    private void OnPresenterChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ContentPresenter.ChildProperty) return;
        // Explicit control content may be a logical child of the anchor.
        if (e.OldValue is Control old) MaterialWindowInsets.SetSceneInsets(old, null);
        if (e.NewValue is Control next) MaterialWindowInsets.SetSceneInsets(next, _padding);
    }

    private void UpdateViewport()
    {
        _padding = _insets!.Read(usePlatformInsets: true);
        if (_presenter.Child is { } child) MaterialWindowInsets.SetSceneInsets(child, _padding);
        var viewport = _window!.ClientSize.Deflate(_padding);
        MaxWidth = viewport.Width;
        MaxHeight = viewport.Height;
        UpdatePosition(force: true);
    }

    internal void UpdatePosition(bool force = false)
    {
        if (_window is null) return;
        if (force) PlacementRect = null;
        PlacementRect = BoundsInWindow(_owner, _window);
    }

    private void PlacePopup(CustomPopupPlacement placement)
    {
        var window = _window!;
        var density = window.RenderScaling;
        var layout = new PopupLayout(window, _padding);
        var bounds = BoundsInWindow(_owner, window);
        var rtl = _owner.FlowDirection == FlowDirection.RightToLeft;
        var provider = _owner is TooltipBox box
            ? box.PositionProvider ?? TooltipDefaults.CreatePositionProvider(box.AnchorPosition, box.Spacing, density)
            : TooltipDefaults.CreatePositionProvider(renderScaling: density);
        // TooltipPositionProviderImpl (Tooltip.kt) captures LocalWindowInfo.containerSize.
        // The legacy providers and external implementations receive Popup's windowSize.
        var full = new PopupLayout(window, default);
        var size = provider is TooltipDefaults.PositionProvider ? full.WindowSize : layout.WindowSize;
        var point = provider.CalculatePosition(layout.AnchorBounds(bounds), size, rtl, layout.ToPixels(placement.PopupSize));
        var origin = layout.Place(placement, point, rtl, clip: false);

        // Tooltip.kt layoutCaret uses screen positions and the full container,
        // even though Popup.skiko.kt passes inset-relative bounds to providers.
        _presenter.SetValue(TooltipCaret.PlacementProperty,
            new TooltipCaretPlacement(full.AnchorBounds(bounds), full.WindowSize, origin, CaretPosition, rtl, density));
    }

    public static Rect BoundsInWindow(Control owner, TopLevel topLevel)
    {
        // BasicTooltipBox puts Popup and WrappedAnchor in an unmodified outer Box. The
        // modifier belongs to WrappedAnchor: its render transform does not move the Popup's
        // anchor. Ancestor transforms do participate in Core Popup.positionInWindow().
        var parent = owner.GetVisualParent()!;
        var origin = parent.HasMirroredCoordinates(topLevel) ? owner.Bounds.TopRight : owner.Bounds.TopLeft;
        return new Rect(parent.TranslatePoint(origin, topLevel)!.Value, owner.Bounds.Size);
    }
}

internal sealed class TooltipPresenter : ContentPresenter
{
    // Fixed Core material3/l10n/*.kt, a9e47e8aa04c, Apache-2.0.
    internal static readonly MaterialTranslations Strings = new("Material3Expressive.Components.Tooltip.TooltipStrings.json");

    public TooltipPresenter() => AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Assertive);
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    private sealed class Peer(TooltipPresenter owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ToolTip;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name
            ? name : Strings.Get("TooltipPaneDescription");
    }
}
