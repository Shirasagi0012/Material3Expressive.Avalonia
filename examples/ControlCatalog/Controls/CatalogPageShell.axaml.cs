using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ControlCatalog.Models;
using Material3Expressive.Components;
using Material3Expressive.Tokens;

namespace ControlCatalog.Controls;

public partial class CatalogPageShell : UserControl
{
    private const double HeroArtworkBreakpointWidth = 880;

    private readonly Dictionary<string, Control> _anchors = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TocEntry> _tocEntries = [];
    private readonly TranslateTransform _tocStickyTransform = new();
    private string? _activeAnchorId;
    private double? _anchorJumpOffset;

    private sealed record TocEntry(string AnchorId, Control Target, SelectableSurface Surface, TextBlock Label);

    public CatalogPageShell()
    {
        InitializeComponent();
        TocContainer.RenderTransform = _tocStickyTransform;
        SizeChanged += OnShellSizeChanged;
        PageScrollViewer.ScrollChanged += OnPageScrollChanged;
    }

    public void BindPage(CatalogPageContext context, Control body)
    {
        var page = context.Page;

        HeroTitle.Text = page.Title;
        HeroSubtitle.Text = page.Subtitle;
        TocPageTitle.Text = page.Title;
        HeroVisual.Kind = page.ArtworkKind;

        if (!string.IsNullOrWhiteSpace(page.DualEntryGuide))
        {
            DualEntryGuideText.Text = page.DualEntryGuide;
            DualEntryBanner.IsVisible = true;
        }
        else
        {
            DualEntryBanner.IsVisible = false;
        }

        _tocStickyTransform.Y = 0;
        _anchorJumpOffset = null;
        BodyPresenter.Content = body;

        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(BodyPresenter.Content, body))
                return;

            UpdateResponsiveLayout();
            CollectAnchorsAndBuildToc(body);
            if (!string.IsNullOrWhiteSpace(context.RequestedAnchorId))
                ScrollToAnchor(context.RequestedAnchorId);
            else
                PageScrollViewer.Offset = Vector.Zero;

            UpdateStickyTocAndActiveItem();
        }, DispatcherPriority.Loaded);
    }

    public void ScrollToAnchor(string anchorId)
    {
        if (!_anchors.TryGetValue(anchorId, out var target))
            return;

        var transform = target.TransformToVisual(PageScrollViewer);
        if (transform is null)
            return;

        var point = transform.Value.Transform(new Point(0, 0));
        var targetY = Math.Max(0, PageScrollViewer.Offset.Y + point.Y - 24);
        PageScrollViewer.Offset = new Vector(PageScrollViewer.Offset.X, targetY);
        // Near the end, several anchors can scroll to the same clamped offset.
        _anchorJumpOffset = PageScrollViewer.Offset.Y;
        SetActiveTocAnchor(anchorId);
    }

    private void CollectAnchorsAndBuildToc(Control body)
    {
        _anchors.Clear();
        _tocEntries.Clear();
        TocItemsPanel.Children.Clear();
        _activeAnchorId = null;

        foreach (var visual in body.GetVisualDescendants())
        {
            if (visual is TextBlock heading && heading.Tag is CatalogSectionAnchor section)
            {
                // Keep section headings registered for dual-entry anchor jumps.
                _anchors.TryAdd(section.Id, heading);
            }
            else if (visual is ExampleCard card
                     && !string.IsNullOrWhiteSpace(card.AnchorId)
                     && !string.IsNullOrWhiteSpace(card.Title))
            {
                AddTocItem(card.AnchorId, card.Title, card);
            }
        }

        UpdateTocVisibility();

        if (_tocEntries.Count > 0)
            SetActiveTocAnchor(_tocEntries[0].AnchorId);
    }

    private void AddTocItem(string anchorId, string title, Control target)
    {
        if (!_anchors.TryAdd(anchorId, target))
            return;

        var label = new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeight.Normal,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 20
        };

        var surface = new SelectableSurface
        {
            Content = label
        };
        surface.Classes.Add("toc-item");

        surface.Click += (_, _) => ScrollToAnchor(anchorId);

        _tocEntries.Add(new TocEntry(anchorId, target, surface, label));
        TocItemsPanel.Children.Add(surface);
    }

    private void SetActiveTocAnchor(string? anchorId)
    {
        if (string.Equals(_activeAnchorId, anchorId, StringComparison.OrdinalIgnoreCase))
            return;

        // If a section heading anchor was requested, highlight its nearest following card in the TOC.
        var resolvedId = _tocEntries.Any(e => string.Equals(e.AnchorId, anchorId, StringComparison.OrdinalIgnoreCase))
            ? anchorId
            : FindNearestTocAnchor(anchorId);

        _activeAnchorId = resolvedId;

        foreach (var entry in _tocEntries)
        {
            var isActive = string.Equals(entry.AnchorId, resolvedId, StringComparison.OrdinalIgnoreCase);
            entry.Surface.IsSelected = isActive;
            entry.Label.FontWeight = isActive ? FontWeight.SemiBold : FontWeight.Normal;
        }
    }

    private string? FindNearestTocAnchor(string? sectionAnchorId)
    {
        if (string.IsNullOrWhiteSpace(sectionAnchorId)
            || !_anchors.TryGetValue(sectionAnchorId, out var sectionTarget))
        {
            return _tocEntries.FirstOrDefault()?.AnchorId;
        }

        var sectionTransform = sectionTarget.TransformToVisual(PageRootStack);
        if (sectionTransform is null)
            return _tocEntries.FirstOrDefault()?.AnchorId;

        var sectionY = sectionTransform.Value.Transform(new Point(0, 0)).Y;
        foreach (var entry in _tocEntries)
        {
            var t = entry.Target.TransformToVisual(PageRootStack);
            if (t is not null && t.Value.Transform(new Point(0, 0)).Y >= sectionY - 8)
                return entry.AnchorId;
        }

        return _tocEntries.FirstOrDefault()?.AnchorId;
    }

    private void OnPageScrollChanged(object? sender, ScrollChangedEventArgs e) =>
        UpdateStickyTocAndActiveItem();

    private void UpdateStickyTocAndActiveItem()
    {
        if (!TocContainer.IsVisible)
            return;

        // Keep TOC pinned 24 DIP below top of viewport once user scrolls past HeroBannerGrid.
        var columnsTransform = ContentColumnsGrid.TransformToVisual(PageRootStack);
        if (columnsTransform is not null)
        {
            var columnsTop = columnsTransform.Value.Transform(new Point(0, 0)).Y;
            var desiredY = Math.Max(0, PageScrollViewer.Offset.Y - columnsTop + 24);
            var maxY = Math.Max(0, ContentColumnsGrid.Bounds.Height - TocContainer.Bounds.Height);
            _tocStickyTransform.Y = Math.Min(desiredY, maxY);
        }

        // Scroll spy: highlight the last card whose top is near or above the upper reading threshold.
        if (_tocEntries.Count == 0)
            return;

        if (_anchorJumpOffset is { } jumpOffset && Math.Abs(PageScrollViewer.Offset.Y - jumpOffset) < 0.5)
            return;

        _anchorJumpOffset = null;
        var maxOffset = PageScrollViewer.Extent.Height - PageScrollViewer.Viewport.Height;
        if (maxOffset > 0 && PageScrollViewer.Offset.Y >= maxOffset - 0.5)
        {
            SetActiveTocAnchor(_tocEntries[^1].AnchorId);
            return;
        }

        var activeId = _tocEntries[0].AnchorId;
        foreach (var entry in _tocEntries)
        {
            var t = entry.Target.TransformToVisual(PageScrollViewer);
            if (t is null)
                continue;

            var viewportY = t.Value.Transform(new Point(0, 0)).Y;
            if (viewportY <= 140)
                activeId = entry.AnchorId;
            else
                break;
        }

        SetActiveTocAnchor(activeId);
    }

    private void OnShellSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveLayout();
        UpdateStickyTocAndActiveItem();
    }

    private void UpdateResponsiveLayout()
    {
        var showArtwork = Bounds.Width >= HeroArtworkBreakpointWidth;
        HeroVisual.IsVisible = showArtwork;
        HeroBannerGrid.ColumnSpacing = showArtwork ? 16 : 0;

        if (HeroBannerGrid.ColumnDefinitions.Count == 2)
        {
            HeroBannerGrid.ColumnDefinitions[0].MinWidth = showArtwork ? 480 : 0;
            HeroBannerGrid.ColumnDefinitions[0].Width = showArtwork
                ? new GridLength(1.2, GridUnitType.Star)
                : new GridLength(1, GridUnitType.Star);
            HeroBannerGrid.ColumnDefinitions[1].Width = showArtwork
                ? new GridLength(0.8, GridUnitType.Star)
                : new GridLength(0, GridUnitType.Pixel);
        }

        UpdateTocVisibility();
    }

    private void UpdateTocVisibility()
    {
        TocContainer.IsVisible = _tocEntries.Count > 0 && Bounds.Width >= 920;
    }

    private void OnScrollToTop(object? sender, RoutedEventArgs e)
    {
        _anchorJumpOffset = null;
        PageScrollViewer.Offset = Vector.Zero;
        UpdateStickyTocAndActiveItem();
    }
}
