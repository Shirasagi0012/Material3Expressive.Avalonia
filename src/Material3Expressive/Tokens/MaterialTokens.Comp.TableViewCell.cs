using Avalonia;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Tokens;

public static partial class MaterialTokens
{
    public static partial class Comp
    {
        public static class TableViewCell
        {
            public static readonly MaterialTokenKey<TextStyle> TextStyle = new("md.comp.table-view-cell.text-style");
            public static readonly MaterialTokenKey<Thickness> RowPadding = new("md.comp.table-view-cell.row-padding");
            public static readonly MaterialTokenKey<Thickness> ContentPadding = new("md.comp.table-view-cell.content-padding");
        }
    }
}
