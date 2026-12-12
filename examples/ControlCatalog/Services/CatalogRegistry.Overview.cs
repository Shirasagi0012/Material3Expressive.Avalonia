using ControlCatalog.Models;
using ControlCatalog.Pages.Overview;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogChapter OverviewChapter() =>
        new(
            Id: "overview",
            RailLabel: "Overview",
            Title: "Overview",
            Subtitle: "Setup and live samples",
            Icon: MaterialSymbolCodepoint.Home,
            ArtworkKind: HeroArtworkKind.Overview,
            Groups:
            [
                new("overview.start", "Overview",
                [
                    Page(new("overview.getting-started", "getting-started", "Getting Started", "Setup checklist and sample tour",
                        SearchKeywords: ["home", "setup", "install", "overview"]),
                        "Interactive component and capability guide for Avalonia.", HeroArtworkKind.Overview,
                        "docs/GETTING_STARTED.md", ctx => new GettingStartedPage(ctx),
                        title: "Material 3 Expressive")
                ])
            ]);
}
