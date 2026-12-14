// SearchBar.kt / DockedSearchBarLayoutImpl: physical-pixel constraints and sequential slot measurement.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

internal class ExpandedSearchBarLayout : Panel
{
    public static readonly StyledProperty<double> MinimumResultsHeightProperty = DockedSearchResultsLayout.MinimumResultsHeightProperty.AddOwner<ExpandedSearchBarLayout>();
    public static readonly StyledProperty<double> MaximumWindowHeightFractionProperty = DockedSearchResultsLayout.MaximumWindowHeightFractionProperty.AddOwner<ExpandedSearchBarLayout>();
    public double MinimumResultsHeight { get => GetValue(MinimumResultsHeightProperty); set => SetValue(MinimumResultsHeightProperty, value); }
    public double MaximumWindowHeightFraction { get => GetValue(MaximumWindowHeightFractionProperty); set => SetValue(MaximumWindowHeightFractionProperty, value); }
    protected (Rect? Collapsed, Size Window, float Progress) Inputs;
    static ExpandedSearchBarLayout() => AffectsMeasure<ExpandedSearchBarLayout>(MinimumResultsHeightProperty, MaximumWindowHeightFractionProperty);
    internal void SetInputs(Rect? collapsed, Size window, float progress)
    {
        var inputs = (collapsed, window, progress);
        if (Inputs == inputs) return;
        Inputs = inputs; InvalidateMeasure();
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var maximum = MathUtils.DipToPx((float)Inputs.Window.Height * (float)MaximumWindowHeightFraction, (float)scale);
        var collapsedHeight = MathUtils.DipToPx(Inputs.Collapsed?.Height ?? 0, scale);
        var animatedMaximum = MathUtils.LerpRoundToInt(collapsedHeight, maximum, Math.Max(0, Inputs.Progress)) / scale;
        var maxHeight = Math.Min(availableSize.Height, animatedMaximum);
        var minHeight = Math.Min(maxHeight, Math.Min(maximum, MathUtils.DipToPx(MinimumResultsHeight, scale)) / scale);
        var maxWidth = Math.Min(availableSize.Width, Inputs.Collapsed?.Width ?? availableSize.Width);
        var input = Children[0];
        input.Measure(new Size(maxWidth, maxHeight));
        var results = Children[1];
        results.Measure(new Size(input.DesiredSize.Width, Math.Max(0, maxHeight - input.DesiredSize.Height)));
        return new(Math.Max(input.DesiredSize.Width, results.DesiredSize.Width), Math.Clamp(input.DesiredSize.Height + results.DesiredSize.Height, minHeight, maxHeight));
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        Children[0].Arrange(new Rect(default(Point), Children[0].DesiredSize));
        Children[1].Arrange(new Rect(new Point(0, Children[0].DesiredSize.Height), Children[1].DesiredSize));
        return finalSize;
    }
}

// The existing modal presenter supplies focus isolation, nested-popup ownership and restoration.
// Only the search-specific physical position and outside-press timing live here.
internal sealed class SearchBarPopupPresenter : ModalPresenter
{
    private bool _clipToWindow, _usePlatformWidth;
    private Thickness _insets;
    private bool _consumeOutside = true;
    private TopLevel? _inputRoot;
    private Point _anchor;
    private Color _scrim;
    private float _progress;
    private SearchBarScrimButton? _scrimButton;
    private SearchBarPopupPositioner? _positioner;
    private IDisposable? _scrimBackground;
    internal event EventHandler? OutsidePressed;
    internal event EventHandler? ScrimInvoked;
    protected override bool BypassFlowDirectionPolicies => true;
    internal void SetInsets(Thickness insets)
    {
        if (_insets == insets) return;
        _insets = insets;
        InvalidateMeasure();
        InvalidateArrange();
    }

    internal void SetPopupConstraints(bool clip, bool usePlatformWidth, bool consumeOutside)
    {
        if (_consumeOutside != consumeOutside)
        {
            _consumeOutside = consumeOutside;
            Background = consumeOutside ? Brushes.Transparent : null;
            UpdateScrimBackground();
        }
        if (_usePlatformWidth != usePlatformWidth)
        {
            _usePlatformWidth = usePlatformWidth;
            InvalidateMeasure();
        }
        if (_clipToWindow == clip) return;
        _clipToWindow = clip;
        InvalidateArrange();
    }
    public SearchBarPopupPresenter()
    {
        // Like TooltipBox/Menu, opt in on an ancestor of the opacity-bearing layers.
        // Compose graphicsLayer alpha composites the entire subtree, including custom Skia draws.
        RenderOptions.SetRequiresFullOpacityHandling(this, true);
        EscapeOnKeyDown = true;
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!_consumeOutside || !IsOutside(e)) return;
            e.Handled = true;
            OutsidePressed?.Invoke(this, EventArgs.Empty);
        }, RoutingStrategies.Bubble);
    }
    private bool IsOutside(PointerEventArgs e)
    {
        return Children.Count != 0 && !Children[^1].Bounds.Contains(e.GetPosition(this));
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _inputRoot = TopLevel.GetTopLevel(this);
        _inputRoot?.AddHandler(PointerPressedEvent, ObserveOutsidePress, RoutingStrategies.Tunnel, true);
        _inputRoot?.AddHandler(KeyDownEvent, OnUnhandledEscape, RoutingStrategies.Bubble);
    }

    private void OnUnhandledEscape(object? sender, KeyEventArgs e)
    {
        // Nonfocusable layers never receive the key themselves. Core sends
        // unhandled Escape to the docked content's unconditional BackHandler.
        if (CapturesFocus || e.Key != Key.Escape || !IsActiveModal() || OverlayBack.HasPriorityOver(this)) return;
        e.Handled = true;
        RequestDismissal(DismissReason.Escape);
    }

    private void ObserveOutsidePress(object? sender, PointerPressedEventArgs e)
    {
        if (!_consumeOutside && IsActiveModal() && IsOutside(e))
            OutsidePressed?.Invoke(this, EventArgs.Empty);
    }

    internal void SetScrimButton(SearchBarScrimButton? button, SearchBarPopupPositioner? positioner)
    {
        _scrimBackground?.Dispose(); _scrimBackground = null; _progress = float.NaN;
        if (_scrimButton is not null) _scrimButton.Click -= ScrimClicked;
        _scrimButton = button; _positioner = positioner;
        if (button is not null) button.Click += ScrimClicked;
    }
    private void ScrimClicked(object? sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.Source, _scrimButton)) ScrimInvoked?.Invoke(this, EventArgs.Empty);
    }
    internal void SetScrim(Color color, float progress)
    {
        if (_scrim == color && _progress == progress) return;
        _scrim = color; _progress = progress;
        if (_scrimButton is null) return;
        var hasScrim = color != Colors.Transparent;
        if (_scrimButton.HasScrim != hasScrim) InvalidateMeasure();
        _scrimButton.HasScrim = hasScrim;
        _positioner?.SetOffset(hasScrim ? _anchor : null);
        UpdateScrimBackground();
    }

    private void UpdateScrimBackground()
    {
        if (_scrimButton is null) return;
        _scrimBackground?.Dispose();
        var brush = _consumeOutside || _scrimButton.HasScrim ? new SolidColorBrush(_scrim, _progress) : null;
        _scrimBackground = _scrimButton.SetValue(Button.BackgroundProperty, brush, BindingPriority.Animation);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _inputRoot?.RemoveHandler(PointerPressedEvent, ObserveOutsidePress);
        _inputRoot?.RemoveHandler(KeyDownEvent, OnUnhandledEscape);
        _inputRoot = null;
        _scrimBackground?.Dispose(); _scrimBackground = null; _progress = float.NaN;
        base.OnDetachedFromVisualTree(e);
    }
    internal void SetAnchor(Point anchor)
    {
        if (_anchor == anchor) return;
        _anchor = anchor;
        if (_scrimButton?.HasScrim == true) _positioner?.SetOffset(anchor);
        InvalidateArrange();
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        // ComposeSceneLayerMeasurePolicy selects the width class before
        // intersecting it with the platform-inset viewport.
        var constraint = availableSize.Deflate(_insets);
        if (_usePlatformWidth) constraint = constraint.WithWidth(Math.Min(constraint.Width, PopupLayout.PlatformWidth(availableSize)));
        foreach (var child in Children) child.Measure(constraint);
        return availableSize;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        // ExpandedDockedSearchBarImpl returns the collapsed topLeft verbatim
        // (or zero for a scrim). Popup.skiko.kt adds the physical inset once.
        var anchor = _scrimButton?.HasScrim == true ? default : _anchor;
        var viewport = finalSize.Deflate(_insets);
        foreach (var child in Children)
        {
            var point = PopupOrigin(this, anchor, child.DesiredSize, viewport, _clipToWindow);
            child.Arrange(new Rect(point + new Point(_insets.Left, _insets.Top), child.DesiredSize));
        }
        return finalSize;
    }

    internal static Point PopupOrigin(Control host, Point anchor, Size content, Size window, bool clip)
    {
        var scale = LayoutHelper.GetLayoutScale(host);
        int Pixel(double dip) => MathUtils.DipToPx(dip, scale);
        var origin = new PixelPoint(Pixel(anchor.X), Pixel(anchor.Y));
        if (clip) origin = PopupLayout.ClipPosition(origin, new(Pixel(content.Width), Pixel(content.Height)),
            new(Pixel(window.Width), Pixel(window.Height)));
        return new(origin.X / scale, origin.Y / scale);
    }
}

// The clickable scrim is an ancestor so its existing Surface indication draws after content.
// Without a scrim it remains a layout host; outside presses are handled by the modal presenter.
internal sealed class SearchBarScrimButton : Button
{
    public static readonly StyledProperty<bool> HasScrimProperty = AvaloniaProperty.Register<SearchBarScrimButton, bool>(nameof(HasScrim));
    public bool HasScrim { get => GetValue(HasScrimProperty); set => SetValue(HasScrimProperty, value); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { if (HasScrim) base.OnPointerPressed(e); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { if (HasScrim) base.OnPointerReleased(e); }
    protected override void OnClick() { if (HasScrim) base.OnClick(); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HasScrimProperty) Focusable = HasScrim;
    }
}

internal sealed class SearchBarPopupPositioner : Decorator
{
    private Point? _offset;
    protected override bool BypassFlowDirectionPolicies => true;

    internal void SetOffset(Point? offset)
    {
        if (_offset == offset) return;
        if (_offset.HasValue != offset.HasValue) InvalidateMeasure();
        _offset = offset;
        InvalidateArrange();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var content = base.MeasureOverride(availableSize);
        return _offset.HasValue ? availableSize : content;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_offset is not { } anchor || Child is not { } child) return base.ArrangeOverride(finalSize);
        // Only the scrim has an inner Box.offset, relative to TopStart.
        var offset = SearchBarPopupPresenter.PopupOrigin(this, anchor, child.DesiredSize, finalSize, clip: false);
        if (FlowDirection == FlowDirection.RightToLeft)
            offset = new Point(finalSize.Width - child.DesiredSize.Width - offset.X, offset.Y);
        child.Arrange(new Rect(offset, child.DesiredSize));
        return finalSize;
    }
}

internal sealed class SearchResultsColumn : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var height = 0d; var width = 0d;
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, Math.Max(0, availableSize.Height - height)));
            height += child.DesiredSize.Height; width = Math.Max(width, child.DesiredSize.Width);
        }
        return new(width, height);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0d;
        foreach (var child in Children)
        {
            child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height)); y += child.DesiredSize.Height;
        }
        return finalSize;
    }
}
