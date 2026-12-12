using ControlCatalog.Models;
using ControlCatalog.Pages.Native;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogNavGroup NativeLayout() =>
        new("native.layout", "Containers & Layout",
        [
            Page(new("native.expander", "expander", "Expander", "Collapsible content container"),
                "Reveal details while keeping their heading visible.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Expander/README.md", _ => new ExpanderPage()),
            Page(new("native.group-box", "group-box", "GroupBox", "Titled section container"),
                "Group related settings under one heading.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/GroupBox/README.md", _ => new GroupBoxPage()),
            Page(new("native.separator", "divider", "Separator", "Horizontal and vertical dividers",
                SearchKeywords: ["divider"]),
                "Separate neighboring sections or actions.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Divider/README.md", _ => new SeparatorPage()),
            new("native.tab-control", TabRowPageId, "TabControl", "Native tabbed pages", AnchorId: "tab-control", IsSharedEntry: true,
                SearchKeywords: ["tabs"]),
            new("native.scroll-viewer", ScrollViewportPageId, "ScrollViewer / ScrollBar", "Scrolling viewport and bars", AnchorId: "scroll-viewer", IsSharedEntry: true,
                SearchKeywords: ["scroll"]),
            Page(new("native.content-page", "content-page", "ContentPage", "Page content and command bars"),
                "Host page content with optional top and bottom command bars.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Primitives/README.md", _ => new ContentPageDemo()),
            Page(new("native.page-navigation", "page-navigation", "DrawerPage & NavigationPage", "Trail guide"),
                "Cedar Creek trail guide.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Primitives/README.md", _ => new PageNavigationDemo(),
                title: "Page Navigation"),
            Page(new("native.selecting-pages", "selecting-pages", "CarouselPage & TabbedPage", "",
                SearchKeywords: ["carousel", "tabs", "pages"]),
                "", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Primitives/README.md", _ => new SelectingPagesDemo()),
            Page(new("native.primitives", "primitives", "Primitives", "GridSplitter, SplitView, TableView, TreeView, PipsPager, Window, and RefreshContainer",
                SearchKeywords: ["gridsplitter", "splitview", "tableview", "treeview", "pips pager", "window", "refreshcontainer", "refreshvisualizer"]),
                "Resize panes, present tables, and browse folders using native controls.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Primitives/README.md", _ => new PrimitivesPage())
        ]);
}
