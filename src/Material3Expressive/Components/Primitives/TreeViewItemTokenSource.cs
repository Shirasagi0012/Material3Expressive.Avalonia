using System.Collections.Frozen;
using Avalonia;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

public sealed class TreeViewItemTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.TreeViewItem.HeaderTextStyle] = TextStyle.Empty,
        [Comp.TreeViewItem.HeaderMinHeight] = 40d,
        [Comp.TreeViewItem.HeaderPadding] = new Thickness(0, 4, 12, 4),
        [Comp.TreeViewItem.ChevronSlotWidth] = 36d,
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) => Values.TryGetValue(key, out value!);
    public event EventHandler? Changed { add { } remove { } }
}
