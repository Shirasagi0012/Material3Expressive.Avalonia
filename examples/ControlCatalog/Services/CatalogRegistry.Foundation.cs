using ControlCatalog.Models;
using ControlCatalog.Pages.Foundation;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogChapter FoundationChapter() =>
        new(
            Id: "foundation",
            RailLabel: "Foundations",
            Title: "Foundations",
            Subtitle: "Cross-cutting theme, motion, and host systems",
            Icon: MaterialSymbolCodepoint.Palette,
            ArtworkKind: HeroArtworkKind.Foundation,
            Groups:
            [
                new("foundation.visual", "Visual System",
                [
                    Page(new("foundation.theme-color", "theme-color", "Color & Density", "Seed colors, variants, contrast, and Compact density",
                        SearchKeywords: ["color", "seed", "theme", "token", "compact", "density"]),
                        "Set colors and spacing across the catalog.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", ctx => new ThemeAndColorPage(ctx)),
                    Page(new("foundation.typography", "foundation-typography", "Typography", "Type scale and inheritance"),
                        "Give text a role and inherit its metrics across a layout.", HeroArtworkKind.Foundation,
                        "src/Material3Expressive/Foundation/Typography/README.md", _ => new TypographyPage()),
                    Page(new("foundation.symbols", "foundation-symbols", "Symbols & Icons", "Variable font axes and default sizing"),
                        "Size and tune symbols for their place in a control.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new SymbolsPage()),
                    Page(new("foundation.shapes", "foundation-shapes", "Shapes", "Rounded, cut, and polygon outlines"),
                        "Apply a shared outline to a component’s surface.", HeroArtworkKind.Foundation,
                        "src/Material3Expressive/Components/Surface/README.md", _ => new ShapesPage()),
                    Page(new("foundation.elevation", "foundation-elevation", "Elevation", "Tonal elevation and shadows"),
                        "Use tone and shadow to distinguish layers.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new ElevationPage())
                ]),
                new("foundation.runtime", "Interaction & Runtime",
                [
                    Page(new("foundation.interaction", "foundation-interaction", "Interaction", "Shared sources, ripples, and focus rings"),
                        "Coordinate press and keyboard feedback across controls.", HeroArtworkKind.Foundation,
                        "src/Material3Expressive/Foundation/Interaction/README.md", _ => new InteractionPage()),
                    Page(new("foundation.min-size", "foundation-min-size", "Touch Targets", "Minimum interactive layout sizing"),
                        "Reserve interactive space around a smaller visual.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new TouchTargetsPage()),
                    Page(new("foundation.motion", "foundation-motion", "Motion", "Spring specs and interruption"),
                        "Redirect running animations with Material spring specifications.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new MotionPage()),
                    Page(new("foundation.insets", "foundation-insets", "Window Insets", "Nested inset consumption"),
                        "Apply the safe area once across nested layouts.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new WindowInsetsPage()),
                    Page(new("foundation.arrangement", "foundation-arrangement", "Arrangement & RTL", "Logical and physical layout order"),
                        "Choose how items align when the reading direction changes.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new ArrangementPage()),
                    Page(new("foundation.scroll", "foundation-scroll", "Scroll Physics", "SmoothScroll and nested coordination"),
                        "Explore inertia, nested scrolling and snapping.", HeroArtworkKind.Foundation,
                        "modules/SmoothScroll.Avalonia/README.md", _ => new ScrollPhysicsPage()),
                    Page(new("foundation.overlays", "foundation-overlays", "Overlay Hosting", "Modal layers and focus return"),
                        "Manage focus and dismissal in a window’s modal layer.", HeroArtworkKind.Foundation,
                        "src/Material3Expressive/Foundation/Overlays/README.md", _ => new OverlayHostingPage()),
                    Page(new("foundation.localization", "foundation-localization", "Localization", "Translations and formatting"),
                        "Adapt date entry and clock formats to regional preferences.", HeroArtworkKind.Foundation,
                        "docs/ARCHITECTURE.md", _ => new LocalizationPage())
                ])
            ]);
}
