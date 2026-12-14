using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Headless.XUnit;
using ControlCatalog.Models;
using ControlCatalog.Services;
using Xunit;

namespace Catalog.Tests;

public sealed class CatalogRegistryTests
{
    private readonly CatalogRegistry _registry = new();

    [Fact]
    public void Entry_ids_are_unique_and_page_routes_choose_the_first_entry_in_navigation_order()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var first = new Dictionary<string, CatalogNavEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var chapter in _registry.Chapters)
        foreach (var group in chapter.Groups)
        foreach (var entry in group.Entries)
        {
            Assert.True(ids.Add(entry.EntryId), entry.EntryId);
            first.TryAdd(entry.PageId, entry);
            var route = entry.EntryId.ToUpperInvariant();
            Assert.Same(entry, _registry.FindEntry(route));
            Assert.Same(chapter, _registry.FindEntryWithChapter(route)?.Chapter);
            Assert.Same(first[entry.PageId], _registry.FindEntry(entry.PageId.ToUpperInvariant()));
        }
    }

    [Fact]
    public void Start_page_shared_anchors_and_unknown_routes_keep_their_meaning()
    {
        Assert.Equal("overview.getting-started", _registry.DefaultEntry.EntryId);
        Assert.Equal("native.textbox", _registry.FindEntry("textfield")?.EntryId);
        Assert.Equal("state-textfield", _registry.FindEntry("m3.state-textfield")?.AnchorId);
        Assert.Equal("native-split-button", _registry.FindEntry("native.split-button")?.AnchorId);
        Assert.Equal("split-button", _registry.FindEntry("m3.split-button")?.PageId);
        Assert.Null(_registry.FindEntry("  "));
        Assert.Null(_registry.FindEntry("missing"));
        Assert.Null(_registry.FindEntryWithChapter("textfield"));
        Assert.False(_registry.GetPage("missing").IsImplemented);
    }

    [AvaloniaFact]
    public void Search_keeps_navigation_order_and_matches_trimmed_keywords()
    {
        var window = new ControlCatalog.MainWindow(((ControlCatalog.App)Application.Current!).Environment);
        try
        {
            window.Show();
            window.FindControl<Button>("SearchTriggerButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var results = window.FindControl<StackPanel>("SearchResultsPanel")!;
            var entries = _registry.Chapters.SelectMany(c => c.Groups).SelectMany(g => g.Entries);
            Assert.Equal(entries.Take(16).Select(e => e.EntryId),
                results.Children.Select(row => ((CatalogNavEntry)row.Tag!).EntryId));

            var query = window.FindControl<TextBox>("SearchBox")!;
            query.Text = "  sUgGeStIoNs ";
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(results.Children, row => row.Tag is CatalogNavEntry { EntryId: "native.auto-complete-box" });

            query.Text = "no.such.control";
            Dispatcher.UIThread.RunJobs();
            Assert.IsType<TextBlock>(Assert.Single(results.Children));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Component_index_links_each_component_to_its_own_guide_and_contract_once()
    {
        var root = SolutionRoot();
        var components = Path.Combine(root.FullName, "src", "Material3Expressive", "Components");
        var folders = Directory.GetDirectories(components);
        var index = File.ReadAllLines(Path.Combine(root.FullName, "docs", "COMPONENTS.md"));
        var rows = index.Where(line => line.Contains("../src/Material3Expressive/Components/", StringComparison.Ordinal))
            .ToArray();
        foreach (var folder in folders)
        {
            var name = Path.GetFileName(folder);
            var path = $"../src/Material3Expressive/Components/{name}/";
            Assert.True(File.Exists(Path.Combine(folder, "README.md")), $"{name}/README.md");
            Assert.True(File.Exists(Path.Combine(folder, "INTERNALS.md")), $"{name}/INTERNALS.md");
            var row = Assert.Single(rows, line => line.Contains($"({path}README.md)", StringComparison.Ordinal));
            Assert.Contains($"({path}INTERNALS.md)", row);
        }
        Assert.Equal(folders.Length, rows.Length);
    }

    private static DirectoryInfo SolutionRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Material3Expressive.slnx")))
            root = root.Parent ?? throw new DirectoryNotFoundException("Solution root not found.");
        return root;
    }

    public static IEnumerable<TheoryDataRow<string>> Entries =>
        new CatalogRegistry().Chapters
            .SelectMany(chapter => chapter.Groups)
            .SelectMany(group => group.Entries)
            .Select(entry => new TheoryDataRow<string>(entry.EntryId));

    [AvaloniaTheory]
    [MemberData(nameof(Entries))]
    public void Every_entry_loads_its_declared_page_and_documentation(string entryId)
    {
        var root = SolutionRoot();
        var environment = ((ControlCatalog.App)Application.Current!).Environment;
        var entry = Assert.IsType<CatalogNavEntry>(_registry.FindEntry(entryId));
        var page = _registry.GetPage(entry.PageId);
        Assert.True(page.IsImplemented, entry.EntryId);
        var control = page.CreateContent!(new CatalogPageContext
        {
            Page = page,
            Entry = entry,
            Environment = environment,
            SandboxWindows = new SandboxWindowManager(),
            NavigateToEntry = (_, _) => { },
            RequestedAnchorId = entry.AnchorId
        });
        Assert.Equal(control.GetType().Name, Path.GetFileNameWithoutExtension(page.SourcePath));
        Assert.True(File.Exists(Path.Combine(root.FullName, page.SourcePath!)), page.SourcePath);
        Assert.True(File.Exists(Path.Combine(root.FullName, page.DocsPath!)), page.DocsPath);
    }
}
