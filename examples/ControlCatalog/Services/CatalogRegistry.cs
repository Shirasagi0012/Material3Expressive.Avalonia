using ControlCatalog.Models;
using Control = Avalonia.Controls.Control;

namespace ControlCatalog.Services;

/// <summary>
/// Five-chapter catalog registry mapping sidebar EntryId -> canonical PageId,
/// allowing Native (Avalonia name) and Material 3 (m3: name) entries to share one page.
/// </summary>
public sealed partial class CatalogRegistry
{
    private readonly Dictionary<string, CatalogPageDefinition> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly OrderedDictionary<string, (CatalogChapter Chapter, CatalogNavEntry Entry)> _entries = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<CatalogChapter> Chapters { get; }

    public CatalogNavEntry DefaultEntry => _entries["overview.getting-started"].Entry;

    public CatalogRegistry()
    {
        Chapters = [OverviewChapter(), NativeChapter(), ExpressiveChapter(), ScaffoldsChapter(), FoundationChapter()];
        foreach (var chapter in Chapters)
        {
            foreach (var entry in chapter.Groups.SelectMany(group => group.Entries))
                _entries.Add(entry.EntryId, (chapter, entry));
        }
    }

    public CatalogPageDefinition GetPage(string pageId) =>
        _pages.TryGetValue(pageId, out var page)
            ? page
            : new CatalogPageDefinition(
                pageId,
                pageId,
                "Planned catalog entry.",
                HeroArtworkKind.Overview,
                [],
                null,
                null);

    public CatalogNavEntry? FindEntry(string? idOrPage)
    {
        if (string.IsNullOrWhiteSpace(idOrPage))
            return null;

        if (_entries.TryGetValue(idOrPage, out var exact))
            return exact.Entry;

        return _entries.Values
            .Select(v => v.Entry)
            .FirstOrDefault(e => string.Equals(e.PageId, idOrPage, StringComparison.OrdinalIgnoreCase));
    }

    public (CatalogChapter Chapter, CatalogNavEntry Entry)? FindEntryWithChapter(string entryId) =>
        _entries.TryGetValue(entryId, out var found) ? found : null;

    internal IEnumerable<(CatalogChapter Chapter, CatalogNavEntry Entry)> Search(string query)
    {
        var text = query.Trim();
        return _entries.Values.Where(item => text.Length == 0
            ? GetPage(item.Entry.PageId).IsImplemented
            : item.Entry.Label.Contains(text, StringComparison.OrdinalIgnoreCase)
              || item.Entry.Summary.Contains(text, StringComparison.OrdinalIgnoreCase)
              || item.Chapter.Title.Contains(text, StringComparison.OrdinalIgnoreCase)
              || item.Entry.SearchKeywords?.Any(k => k.Contains(text, StringComparison.OrdinalIgnoreCase)) == true);
    }

    // Define a page at its primary entry. Other entries reference its ID and keep their own anchors.
    private CatalogNavEntry Page<T>(CatalogNavEntry entry, string subtitle, HeroArtworkKind artwork,
        string docsPath, Func<CatalogPageContext, T> createContent, string? title = null, string? dualEntryGuide = null)
        where T : Control
    {
        var sourcePath = $"examples/{typeof(T).FullName!.Replace('.', '/')}.axaml";
        _pages.Add(entry.PageId, new CatalogPageDefinition(entry.PageId, title ?? entry.Label, subtitle, artwork,
            [], sourcePath, docsPath, createContent, DualEntryGuide: dualEntryGuide));
        return entry;
    }
}
