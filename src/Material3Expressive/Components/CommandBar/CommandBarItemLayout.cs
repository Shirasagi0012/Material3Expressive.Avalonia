using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

/// <summary>Template layout for native command buttons, with a separate indicator and ripple area.</summary>
internal sealed partial class CommandBarItemLayout : Panel
{
    public static readonly FuncValueConverter<Color, IBrush> ContentBrushConverter =
        new(static color => new ImmutableSolidColorBrush(color));

    public static IMultiValueConverter OverflowMinHeightConverter { get; } = new FuncMultiValueConverter<object?, object?>(
        (IReadOnlyList<object?> values) => values[0] is true ? values[2] : values[1]);

    private Button? _owner;
    private SelectionIndicatorAnimation? _selectionAnimation;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TemplatedParent is not Button owner)
            return;

        _owner = owner;
        owner.PropertyChanged += OwnerPropertyChanged;
        InitializeSelection();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // CommandBar rebuilds OverflowItems on SizeChanged. Its focused command
        // detaches before Avalonia clears focus, even when the popup stays open.
        if (IsInOverflow && _owner is { IsFocused: true } focused && focused.Classes.Contains(":focus-visible") &&
            e.AttachmentPoint?.FindAncestorOfType<OverlayPopupHost>() is { } popup)
        {
            var lostOnRemoval = false;
            IInputElement? fallback = null;
            void OnLostFocus(object? sender, FocusChangedEventArgs args)
            {
                lostOnRemoval = !focused.IsAttachedToVisualTree() && args.NavigationMethod == NavigationMethod.Unspecified;
                fallback = args.NewFocusedElement;
            }
            focused.LostFocus += OnLostFocus;
            Dispatcher.UIThread.Post(() =>
            {
                focused.LostFocus -= OnLostFocus;
                // A reopened popup has a new host. Never override a deliberate focus move.
                if (lostOnRemoval && _owner == focused && IsInOverflow &&
                    this.FindAncestorOfType<OverlayPopupHost>() == popup &&
                    TopLevel.GetTopLevel(focused)?.FocusManager is { } manager && manager.GetFocusedElement() == fallback)
                    focused.Focus(NavigationMethod.Directional);
            }, DispatcherPriority.Loaded);
        }
        if (_owner is { })
            _owner.PropertyChanged -= OwnerPropertyChanged;
        _selectionAnimation?.Dispose();
        _selectionAnimation = null;
        _owner = null;
        base.OnDetachedFromVisualTree(e);
    }

    private bool IsSelected => _owner is ToggleButton { IsChecked: true };
    private bool IsEnabledForAnimation => _owner?.IsEffectivelyEnabled == true;
    private Color IconTarget => !IsEnabledForAnimation ? DisabledIconColor : IsSelected ? SelectedIconColor : UnselectedIconColor;
    private Color TextTarget => !IsEnabledForAnimation ? DisabledTextColor : IsSelected ? SelectedTextColor : UnselectedTextColor;

    private void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ToggleButton.IsCheckedProperty || change.Property == IsEffectivelyEnabledProperty)
        {
            UpdateSelection();
            InvalidateArrange();
        }
    }

    private void InitializeSelection()
    {
        if (_owner is null)
            return;

        if (_owner is not CommandBarToggleButton)
        {
            // Plain commands have no selection tracks or indicator background.
            SetCurrentValue(AnimatedIconColorProperty, IconTarget);
            SetCurrentValue(AnimatedTextColorProperty, TextTarget);
            return;
        }

        var animation = new SelectionIndicatorAnimation(_owner, IsSelected, IconTarget, TextTarget);
        _selectionAnimation = animation;
        animation.IndicatorOpacity.Bind(this, IndicatorOpacityProperty);
        animation.IndicatorSize.Bind(this, IndicatorSizeProperty);
        animation.IconColor.Bind(this, AnimatedIconColorProperty);
        animation.TextColor.Bind(this, AnimatedTextColorProperty);
    }

    private void UpdateSelection()
    {
        if (_selectionAnimation is { } animation)
            animation.UpdateTargets(IsSelected, IconTarget, TextTarget, EffectsAnimation, SizeAnimation);
        else if (_owner is { })
        {
            SetCurrentValue(AnimatedIconColorProperty, IconTarget);
            SetCurrentValue(AnimatedTextColorProperty, TextTarget);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EffectsAnimationProperty || change.Property == SizeAnimationProperty
         || change.Property == SelectedIconColorProperty || change.Property == SelectedTextColorProperty
         || change.Property == UnselectedIconColorProperty || change.Property == UnselectedTextColorProperty
         || change.Property == DisabledIconColorProperty || change.Property == DisabledTextColorProperty)
            UpdateSelection();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Control icon = Children[1];
        Control label = Children[2];
        if (IsInOverflow)
        {
            double widthLimit = Math.Min(availableSize.Width, MenuMaximumWidth);
            double horizontalPadding = MenuContentPadding.Left + MenuContentPadding.Right;
            double verticalPadding = MenuContentPadding.Top + MenuContentPadding.Bottom;
            double contentWidthLimit = Math.Max(0, widthLimit - horizontalPadding);
            icon.Measure(new Size(contentWidthLimit, availableSize.Height));
            double spacing = icon.DesiredSize.Width > 0 ? IconLabelSpacing : 0;
            label.Measure(new Size(Math.Max(0, contentWidthLimit - icon.DesiredSize.Width - spacing), availableSize.Height));
            double menuWidth = Math.Min(widthLimit, Math.Max(MenuMinimumWidth,
                icon.DesiredSize.Width + spacing + label.DesiredSize.Width + horizontalPadding));
            double containerHeight = Math.Max(MenuContainerHeight,
                Math.Max(icon.DesiredSize.Height, label.DesiredSize.Height) + verticalPadding);
            var containerSize = new Size(menuWidth, containerHeight);
            Children[0].Measure(containerSize);
            Children[3].Measure(containerSize);
            return new Size(menuWidth, Math.Max(containerHeight, MenuMinimumInteractiveHeight)).Constrain(availableSize);
        }

        icon.Measure(availableSize);
        label.Measure(availableSize);
        Size iconSize = icon.DesiredSize;
        Size labelSize = label.IsVisible ? label.DesiredSize : default;
        // A caller's icon can be larger than the indicator, particularly in a dense bar.
        // Reserve its full bounds without changing the indicator's own dimensions.
        double contentWidth = IsStacked
            ? Math.Max(IndicatorWidth, Math.Max(iconSize.Width, labelSize.Width))
            : iconSize.Width + (labelSize.Width > 0 && iconSize.Width > 0 ? IconLabelSpacing : 0) + labelSize.Width;
        double iconAreaHeight = Math.Max(IndicatorHeight, iconSize.Height);
        double contentHeight = IsStacked
            ? iconAreaHeight + (labelSize.Height > 0 ? IconLabelSpacing + labelSize.Height : 0)
            : Math.Max(iconAreaHeight, labelSize.Height);
        double width = contentWidth + (ItemContentPadding.Left + ItemContentPadding.Right);
        if (HasInlineLabel)
        {
            width = contentWidth + InlineContentPadding.Left + InlineContentPadding.Right + InlineItemOuterPadding;
            contentHeight = Math.Max(iconSize.Height, labelSize.Height)
              + InlineContentPadding.Top + InlineContentPadding.Bottom;
        }

        var size = new Size(Math.Max(width, ItemMinWidth), Math.Max(contentHeight + (ItemContentPadding.Top + ItemContentPadding.Bottom),
            IsStacked ? StackedItemMinHeight : ItemMinHeight));
        Children[0].Measure(size);
        Children[3].Measure(size);
        return size;
    }

    private bool IsStacked => LabelPosition == CommandBarDefaultLabelPosition.Bottom;

    private bool HasInlineLabel => LabelPosition == CommandBarDefaultLabelPosition.Right
     && !IsInOverflow && Children[2].IsVisible && Children[2].DesiredSize.Width > 0;

    protected override Size ArrangeOverride(Size finalSize)
    {
        Control icon = Children[1];
        Control label = Children[2];
        Size iconSize = icon.DesiredSize;
        Size labelSize = label.IsVisible ? label.DesiredSize : default;
        Rect rippleBounds;

        if (IsInOverflow)
        {
            double contentHeight = Math.Max(iconSize.Height, labelSize.Height);
            double containerHeight = Math.Max(MenuContainerHeight,
                contentHeight + MenuContentPadding.Top + MenuContentPadding.Bottom);
            rippleBounds = new Rect(0, (finalSize.Height - containerHeight) / 2, finalSize.Width, containerHeight);
            double contentTop = rippleBounds.Y + MenuContentPadding.Top
              + (rippleBounds.Height - MenuContentPadding.Top - MenuContentPadding.Bottom - contentHeight) / 2;
            double spacing = iconSize.Width > 0 ? IconLabelSpacing : 0;
            icon.Arrange(new Rect(MenuContentPadding.Left, contentTop + (contentHeight - iconSize.Height) / 2,
                iconSize.Width, iconSize.Height));
            label.Arrange(new Rect(MenuContentPadding.Left + iconSize.Width + spacing,
                contentTop + (contentHeight - labelSize.Height) / 2, labelSize.Width, labelSize.Height));
        }
        else if (IsStacked)
        {
            double iconAreaHeight = Math.Max(IndicatorHeight, iconSize.Height);
            double totalHeight = iconAreaHeight + (labelSize.Height > 0 ? IconLabelSpacing + labelSize.Height : 0);
            double top = (finalSize.Height - totalHeight) / 2;
            double rippleWidth = Math.Min(IndicatorWidth, Math.Max(0, finalSize.Width - IndicatorHorizontalInset));
            rippleBounds = new Rect((finalSize.Width - rippleWidth) / 2,
                top + (iconAreaHeight - IndicatorHeight) / 2, rippleWidth, IndicatorHeight);
            icon.Arrange(new Rect((finalSize.Width - iconSize.Width) / 2,
                top + (iconAreaHeight - iconSize.Height) / 2, iconSize.Width, iconSize.Height));
            label.Arrange(new Rect((finalSize.Width - labelSize.Width) / 2,
                top + iconAreaHeight + IconLabelSpacing, labelSize.Width, labelSize.Height));
        }
        else
        {
            double spacing = labelSize.Width > 0 && iconSize.Width > 0 ? IconLabelSpacing : 0;
            double contentWidth = iconSize.Width + spacing + labelSize.Width;
            double rippleHeight = HasInlineLabel
                ? Math.Max(iconSize.Height, labelSize.Height) + InlineContentPadding.Top + InlineContentPadding.Bottom
                : IndicatorHeight;
            rippleBounds = new Rect(IndicatorHorizontalInset / 2, (finalSize.Height - rippleHeight) / 2,
                Math.Max(0, finalSize.Width - IndicatorHorizontalInset), rippleHeight);
            double left = HasInlineLabel
                ? rippleBounds.X + InlineContentPadding.Left : (finalSize.Width - contentWidth) / 2;
            double contentTop = HasInlineLabel ? rippleBounds.Y + InlineContentPadding.Top : 0;
            double contentHeight = HasInlineLabel ? Math.Max(iconSize.Height, labelSize.Height) : finalSize.Height;
            icon.Arrange(new Rect(left, contentTop + (contentHeight - iconSize.Height) / 2, iconSize.Width, iconSize.Height));
            label.Arrange(new Rect(left + iconSize.Width + spacing,
                contentTop + (contentHeight - labelSize.Height) / 2, labelSize.Width, labelSize.Height));
        }

        // The background expands independently; the ripple always keeps its full geometry.
        double indicatorWidth = rippleBounds.Width * Math.Max(0, IndicatorSize);
        Children[0]
           .Arrange(new Rect(rippleBounds.Center.X - indicatorWidth / 2,
                rippleBounds.Y, indicatorWidth, rippleBounds.Height));
        Children[3].Arrange(rippleBounds);
        if (Children[0] is Border { Child: Border indicator })
        {
            indicator.CornerRadius = IsInOverflow ? MenuSelectedItemShape
                : new CornerRadius(Math.Min(indicatorWidth, rippleBounds.Height) / 2);
        }

        if (Children[3] is MaterialSurface ripple)
        {
            if (IsInOverflow)
                ripple.CornerRadius = _owner is CommandBarToggleButton ? MenuSelectedItemShape : MenuItemShape;
            else
                ripple.CornerRadius = new CornerRadius(rippleBounds.Height / 2);
        }

        return finalSize;
    }
}
