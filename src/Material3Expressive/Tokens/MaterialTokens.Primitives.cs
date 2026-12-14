using Avalonia;
using Material3Expressive.Foundation.Tokens;

namespace Material3Expressive.Tokens;

public static partial class MaterialTokens
{
    public static partial class Comp
    {
        public static class Notification
        {
            public static readonly MaterialTokenKey<Thickness> StackMargin = new("md.comp.notification.stack-margin");
            public static readonly MaterialTokenKey<double> CardSpacing = new("md.comp.notification.card-spacing");
            public static readonly MaterialTokenKey<double> CardWidth = new("md.comp.notification.card-width");
            public static readonly MaterialTokenKey<Thickness> ContentPadding = new("md.comp.notification.content-padding");
            public static readonly MaterialTokenKey<double> ContentMinHeight = new("md.comp.notification.content-min-height");
            public static readonly MaterialTokenKey<double> MessageSpacing = new("md.comp.notification.message-spacing");
            public static readonly MaterialTokenKey<Thickness> CloseButtonMargin = new("md.comp.notification.close-button-margin");
        }

        public static class PipsPager
        {
            public static readonly MaterialTokenKey<double> ItemSize = new("md.comp.pips-pager.item-size");
            public static readonly MaterialTokenKey<double> DotSize = new("md.comp.pips-pager.dot-size");
            public static readonly MaterialTokenKey<double> SelectedDotSize = new("md.comp.pips-pager.selected-dot-size");
        }

        public static class NativePage
        {
            public static readonly MaterialTokenKey<double> DrawerLength = new("md.comp.native-page.drawer-length");
            public static readonly MaterialTokenKey<double> DrawerToggleSize = new("md.comp.native-page.drawer-toggle-size");
            public static readonly MaterialTokenKey<Thickness> BackButtonPadding = new("md.comp.native-page.back-button-padding");
            public static readonly MaterialTokenKey<Thickness> TitleMargin = new("md.comp.native-page.title-margin");
        }
    }
}
