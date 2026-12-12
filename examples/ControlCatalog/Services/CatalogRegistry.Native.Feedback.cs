using ControlCatalog.Models;
using ControlCatalog.Pages.Native;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogNavGroup NativeFeedback() =>
        new("native.feedback", "Menus & Feedback",
        [
            new("native.menu", MenuPageId, "MenuFlyout / Menu", "Context menus and menu bar", AnchorId: "native-menu", IsSharedEntry: true,
                SearchKeywords: ["contextmenu", "menubar"]),
            new("native.tooltip", TooltipPageId, "ToolTip", "Native hover tooltip", AnchorId: "native-tooltip", IsSharedEntry: true),
            Page(new("native.notifications", "notifications", "WindowNotificationManager", "",
                SearchKeywords: ["notification", "notification card", "toast"]),
                "", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Primitives/README.md", _ => new NotificationsDemo()),
            new("native.progress-bar", ProgressIndicatorPageId, "ProgressBar", "Native linear progress bar", AnchorId: "progress-bar", IsSharedEntry: true,
                SearchKeywords: ["progress"])
        ]);
}
