// Foundation TextLinkScope.kt, pinned Compose baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Media.TextFormatting;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>Hosts a text paragraph and one keyboard/automation target per visible inline link.</summary>
public sealed class TextLinkHost : Control
{
    public static readonly StyledProperty<TextBlock?> ContentProperty =
        AvaloniaProperty.Register<TextLinkHost, TextBlock?>(nameof(Content));
    [Content]
    public TextBlock? Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value); }

    private readonly Dictionary<TextLink, LinkTarget> _targets = new();
    private TextLayout? _positionedLayout;
    protected override bool BypassFlowDirectionPolicies => true;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ContentProperty) return;
        foreach (var link in _targets.Keys.ToArray()) RemoveTarget(link);
        if (change.OldValue is TextBlock previous)
        {
            previous.LayoutUpdated -= OnParagraphLayoutUpdated;
            _positionedLayout = null;
            LogicalChildren.Remove(previous);
            VisualChildren.Remove(previous);
        }
        if (Content is { } paragraph)
        {
            LogicalChildren.Add(paragraph);
            VisualChildren.Add(paragraph);
            paragraph.LayoutUpdated += OnParagraphLayoutUpdated;
        }
        InvalidateMeasure();
    }

    private void RemoveTarget(TextLink link)
    {
        var target = _targets[link];
        _targets.Remove(link);
        LogicalChildren.Remove(target);
        VisualChildren.Remove(target);
        link.SetInteraction(false, false, false);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Content?.Measure(availableSize);
        return Content?.DesiredSize ?? default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Content is not { } paragraph) return finalSize;
        paragraph.Arrange(new Rect(finalSize));
        PositionLinks(paragraph);
        return finalSize;
    }

    private void OnParagraphLayoutUpdated(object? sender, EventArgs e)
    {
        // A new inline layout can have exactly the previous desired size, leaving the host's arrange valid.
        if (Content is { IsArrangeValid: true } paragraph && !ReferenceEquals(_positionedLayout, paragraph.TextLayout))
            PositionLinks(paragraph);
    }

    private void PositionLinks(TextBlock paragraph)
    {
        var layout = _positionedLayout = paragraph.TextLayout;
        var padding = paragraph.UseLayoutRounding
            ? LayoutHelper.RoundLayoutThickness(paragraph.Padding, LayoutHelper.GetLayoutScale(paragraph))
            : paragraph.Padding;
        var material = paragraph as MaterialTextBlock;
        var overflow = Math.Min(0, paragraph.Bounds.Height - (material?.ParagraphHeight ?? layout.Height));
        var top = padding.Top + (paragraph.VerticalAlignment switch
        {
            VerticalAlignment.Center => overflow / 2,
            VerticalAlignment.Bottom => overflow,
            _ => 0
        });
        var origin = new Vector(padding.Left, top);
        var matrix = paragraph.TransformToVisual(this) ?? Matrix.Identity;
        var visibleEnd = 0;
        if (layout.TextLines.LastOrDefault() is { } last)
        {
            // The trailing ellipsis occupies one synthetic character in Avalonia's collapsed runs.
            var length = last.HasCollapsed ? Math.Max(0, last.TextRuns.Sum(r => r.Length) - 1) : last.Length;
            visibleEnd = last.FirstTextSourceIndex + length;
        }
        var visible = new HashSet<TextLink>();
        var position = 0;
        var childIndex = 1;
        if (paragraph.Inlines is { } inlines) Visit(inlines);
        foreach (var link in _targets.Keys.Where(link => !visible.Contains(link)).ToArray()) RemoveTarget(link);

        void Visit(InlineCollection items)
        {
            foreach (var item in items)
            {
                var start = position;
                switch (item)
                {
                    case Run run: position += run.Text?.Length ?? 0; break;
                    case LineBreak: position += Environment.NewLine.Length; break;
                    case InlineUIContainer: position++; break;
                    case Span span: Visit(span.Inlines); break;
                }
                if (item is not TextLink link || start == position) continue;
                var end = Math.Min(visibleEnd, position);
                if (end <= start) continue;
                var regions = layout.HitTestTextRange(start, end - start)
                    .Select(r => (material?.ToDisplayBounds(r) ?? r).Translate(origin).Intersect(new Rect(paragraph.Bounds.Size)).TransformToAABB(matrix))
                    .Where(r => r.Width > 0 && r.Height > 0).ToArray();
                if (regions.Length == 0) continue;
                visible.Add(link);
                if (!_targets.TryGetValue(link, out var target))
                {
                    target = new LinkTarget(link);
                    _targets.Add(link, target);
                    LogicalChildren.Insert(childIndex, target);
                    VisualChildren.Insert(childIndex, target);
                }
                else if (VisualChildren.IndexOf(target) != childIndex)
                {
                    LogicalChildren.Move(LogicalChildren.IndexOf(target), childIndex);
                    VisualChildren.Move(VisualChildren.IndexOf(target), childIndex);
                }
                childIndex++;
                AutomationProperties.SetName(target, link.Inlines.Text);
                target.SetRegions(regions);
            }
        }
    }

    private sealed class LinkTarget : Button, ICustomHitTest, IInputElement
    {
        private readonly TextLink _link;
        private Rect[] _regions = [];
        private SelectableKeyActivation _activation;
        private IDisposable? _firstStyle;
        private bool _styleReady;
        protected override bool BypassFlowDirectionPolicies => true;

        public LinkTarget(TextLink link)
        {
            _link = link;
            FocusAdorner = null;
            Cursor = new Cursor(StandardCursorType.Hand);
            UseLayoutRounding = false;
        }

        public void SetRegions(Rect[] regions)
        {
            var bounds = regions.Aggregate((a, b) => a.Union(b));
            var local = regions.Select(r => r.Translate(new Vector(-bounds.X, -bounds.Y))).ToArray();
            if (!_regions.SequenceEqual(local))
            {
                _regions = local;
                InvalidateVisual();
            }
            Measure(bounds.Size);
            Arrange(bounds);
        }

        public bool HitTest(Point point) => _regions.Any(r => r.Contains(point));

        // TextLinkScope uses combinedClickable. Only the regular clickable node
        // requests mouse focus in Core. Preserve the previous keyboard target.
        bool IInputElement.Focus(NavigationMethod method, KeyModifiers modifiers) =>
            method != NavigationMethod.Pointer && Focus(method, modifiers);

        protected override void OnClick()
        {
            if (!_activation.SuppressClick) _link.Activate(this);
        }

        protected override void OnKeyDown(KeyEventArgs e) => _activation.KeyDown(this, e, base.OnKeyDown);
        protected override void OnKeyUp(KeyEventArgs e) => _activation.KeyUp(this, e, base.OnKeyUp, OnClick);

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if ((change.Property == IsFocusedProperty && !IsFocused) ||
                (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled)) _activation.Cancel();
            if (change.Property == IsFocusedProperty || change.Property == IsPointerOverProperty ||
                change.Property == IsPressedProperty || change.Property == IsEffectivelyEnabledProperty)
                UpdateInteraction();
        }

        private void UpdateInteraction()
        {
            if (_link is null || !this.IsAttachedToVisualTree()) return;
            var pressed = IsEffectivelyEnabled && (IsPressed || _activation.IsActive);
            // Core installs a changed StyleAnnotation in an effect. The paragraph
            // reads that first stateful annotation in the following composition.
            // Only explicit link themes project interaction-dependent span styles.
            if (!_styleReady && _link.Theme is not null && (IsFocused || IsPointerOver || pressed))
            {
                var scope = AnimationScope.Get(this);
                _firstStyle ??= scope.ScheduleFrameCommit(() =>
                    _firstStyle = scope.ScheduleFrameCommit(() =>
                    {
                        _firstStyle = null;
                        _styleReady = true;
                        UpdateInteraction();
                    }));
                return;
            }
            _link.SetInteraction(IsFocused, IsPointerOver, pressed);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _firstStyle?.Dispose();
            _firstStyle = null;
            _styleReady = false;
            _activation.Cancel();
            _link.SetInteraction(false, false, false);
            base.OnDetachedFromVisualTree(e);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new LinkPeer(this);
        private sealed class LinkPeer(LinkTarget owner) : ButtonAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Hyperlink;
        }
    }
}
