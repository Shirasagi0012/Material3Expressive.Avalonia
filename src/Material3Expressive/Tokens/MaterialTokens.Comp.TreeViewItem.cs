using Avalonia;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Tokens;

public static partial class MaterialTokens
{
    public static partial class Comp
    {
        public static class TreeViewItem
        {
            public static readonly MaterialTokenKey<TextStyle> HeaderTextStyle = new("md.comp.tree-view-item.header-text-style");
            public static readonly MaterialTokenKey<double> HeaderMinHeight = new("md.comp.tree-view-item.header-min-height");
            public static readonly MaterialTokenKey<Thickness> HeaderPadding = new("md.comp.tree-view-item.header-padding");
            public static readonly MaterialTokenKey<double> ChevronSlotWidth = new("md.comp.tree-view-item.chevron-slot-width");
        }
    }
}
