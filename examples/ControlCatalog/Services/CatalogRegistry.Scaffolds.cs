using ControlCatalog.Models;
using ControlCatalog.Pages.Scaffolds;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogChapter ScaffoldsChapter() =>
        new(
            Id: "scaffolds",
            RailLabel: "Scaffolds",
            Title: "Scaffolds & Adaptive",
            Subtitle: "Window-level layouts and sandbox demos",
            Icon: MaterialSymbolCodepoint.Folder,
            ArtworkKind: HeroArtworkKind.Scaffold,
            Groups:
            [
                new("scaffold.adaptive", "Adaptive",
                [
                    Page(new("scaffold.navigation-suite", "navigation-suite", "NavigationSuite", "Adaptive navigation scaffold", OpensSandboxWindow: true,
                        SearchKeywords: ["adaptive", "navigation", "suite"]),
                        "Adaptive navigation that switches layouts across window breakpoints.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/NavigationSuite/README.md", ctx => new NavigationSuitePage(ctx)),
                    Page(new("scaffold.window-size-class", "window-size-class", "WindowSizeClass", "Breakpoint calculation API", OpensSandboxWindow: true),
                        "Adapt a layout to the available window size.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/WindowSizeClass/README.md", ctx => new WindowSizeClassPage(ctx)),
                    Page(new("scaffold.pane-scaffold", "pane-scaffold", "PaneScaffold", "Adaptive multi-pane layouts", OpensSandboxWindow: true),
                        "Keep list and detail views usable as space changes.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/PaneScaffold/README.md", ctx => new PaneScaffoldPage(ctx))
                ]),
                new("scaffold.navigation", "Navigation",
                [
                    Page(new("scaffold.navigation-bar", "navigation-bar", "NavigationBar", "Standard and short bottom bars"),
                        "Place primary destinations along the bottom edge.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/NavigationBar/README.md", _ => new NavigationBarPage()),
                    Page(new("scaffold.navigation-rail", "navigation-rail", "NavigationRail", "Compact, wide, and modal rails", OpensSandboxWindow: true),
                        "Place navigation beside the current destination.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/WideNavigationRail/README.md", ctx => new NavigationRailPage(ctx)),
                    Page(new("scaffold.navigation-drawer", "navigation-drawer", "NavigationDrawer", "Permanent, dismissible, and modal drawers", OpensSandboxWindow: true),
                        "Give destinations a labeled navigation panel.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/NavigationDrawer/README.md", ctx => new NavigationDrawerPage(ctx))
                ]),
                new("scaffold.chrome", "App Chrome & Sheets",
                [
                    Page(new("scaffold.page-scaffold", "scaffold", "Scaffold", "Page chrome and insets layout", OpensSandboxWindow: true),
                        "Position page content around bars and floating actions.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/Scaffold/README.md", ctx => new ScaffoldPage(ctx)),
                    Page(new("scaffold.app-bar", "app-bar", "AppBar", "Top and bottom app bars", OpensSandboxWindow: true),
                        "Keep screen titles and actions alongside scrolling content.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/AppBar/README.md", ctx => new AppBarPage(ctx)),
                    Page(new("scaffold.bottom-sheet", "bottom-sheet", "BottomSheet", "Modal, standard, and scaffold sheets", OpensSandboxWindow: true),
                        "Present supporting content from the bottom edge.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/BottomSheet/README.md", ctx => new BottomSheetPage(ctx)),
                    Page(new("scaffold.search-bar", "search-bar", "SearchBar", "Docked, expanded, and full-screen search", OpensSandboxWindow: true),
                        "Collect a search query and present matching results.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/SearchBar/README.md", ctx => new SearchBarPage(ctx)),
                    Page(new("scaffold.scrim", "scrim", "Scrim", "Modal backdrop overlay"),
                        "Draw attention to a layer above the current view.", HeroArtworkKind.Scaffold,
                        "src/Material3Expressive/Components/Scrim/README.md", _ => new ScrimPage())
                ])
            ]);
}
