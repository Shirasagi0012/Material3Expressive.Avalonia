using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;

namespace Material3Expressive.Components;

// The regular bar and rail use the same template parts, with different item layouts.
internal static class NavigationItemPresenters
{
    internal static (ContentPresenter? Icon, ContentPresenter? Label, Border? Indicator) Find(INameScope names) =>
        (names.Find<ContentPresenter>("PART_Icon"),
         names.Find<ContentPresenter>("PART_Label"),
         names.Find<Border>("PART_Indicator"));

    internal static void Bind(SelectionIndicatorAnimation animation,
        Func<(ContentPresenter? Icon, ContentPresenter? Label, Border? Indicator)> currentParts,
        Action refreshChildren)
    {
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
            if (currentParts().Indicator is { } indicator) indicator.Opacity = Math.Clamp(opacity, 0, 1);
        }

        void ApplyIconColor(Color color)
        {
            if (currentParts().Icon is { } icon) icon.Foreground = new SolidColorBrush(color);
        }

        void ApplyTextColor(Color color)
        {
            if (currentParts().Label is { } label) label.Foreground = new SolidColorBrush(color);
        }
    }

    internal static IReadOnlyList<AutomationPeer> GetAutomationChildren(
        ContentPresenter? icon, ContentPresenter? label,
        bool hasLabel, bool alwaysShowLabel, bool isSelected, float? sizeProgress)
    {
        // Deselection restores icon semantics immediately. The outgoing label
        // remains accessible until its size animation stops placing it.
        var clearIcon = hasLabel && (alwaysShowLabel || isSelected);
        var labelPlaced = hasLabel && (alwaysShowLabel || sizeProgress > 0);
        return new[] { clearIcon ? null : icon, labelPlaced ? label : null }
            .OfType<ContentPresenter>()
            .SelectMany(presenter => ControlAutomationPeer.CreatePeerForElement(presenter)?.GetChildren() ?? [])
            .ToArray();
    }
}
