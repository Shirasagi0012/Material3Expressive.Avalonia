using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ComposeAnimation;
using ControlCatalog.Controls;
using ControlCatalog.Models;
using ControlCatalog.Pages;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialColorUtilities.DynamicColors;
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
    private readonly List<(CatalogChapter Chapter, CatalogNavEntry Entry)> _flatSearchIndex = [];

    private WindowNotificationManager? _notifications;
    private CatalogChapter _currentChapter = null!;
    private CatalogNavEntry _currentEntry = null!;
    private bool _syncingEnvControls;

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

        BuildFlatSearchIndex();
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

    private void BuildFlatSearchIndex()
    {
        _flatSearchIndex.Clear();
        foreach (var chapter in _registry.Chapters)
        {
            foreach (var group in chapter.Groups)
            {
                _groupExpansion[group.Id] = group.IsExpandedByDefault;
                foreach (var entry in group.Entries)
                    _flatSearchIndex.Add((chapter, entry));
            }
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

            var targetChapter = chapter;
            item.Click += (_, _) => SelectChapter(targetChapter);
            _railItems[chapter.Id] = item;
            ChapterRail.Items.Add(item);
        }
    }

    private void SelectChapter(CatalogChapter chapter)
    {
        if (_currentChapter?.Id == chapter.Id)
            return;

        var firstEntry = chapter.Groups
            .SelectMany(g => g.Entries)
            .FirstOrDefault(e => _registry.GetPage(e.PageId).IsImplemented)
            ?? chapter.Groups.SelectMany(g => g.Entries).First();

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
        _currentEntry = entry;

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

            var expanded = _groupExpansion.GetValueOrDefault(group.Id, true);
            var groupContainer = new StackPanel { Spacing = 0 };

            var itemsPanel = new StackPanel
            {
                Spacing = 0,
                IsVisible = expanded
            };

            var chevron = new MaterialSymbol
            {
                Symbol = expanded ? MaterialSymbolCodepoint.ArrowDropUp : MaterialSymbolCodepoint.ArrowDropDown,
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

            var groupId = group.Id;
            headerButton.Click += (_, _) =>
            {
                var next = !itemsPanel.IsVisible;
                _groupExpansion[groupId] = next;
                itemsPanel.IsVisible = next;
                chevron.Symbol = next ? MaterialSymbolCodepoint.ArrowDropUp : MaterialSymbolCodepoint.ArrowDropDown;
            };

            foreach (var entry in group.Entries)
                itemsPanel.Children.Add(CreateSubNavEntryButton(entry, indented: true));

            groupContainer.Children.Add(headerButton);
            groupContainer.Children.Add(itemsPanel);
            SubNavPanel.Children.Add(groupContainer);
        }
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

        var entryId = entry.EntryId;
        var anchorId = entry.AnchorId;
        item.Click += (_, _) => NavigateToEntry(entryId, anchorId);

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

    // --- Global Search (Ctrl+K) ---

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
        {
            e.Handled = true;
            OpenSearchDialog();
        }
    }

    private void OnOpenSearch(object? sender, RoutedEventArgs e) => OpenSearchDialog();

    private void OpenSearchDialog()
    {
        SearchDialog.IsOpen = true;
        RebuildSearchResults(SearchBox.Text ?? string.Empty);
        Dispatcher.UIThread.Post(() =>
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void OnCloseSearch(object? sender, RoutedEventArgs e) => SearchDialog.IsOpen = false;

    private void OnDismissSearchDialog(object? sender, DismissRequestedEventArgs e) => SearchDialog.IsOpen = false;

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) =>
        RebuildSearchResults(SearchBox.Text ?? string.Empty);

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SearchResultsPanel.Children.FirstOrDefault() is ClickableSurface { Tag: CatalogNavEntry entry })
        {
            e.Handled = true;
            SearchDialog.IsOpen = false;
            NavigateToEntry(entry.EntryId, entry.AnchorId);
        }
    }

    private void RebuildSearchResults(string query)
    {
        SearchResultsPanel.Children.Clear();
        var trimmed = query.Trim();

        var matches = _flatSearchIndex
            .Where(item =>
            {
                if (string.IsNullOrEmpty(trimmed))
                    return _registry.GetPage(item.Entry.PageId).IsImplemented;

                return item.Entry.Label.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || item.Entry.Summary.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || item.Chapter.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || (item.Entry.SearchKeywords?.Any(k => k.Contains(trimmed, StringComparison.OrdinalIgnoreCase)) ?? false);
            })
            .Take(16)
            .ToList();

        if (matches.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No matching entries.",
                Margin = new Thickness(12, 16),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.BindTokenBrush(TextBlock.ForegroundProperty, MaterialTokens.Sys.Color.OnSurfaceVariant);
            SearchResultsPanel.Children.Add(empty);
            return;
        }

        foreach (var (chapter, entry) in matches)
        {
            var page = _registry.GetPage(entry.PageId);
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12
            };

            var info = new StackPanel { Spacing = 2 };
            var titleLine = new TextBlock
            {
                Text = $"{entry.Label}  ·  {entry.Summary}",
                FontSize = 14,
                FontWeight = FontWeight.Medium
            };
            var subLine = new TextBlock
            {
                Text = $"{chapter.Title}{(entry.IsSharedEntry ? " · Shared" : "")}{(entry.OpensSandboxWindow ? " · Sandbox" : "")}",
                FontSize = 12
            };
            subLine.BindTokenBrush(TextBlock.ForegroundProperty, MaterialTokens.Sys.Color.OnSurfaceVariant);
            info.Children.Add(titleLine);
            info.Children.Add(subLine);
            grid.Children.Add(info);

            var status = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            status.BindTokenBrush(
                Border.BackgroundProperty,
                page.IsImplemented ? MaterialTokens.Sys.Color.PrimaryContainer : MaterialTokens.Sys.Color.SurfaceContainerHighest);

            var statusText = new TextBlock
            {
                Text = page.IsImplemented ? "Sample" : "Planned",
                FontSize = 11,
                FontWeight = FontWeight.Medium
            };
            statusText.BindTokenBrush(
                TextBlock.ForegroundProperty,
                page.IsImplemented ? MaterialTokens.Sys.Color.OnPrimaryContainer : MaterialTokens.Sys.Color.OnSurfaceVariant);
            status.Child = statusText;
            Grid.SetColumn(status, 1);
            grid.Children.Add(status);

            var itemButton = new ClickableSurface
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 10),
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Tag = entry,
                Content = grid
            };
            itemButton.Click += (_, _) =>
            {
                SearchDialog.IsOpen = false;
                NavigateToEntry(entry.EntryId, entry.AnchorId);
            };

            SearchResultsPanel.Children.Add(itemButton);
        }
    }

    // --- Global Environment Controls ---

    private void BuildEnvironmentDialogControls()
    {
        EnvSeedSwatchesPanel.Children.Clear();
        foreach (var preset in CatalogEnvironment.SeedPresets)
        {
            var swatch = new ClickableSurface
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(preset.Color),
                BorderThickness = new Thickness(2),
                Tag = preset.Color,
                [ToolTip.TipProperty] = preset.Name
            };
            var color = preset.Color;
            swatch.Click += (_, _) => _environment.SeedColor = color;
            EnvSeedSwatchesPanel.Children.Add(swatch);
        }

        EnvVariantChipsPanel.Children.Clear();
        Variant[] variants = [Variant.TonalSpot, Variant.Vibrant, Variant.Expressive, Variant.Content, Variant.Neutral];
        foreach (var variant in variants)
        {
            var chip = new FilterChip
            {
                Content = variant.ToString(),
                Tag = variant
            };
            var v = variant;
            chip.Click += (_, _) => _environment.ColorVariant = v;
            EnvVariantChipsPanel.Children.Add(chip);
        }

        EnvContrastChipsPanel.Children.Clear();
        (string Label, double Value)[] contrasts = [("Standard", 0.0), ("Medium", 0.5), ("High", 1.0)];
        foreach (var (label, level) in contrasts)
        {
            var chip = new FilterChip
            {
                Content = label,
                Tag = level
            };
            var c = level;
            chip.Click += (_, _) => _environment.ContrastLevel = c;
            EnvContrastChipsPanel.Children.Add(chip);
        }
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => SyncEnvironment();

    private void SyncEnvironment()
    {
        _syncingEnvControls = true;
        try
        {
            FlowDirection = _environment.FlowDirection;
            ThemeToggleButton.Symbol = _environment.IsDark ? MaterialSymbolCodepoint.LightMode : MaterialSymbolCodepoint.DarkMode;
            EnvDarkSwitch.IsChecked = _environment.IsDark;
            EnvCompactSwitch.IsChecked = _environment.IsCompactDensity;
            EnvRtlSwitch.IsChecked = _environment.IsRightToLeft;

            foreach (var swatch in EnvSeedSwatchesPanel.Children.OfType<ClickableSurface>())
            {
                var selected = swatch.Tag is Color c && c == _environment.SeedColor;
                if (selected)
                    swatch.BindTokenBrush(ClickableSurface.BorderBrushProperty, MaterialTokens.Sys.Color.OnSurface);
                else
                    swatch.ClearTokenBrush(ClickableSurface.BorderBrushProperty, Brushes.Transparent);
            }

            foreach (var chip in EnvVariantChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is Variant v && v == _environment.ColorVariant;

            foreach (var chip in EnvContrastChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is double d && Math.Abs(d - _environment.ContrastLevel) < 0.01;
        }
        finally
        {
            _syncingEnvControls = false;
        }
    }

    private void OnToggleTheme(object? sender, RoutedEventArgs e) => _environment.ToggleDarkMode();

    private void OnOpenEnvironment(object? sender, RoutedEventArgs e) => EnvDialog.IsOpen = true;

    private void OnCloseEnvironment(object? sender, RoutedEventArgs e) => EnvDialog.IsOpen = false;

    private void OnDismissEnvDialog(object? sender, DismissRequestedEventArgs e) => EnvDialog.IsOpen = false;

    private void OnEnvDarkSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.ThemeVariant = EnvDarkSwitch.IsChecked == true
            ? Avalonia.Styling.ThemeVariant.Dark
            : Avalonia.Styling.ThemeVariant.Light;
    }

    private void OnEnvCompactSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.IsCompactDensity = EnvCompactSwitch.IsChecked == true;
    }

    private void OnEnvRtlSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.IsRightToLeft = EnvRtlSwitch.IsChecked == true;
    }

    private void OnResetEnvironment(object? sender, RoutedEventArgs e) => _environment.ResetDefaults();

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
