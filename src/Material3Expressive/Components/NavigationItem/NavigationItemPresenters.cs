using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

// The regular bar and rail use the same template parts, with different item layouts.
internal sealed class NavigationItemPresenters<TLayout>(
    Button owner, Func<(bool Selected, Color Icon, Color Text)> targets, Action refreshChildren)
    where TLayout : NavigationItemLayout
{
    private ContentPresenter? _icon;
    private ContentPresenter? _label;
    private Border? _indicator;
    private SelectionIndicatorAnimation? _animation;

    internal TLayout? Layout { get; private set; }

    internal void ApplyTemplate(INameScope names, Color indicatorColor)
    {
        DisconnectLayout();
        Layout = names.Find<TLayout>("PART_Layout");
        if (Layout is not null) Layout.PropertyChanged += MotionConfigurationChanged;
        (_icon, _label, _indicator) = (names.Find<ContentPresenter>("PART_Icon"),
            names.Find<ContentPresenter>("PART_Label"), names.Find<Border>("PART_Indicator"));
        SetIndicatorColor(indicatorColor);
        InitializeMotion();
    }

    internal void Attach()
    {
        DisconnectLayout();
        if (Layout is not null) Layout.PropertyChanged += MotionConfigurationChanged;
        InitializeMotion();
    }

    internal void DisconnectLayout()
    {
        if (Layout is not null) Layout.PropertyChanged -= MotionConfigurationChanged;
    }

    internal void ReleaseMotion()
    {
        _animation?.Dispose();
        _animation = null;
    }

    internal void SetIndicatorColor(Color color)
    {
        if (_indicator is not null) _indicator.Background = new SolidColorBrush(color);
    }

    private void MotionConfigurationChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == NavigationItemLayout.EffectsAnimationProperty ||
            change.Property == NavigationItemLayout.IndicatorSizeAnimationProperty)
            UpdateTargets();
    }

    internal void UpdateTargets()
    {
        if (Layout is not { } layout || _animation is not { } animation) return;
        var (selected, icon, text) = targets();
        animation.UpdateTargets(selected, icon, text, layout.EffectsAnimation, layout.IndicatorSizeAnimation);
    }

    private void InitializeMotion()
    {
        if (Layout is not { } layout || !owner.IsAttachedToVisualTree() || _animation is not null) return;

        var (selected, iconColor, textColor) = targets();
        var animation = new SelectionIndicatorAnimation(owner, selected, iconColor, textColor);
        _animation = animation;
        animation.IndicatorOpacity.Bind(layout, NavigationItemLayout.AlphaProgressProperty);
        animation.IndicatorSize.Bind(layout, NavigationItemLayout.SizeProgressProperty);

        // Disposing the template's animation releases all four subscriptions.
        var labelWasPlaced = animation.IndicatorSize.Value > 0;
        animation.IndicatorOpacity.ValueChanged += ApplyIndicatorOpacity;
        animation.IndicatorSize.ValueChanged += OnIndicatorSizeChanged;
        animation.IconColor.ValueChanged += ApplyIconColor;
        animation.TextColor.ValueChanged += ApplyTextColor;

        ApplyIndicatorOpacity(animation.IndicatorOpacity.Value);
        ApplyIconColor(animation.IconColor.Value);
        ApplyTextColor(animation.TextColor.Value);
        refreshChildren();

        void OnIndicatorSizeChanged(float progress)
        {
            var labelIsPlaced = progress > 0;
            if (labelWasPlaced != labelIsPlaced) refreshChildren();
            labelWasPlaced = labelIsPlaced;
        }

        // An earlier property update can synchronously replace the template.
        void ApplyIndicatorOpacity(float opacity)
        {
            if (_indicator is { } indicator) indicator.Opacity = Math.Clamp(opacity, 0, 1);
        }

        void ApplyIconColor(Color color)
        {
            if (_icon is { } icon) icon.Foreground = new SolidColorBrush(color);
        }

        void ApplyTextColor(Color color)
        {
            if (_label is { } label) label.Foreground = new SolidColorBrush(color);
        }
    }

    internal IReadOnlyList<AutomationPeer> GetAutomationChildren(bool hasLabel, bool alwaysShowLabel, bool isSelected)
    {
        // Deselection restores icon semantics immediately. The outgoing label
        // remains accessible until its size animation stops placing it.
        var clearIcon = hasLabel && (alwaysShowLabel || isSelected);
        var labelPlaced = hasLabel && (alwaysShowLabel || Layout?.SizeProgress > 0);
        return new[] { clearIcon ? null : _icon, labelPlaced ? _label : null }
            .OfType<ContentPresenter>()
            .SelectMany(presenter => ControlAutomationPeer.CreatePeerForElement(presenter)?.GetChildren() ?? [])
            .ToArray();
    }
}
