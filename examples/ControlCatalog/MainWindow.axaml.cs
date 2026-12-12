using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation;
using ControlCatalog.Models;
using ControlCatalog.Pages;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialSymbols;

namespace ControlCatalog;

public partial class MainWindow : Window
{
    private readonly CatalogEnvironment _environment;
    private readonly SandboxWindowManager _sandboxWindows = new();
    private readonly CatalogRegistry _registry = new();

    private readonly Dictionary<string, NavigationRailItem> _railItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _groupExpansion = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, NavigationDrawerItem> _subNavEntryItems = new(StringComparer.OrdinalIgnoreCase);

    private WindowNotificationManager? _notifications;
    private CatalogChapter _currentChapter = null!;

    public MainWindow() : this(new CatalogEnvironment())
    {
    }

    public MainWindow(CatalogEnvironment environment, string? initialRoute = null)
    {
        AnimationScope.Initialize(this);
        InitializeComponent();

        _environment = environment;
        _environment.Changed += OnEnvironmentChanged;

        Closed += (_, _) =>
        {
            _environment.Changed -= OnEnvironmentChanged;
            _sandboxWindows.CloseAll();
        };

        KeyDown += OnWindowKeyDown;

        // Keep Secondary Chapter Drawer items at a crisp 48 DIP density via local MaterialResource tokens.
        ChapterDrawerSheet.Resources.MergedDictionaries.Add(new MaterialResource
        {
            Children = { new CompactDrawerMetricsTokenSource() }
        });

        BuildRail();
        BuildEnvironmentDialogControls();
        SyncEnvironment();

        var startEntry = _registry.FindEntry(initialRoute) ?? _registry.DefaultEntry;
        NavigateToEntry(startEntry.EntryId, startEntry.AnchorId);
    }

    internal WindowNotificationManager Notifications
    {
        get
        {
            if (_notifications is null)
            {
                _notifications = new WindowNotificationManager(this) { Position = NotificationPosition.BottomRight };
                _notifications.ApplyTemplate();
            }

            return _notifications;
        }
    }

    private void BuildRail()
    {
        ChapterRail.Items.Clear();
        _railItems.Clear();

        foreach (var chapter in _registry.Chapters)
        {
            var item = new NavigationRailItem
            {
                Label = chapter.RailLabel,
                Icon = new MaterialSymbol { Symbol = chapter.Icon }
            };

            item.Click += (_, _) => SelectChapter(chapter);
            _railItems[chapter.Id] = item;
            ChapterRail.Items.Add(item);
        }
    }

    private void SelectChapter(CatalogChapter chapter)
    {
        if (_currentChapter?.Id == chapter.Id)
            return;

        var entries = chapter.Groups.SelectMany(group => group.Entries);
        var firstEntry = entries.FirstOrDefault(entry => _registry.GetPage(entry.PageId).IsImplemented) ?? entries.First();
        NavigateToEntry(firstEntry.EntryId, firstEntry.AnchorId);
    }

    public void NavigateToEntry(string entryId, string? explicitAnchorId = null)
    {
        var match = _registry.FindEntryWithChapter(entryId);
        if (match is null)
            return;

        var (chapter, entry) = match.Value;
        var chapterChanged = _currentChapter?.Id != chapter.Id;

        _currentChapter = chapter;

        foreach (var (id, railItem) in _railItems)
            railItem.IsSelected = string.Equals(id, chapter.Id, StringComparison.OrdinalIgnoreCase);

        if (chapterChanged || SubNavPanel.Children.Count == 0)
            RebuildSubNavigation(chapter);

        UpdateSubNavigationSelection(entry.EntryId);

        var pageDef = _registry.GetPage(entry.PageId);
        var context = new CatalogPageContext
        {
            Page = pageDef,
            Entry = entry,
            Environment = _environment,
            SandboxWindows = _sandboxWindows,
            NavigateToEntry = NavigateToEntry,
            RequestedAnchorId = explicitAnchorId ?? entry.AnchorId
        };

        var body = pageDef.CreateContent?.Invoke(context) ?? new PlannedPage(context);
        PageShell.BindPage(context, body);
    }

    private void RebuildSubNavigation(CatalogChapter chapter)
    {
        SubNavPanel.Children.Clear();
        _subNavEntryItems.Clear();

        var singleGroup = chapter.Groups.Count == 1;

        foreach (var group in chapter.Groups)
        {
            if (singleGroup)
            {
                foreach (var entry in group.Entries)
                    SubNavPanel.Children.Add(CreateSubNavEntryButton(entry, indented: false));
                continue;
            }

            var expanded = _groupExpansion.GetValueOrDefault(group.Id, group.IsExpandedByDefault);
            var groupContainer = new StackPanel { Spacing = 0 };

            var itemsPanel = new StackPanel
            {
                Spacing = 0,
                IsVisible = expanded
            };

            var chevron = new MaterialSymbol
            {
                Symbol = ExpansionSymbol(expanded),
                Width = 22,
                Height = 22,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.72
            };

            var headerTitle = new TextBlock
            {
                Text = group.Title,
                FontSize = 14,
                FontWeight = FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.72
            };

            var headerButton = new NavigationDrawerItem
            {
                IsSelected = false,
                Content = headerTitle,
                Badge = chevron
            };

            headerButton.Click += (_, _) =>
            {
                var next = !itemsPanel.IsVisible;
                _groupExpansion[group.Id] = next;
                itemsPanel.IsVisible = next;
                chevron.Symbol = ExpansionSymbol(next);
            };

            foreach (var entry in group.Entries)
                itemsPanel.Children.Add(CreateSubNavEntryButton(entry, indented: true));

            groupContainer.Children.Add(headerButton);
            groupContainer.Children.Add(itemsPanel);
            SubNavPanel.Children.Add(groupContainer);
        }

        static MaterialSymbolCodepoint ExpansionSymbol(bool expanded) =>
            expanded ? MaterialSymbolCodepoint.ArrowDropUp : MaterialSymbolCodepoint.ArrowDropDown;
    }

    private NavigationDrawerItem CreateSubNavEntryButton(CatalogNavEntry entry, bool indented)
    {
        var label = new TextBlock
        {
            Text = entry.Label,
            FontSize = 14,
            FontWeight = FontWeight.Normal,
            Margin = indented ? new Thickness(12, 0, 0, 0) : default,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        object? badgeContent = null;
        if (entry.IsSharedEntry || entry.OpensSandboxWindow)
        {
            var badges = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.55
            };

            if (entry.IsSharedEntry)
            {
                badges.Children.Add(new MaterialSymbol
                {
                    Symbol = MaterialSymbolCodepoint.SwapHoriz,
                    Width = 16,
                    Height = 16,
                    VerticalAlignment = VerticalAlignment.Center,
                    [ToolTip.TipProperty] = "Shared across Native and Material 3 chapters"
                });
            }

            if (entry.OpensSandboxWindow)
            {
                badges.Children.Add(new MaterialSymbol
                {
                    Symbol = MaterialSymbolCodepoint.OpenInNew,
                    Width = 14,
                    Height = 14,
                    VerticalAlignment = VerticalAlignment.Center,
                    [ToolTip.TipProperty] = "Opens in a sandbox window"
                });
            }

            badgeContent = badges;
        }

        var item = new NavigationDrawerItem
        {
            Content = label,
            Badge = badgeContent,
            [ToolTip.TipProperty] = $"{entry.Label} · {entry.Summary}"
        };

        item.Click += (_, _) => NavigateToEntry(entry.EntryId, entry.AnchorId);

        _subNavEntryItems[entry.EntryId] = item;
        return item;
    }

    private void UpdateSubNavigationSelection(string activeEntryId)
    {
        foreach (var (id, item) in _subNavEntryItems)
        {
            var isSelected = string.Equals(id, activeEntryId, StringComparison.OrdinalIgnoreCase);
            item.IsSelected = isSelected;
            if (item.Content is TextBlock label)
                label.FontWeight = isSelected ? FontWeight.Medium : FontWeight.Normal;
        }
    }

    private sealed class CompactDrawerMetricsTokenSource : ITokenSource
    {
        public event EventHandler? Changed { add { } remove { } }

        public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value)
        {
            if (ReferenceEquals(key, MaterialTokens.Comp.NavigationDrawer.ActiveIndicatorHeight))
            {
                value = 48d;
                return true;
            }

            if (ReferenceEquals(key, MaterialTokens.Comp.NavigationDrawer.ItemHorizontalPadding))
            {
                value = new Thickness(16, 0, 16, 0);
                return true;
            }

            value = null!;
            return false;
        }
    }
}
