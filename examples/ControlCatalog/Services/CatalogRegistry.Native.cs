using ControlCatalog.Models;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogChapter NativeChapter() =>
        new(
            Id: "native",
            RailLabel: "Native",
            Title: "Native Controls",
            Subtitle: "Avalonia controls themed with Material 3",
            Icon: MaterialSymbolCodepoint.GridView,
            ArtworkKind: HeroArtworkKind.Native,
            Groups: [NativeActions(), NativeInputs(), NativeLayout(), NativeFeedback()]);
}
