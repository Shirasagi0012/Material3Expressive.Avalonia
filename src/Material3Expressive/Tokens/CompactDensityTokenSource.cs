using System.Collections.Frozen;
using Avalonia;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tokens;

/// <summary>Opt-in component layout values for compact desktop interfaces.</summary>
public sealed class CompactDensityTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.TextField.MinimumHeight] = 48d,
        [Comp.TextField.ContentPadding] = new Thickness(16, 12),
        [Comp.TextField.WithLabelContentPadding] = new Thickness(16, 4),

        [Comp.ComboBox.ItemMinimumContainerHeight] = 40d,
        [Comp.ComboBox.ItemMinimumInteractiveHeight] = 40d,
        [Comp.AutoCompleteBox.SuggestionMinimumHeight] = 40d,

        [Comp.FloatingToolbar.MainAxisLeadingSpace] = 4d,
        [Comp.FloatingToolbar.MainAxisTrailingSpace] = 4d,

        [Comp.ListItem.OneLineHeight] = 48d,
        [Comp.ListItem.TwoLineHeight] = 64d,
        [Comp.ListItem.ThreeLineHeight] = 80d,
        [Comp.ListItem.TopPadding] = 8d,
        [Comp.ListItem.BottomPadding] = 8d,

        [Comp.ButtonSmall.ContainerHeight] = 36d,
        [Comp.ButtonSmall.ContentPadding] = new Thickness(12, 8),
        [Comp.Menu.BarItemHeight] = 40d,
        [Comp.Menu.PopupItemMinimumInteractiveHeight] = 44d,

        [Comp.NavigationRail.ItemSpacing] = 2d,
        [Comp.NavigationRail.HeaderItemSpacing] = 8d,
        [Comp.WideNavigationRail.TopSpace] = 32d,
        [Comp.WideNavigationRail.HeaderSpace] = 32d,
        [Comp.WideNavigationRail.CollapsedItemVerticalSpace] = 2d,

        [Comp.GroupBox.ContentPadding] = new Thickness(16, 12),
        [Comp.GroupBox.HeaderBottomSpacing] = 4d,

        [Comp.CommandBar.OverflowItemOuterMinHeight] = 44d,
        [Comp.CommandBar.SeparatorMargin] = new Thickness(4, 8),

        [Comp.Dialog.ContentPadding] = new Thickness(20),
        [Comp.Dialog.SupportingTextBottomSpacing] = 16d,
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) => Values.TryGetValue(key, out value!);
    public event EventHandler? Changed { add { } remove { } }
}
