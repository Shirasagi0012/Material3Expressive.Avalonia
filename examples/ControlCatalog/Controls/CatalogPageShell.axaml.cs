using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ControlCatalog.Models;
using Material3Expressive.Components;
using SmoothScroll.Avalonia.Composition;
using SmoothScroll.Avalonia.Controls;
using SmoothScroll.Avalonia.Interaction;

namespace ControlCatalog.Controls;

public partial class CatalogPageShell : UserControl
{
    private const double HeroArtworkBreakpointWidth = 880;
    private const double TocTopInset = 24;

    private readonly Dictionary<string, Control> _anchors = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TocEntry> _tocEntries = [];
    private readonly TranslateTransform _tocStickyTransform = new();
    private IDisposable? _tocRegistration;
    private string? _activeAnchorId;
    private double? _anchorJumpOffset;

    private sealed record TocEntry(string AnchorId, Control Target, SelectableSurface Surface, TextBlock Label);

    public CatalogPageShell()
    {
        InitializeComponent();
        TocContainer.RenderTransform = _tocStickyTransform;
        PageScrollViewer.TemplateApplied += (_, _) =>
        {
            _tocRegistration?.Dispose();
            _tocRegistration = (PageScrollViewer.Presenter as ScrollViewerPresenter)?.AttachVerticalScroll(AttachStickyToc);
        };
        PageScrollViewer.LayoutUpdated += OnPageLayoutUpdated;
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

            UpdateActiveTocItem();
        }, DispatcherPriority.Loaded);
    }

    public void ScrollToAnchor(string anchorId)
    {
        if (!_anchors.TryGetValue(anchorId, out var target) || GetPageY(target) is not { } pageY)
            return;

        var targetY = Math.Max(0, pageY - 24);
        PageScrollViewer.Offset = new Vector(PageScrollViewer.Offset.X, targetY);
        // Near the end, several anchors can scroll to the same clamped offset.
        _anchorJumpOffset = PageScrollViewer.Offset.Y;
        SetActiveTocAnchor(anchorId);
    }

    // The stack's arranged offset can be rounded or several scroll updates behind.
    private double? GetPageY(Control target) =>
        target.TranslatePoint(default, PageRootStack)?.Y + PageRootStack.Margin.Top;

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

        if (GetPageY(sectionTarget) is not { } sectionY)
            return _tocEntries.FirstOrDefault()?.AnchorId;

        foreach (var entry in _tocEntries)
        {
            if (GetPageY(entry.Target) >= sectionY - 8)
                return entry.AnchorId;
        }

        return _tocEntries.FirstOrDefault()?.AnchorId;
    }

    private void OnPageLayoutUpdated(object? sender, EventArgs e)
    {
        if (!TocContainer.IsVisible)
            return;

        // Pointer coordinates use the arranged page position, which can lag the scroll tracker.
        var pin = PageRootStack.Margin.Top + TocTopInset;
        var columnsTop = PageRootStack.Bounds.Y + ContentColumnsGrid.Bounds.Y;
        var limit = Math.Max(0, ContentColumnsGrid.Bounds.Height - TocContainer.Bounds.Height);
        _tocStickyTransform.Y = Math.Clamp(pin - columnsTop, 0, limit);
    }

    private IDisposable AttachStickyToc(InteractionTracker tracker)
    {
        // Add only the difference between the live and arranged positions. Both clamps
        // follow the current hero and column sizes, including when the page changes.
        var toc = ElementComposition.GetElementVisual(TocContainer)!;
        const string limit = "Max(0, Columns.Size.Y - this.Target.Size.Y)";
        const string live = $"Clamp((Tracker.Position.Y + Inset) - Columns.Offset.Y, 0, {limit})";
        const string arranged = $"Clamp(Pin - (Page.Offset.Y + Columns.Offset.Y), 0, {limit})";
        var animation = toc.Compositor.CreateExpressionAnimation($"Vector3(0, {live} - {arranged}, 0)");
        animation.SetReferenceParameter("Tracker", tracker);
        animation.SetReferenceParameter("Page", ElementComposition.GetElementVisual(PageRootStack)!);
        animation.SetReferenceParameter("Columns", ElementComposition.GetElementVisual(ContentColumnsGrid)!);
        animation.SetScalarParameter("Inset", (float)TocTopInset);
        animation.SetScalarParameter("Pin", (float)(PageRootStack.Margin.Top + TocTopInset));
        toc.StartAndEvaluateAnimation(nameof(CompositionVisual.Translation), animation);
        return new StickyTocAnimation(toc);
    }

    private sealed class StickyTocAnimation(CompositionVisual visual) : IDisposable
    {
        public void Dispose() => visual.StopAnimation(nameof(CompositionVisual.Translation));
    }

    private void OnPageScrollChanged(object? sender, ScrollChangedEventArgs e) =>
        UpdateActiveTocItem();

    private void UpdateActiveTocItem()
    {
        // Scroll spy: highlight the last card whose top is near or above the upper reading threshold.
        if (!TocContainer.IsVisible || _tocEntries.Count == 0)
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
        var threshold = PageScrollViewer.Offset.Y + 140;
        foreach (var entry in _tocEntries)
        {
            if (GetPageY(entry.Target) is not { } pageY)
                continue;

            if (pageY <= threshold)
                activeId = entry.AnchorId;
            else
                break;
        }

        SetActiveTocAnchor(activeId);
    }

    private void OnShellSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveLayout();
        UpdateActiveTocItem();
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
        UpdateActiveTocItem();
    }
}
