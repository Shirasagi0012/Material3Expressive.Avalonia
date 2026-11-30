using Avalonia.Controls;
using MaterialSymbols;

namespace ControlCatalog.Models;

public enum HeroArtworkKind
{
    Overview,
    Native,
    Expressive,
    Scaffold,
    Foundation
}

public sealed record CatalogCrossLink(string Label, string TargetEntryId);

public sealed record CatalogSectionAnchor(string Id, string Title);

public sealed record CatalogChapter(
    string Id,
    string RailLabel,
    string Title,
    string Subtitle,
    MaterialSymbolCodepoint Icon,
    HeroArtworkKind ArtworkKind,
    IReadOnlyList<CatalogNavGroup> Groups);

public sealed record CatalogNavGroup(
    string Id,
    string Title,
    IReadOnlyList<CatalogNavEntry> Entries,
    bool IsExpandedByDefault = true);

public sealed record CatalogNavEntry(
    string EntryId,
    string PageId,
    string Label,
    string Summary,
    string? AnchorId = null,
    bool IsSharedEntry = false,
    bool OpensSandboxWindow = false,
    string[]? SearchKeywords = null);

public sealed record CatalogPageDefinition(
    string PageId,
    string Title,
    string Subtitle,
    HeroArtworkKind ArtworkKind,
    string[] KindBadges,
    string? SourcePath,
    string? DocsPath,
    Func<CatalogPageContext, Control>? CreateContent = null,
    CatalogCrossLink[]? CrossLinks = null,
    string? DualEntryGuide = null)
{
    public bool IsImplemented => CreateContent is not null;
}

public sealed class CatalogPageContext
{
    public required CatalogPageDefinition Page { get; init; }
    public required CatalogNavEntry Entry { get; init; }
    public required Services.CatalogEnvironment Environment { get; init; }
    public required Services.SandboxWindowManager SandboxWindows { get; init; }
    public required Action<string, string?> NavigateToEntry { get; init; }
    public string? RequestedAnchorId { get; init; }
}
