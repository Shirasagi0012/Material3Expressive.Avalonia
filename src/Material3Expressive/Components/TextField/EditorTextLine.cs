using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

// TextPresenter.Render is sealed and snaps selection and cursor to whole DIPs.
// Bracket the layout's actual draw calls, preserving native shaping and hit tests.
internal class EditorTextLine(TextLine line) : TextLine
{
    internal TextLine Line { get; } = line;
    private SecureTextPresenter? _first, _last;
    private List<Rect>? _selectionBounds;
    private List<GraphemeBounds>? _ligatures, _pointerHits;
    private FlowDirection _direction;
    private ParagraphLine? _box;
    private SecureTextPresenter? _shadowOwner;

    internal ParagraphLine? MeasuredLine => _box;

    internal static void Install(TextLayout layout, SecureTextPresenter presenter, string? displayText,
        TextFieldParagraphLayout? paragraphs, List<int>? sourceOffsets)
    {
        var lines = (TextLine[])layout.TextLines;
        if (lines.Length == 0) return;
        Wrap(ref lines[0])._first = presenter;
        Wrap(ref lines[^1])._last = presenter;

        var boxes = paragraphs?.Measure(layout, presenter);
        if (paragraphs is null && presenter.LineHeight > 0 && double.IsFinite(presenter.LineHeight) &&
            presenter.LineStyle is { } style)
            boxes = ParagraphLine.Measure(lines,
                new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch),
                presenter.FontSize, presenter.LineHeight, style, (float)LayoutHelper.GetLayoutScale(presenter),
                presenter.IsDisplayEmpty);
        if (boxes is not null)
        {
            for (var i = 0; i < lines.Length; ++i) Wrap(ref lines[i])._box = boxes[i];
            var metrics = Metrics.GetValue(layout)!;
            LayoutHeight(metrics) = boxes[^1].Bottom;
            LayoutBaseline(metrics) = boxes[0].Baseline;
        }

        // Split multi-letter ligatures. Mixed runs use paragraph direction for pointer hits.
        if (displayText is not null)
        {
            var paragraph = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i] is EditorTextLine editor ? editor.Line : lines[i];
                var direction = paragraphs?.Direction(i, presenter.FlowDirection, ref paragraph) ?? presenter.FlowDirection;
                var mixed = line.TextRuns.Any(run => run is ShapedTextRun glyphs &&
                    glyphs.ShapedBuffer.IsLeftToRight != (direction == FlowDirection.LeftToRight));
                var end = line.FirstTextSourceIndex + line.Length - line.NewLineLength;
                var stops = line.TextRuns.Any(MayHaveLigature)
                    ? GraphemeBounds.Read(line, displayText, end, sourceOffsets, ligaturesOnly: true) : null;
                if (!mixed && stops is not { Count: > 0 }) continue;
                var wrapped = Wrap(ref lines[i]);
                wrapped._ligatures = stops;
                // SkParagraph uses the primary paragraph direction for the
                // near half, even in an opposite run. Keyboard stops remain logical.
                wrapped._pointerHits = mixed ? GraphemeBounds.Read(line, displayText, end, sourceOffsets) : stops;
                wrapped._direction = direction;
            }
        }
        Wrap(ref lines[0])._selectionBounds = presenter.SelectionBounds(layout, displayText, sourceOffsets);

        static bool MayHaveLigature(TextRun run)
        {
            if (run is not ShapedTextRun glyphs || run.Length < 2) return false;
            var buffer = glyphs.ShapedBuffer;
            if (buffer.Length != run.Length) return true;
            for (var i = 1; i < buffer.Length; i++)
                if (buffer[i].GlyphCluster == buffer[i - 1].GlyphCluster) return true;
            return false;
        }
    }

    // Keep editor layout, selection and output projection alive during paint changes.
    internal static void SetShadow(TextLayout layout, SecureTextPresenter? owner)
    {
        var lines = (TextLine[])layout.TextLines;
        for (var i = 0; i < lines.Length; ++i)
            if (lines[i] is EditorTextLine || owner is not null)
                Wrap(ref lines[i])._shadowOwner = owner;
    }

    private static EditorTextLine Wrap(ref TextLine current)
    {
        if (current is EditorTextLine wrapped) return wrapped;
        var result = new EditorTextLine(current);
        current = result;
        return result;
    }

    // TextPresenter uses both TextLayout's cached paragraph metrics and each
    // TextLine. Set them together before exposing the layout (Avalonia 12.1.5).
    private const string MetricType = "Avalonia.Media.TextFormatting.TextLayout+CachedMetrics, Avalonia.Base";

    // A field accessor would need a by-ref return of a private type, which the
    // runtime rejects. Read the reference once per standalone paragraph.
    private static readonly FieldInfo Metrics = typeof(TextLayout).GetField("_metrics",
        BindingFlags.NonPublic | BindingFlags.Instance) ?? throw new MissingFieldException(typeof(TextLayout).FullName, "_metrics");

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Height")]
    private static extern ref double LayoutHeight([UnsafeAccessorType(MetricType)] object metrics);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Baseline")]
    private static extern ref double LayoutBaseline([UnsafeAccessorType(MetricType)] object metrics);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Rectangle")]
    private static extern void SetRectangle(TextBounds bounds, Rect rectangle);

    public sealed override void Draw(DrawingContext context, Point origin)
    {
        if (_selectionBounds is { } bounds && _first?.EditorSelectionBrush is { } brush)
            foreach (var rect in bounds) context.FillRectangle(brush, rect.Translate((Vector)origin));
        var position = _box is { } box ? origin.WithY(origin.Y + box.DrawBaseline - Line.Baseline) : origin;
        if (_shadowOwner is { } owner && MaterialText.GetShadow(owner) is { HasInk: true } shadow)
            GlyphDrawing.DrawShadow(Line, context, position, shadow, owner);
        DrawText(context, position);
        _last?.DrawCursor(context, origin, this);
    }

    internal virtual bool AtSingleUnitEnd(int caret) =>
        Line.Length == 1 && Line.NewLineLength == 0 && caret == Line.FirstTextSourceIndex + 1;

    protected virtual void DrawText(DrawingContext context, Point origin) => Line.Draw(context, origin);

    public override int FirstTextSourceIndex => Line.FirstTextSourceIndex;
    public override int Length => Line.Length;
    public override int NewLineLength => Line.NewLineLength;
    public override int TrailingWhitespaceLength => Line.TrailingWhitespaceLength;
    public override IReadOnlyList<TextRun> TextRuns => Line.TextRuns;
    public override TextLineBreak? TextLineBreak => Line.TextLineBreak;
    public override double Baseline => _box?.Baseline ?? Line.Baseline;
    public override double Extent => Line.Extent;
    public override bool HasCollapsed => Line.HasCollapsed;
    public override bool HasOverflowed => Line.HasOverflowed;
    public override double Height => _box?.Height ?? Line.Height;
    public override double OverhangAfter => Line.OverhangAfter;
    public override double OverhangLeading => Line.OverhangLeading;
    public override double OverhangTrailing => Line.OverhangTrailing;
    public override double Start => Line.Start;
    public override double Width => Line.Width;
    public override double WidthIncludingTrailingWhitespace => Line.WidthIncludingTrailingWhitespace;
    public override CharacterHit GetCharacterHitFromDistance(double distance)
    {
        if (_pointerHits is not null)
            foreach (var glyph in _pointerHits)
                if (distance >= glyph.Left && distance < glyph.Right) return new(glyph.Hit(distance, _direction));
        return Line.GetCharacterHitFromDistance(distance);
    }

    public override double GetDistanceFromCharacterHit(CharacterHit hit)
    {
        if (_ligatures is not null)
            foreach (var glyph in _ligatures)
                if (glyph.Start == hit.FirstCharacterIndex + hit.TrailingLength) return glyph.Leading;
        return Line.GetDistanceFromCharacterHit(hit);
    }

    public override CharacterHit GetNextCaretCharacterHit(CharacterHit hit)
    {
        if (_ligatures is not null)
            foreach (var glyph in _ligatures)
                if (glyph.Start == hit.FirstCharacterIndex + hit.TrailingLength) return new(glyph.End);
        return Line.GetNextCaretCharacterHit(hit);
    }

    public override CharacterHit GetPreviousCaretCharacterHit(CharacterHit hit)
    {
        if (_ligatures is not null)
            foreach (var glyph in _ligatures)
                if (glyph.End == hit.FirstCharacterIndex + hit.TrailingLength) return new(glyph.Start);
        return Line.GetPreviousCaretCharacterHit(hit);
    }

    public override CharacterHit GetBackspaceCaretCharacterHit(CharacterHit hit) => Line.GetBackspaceCaretCharacterHit(hit);
    public override IReadOnlyList<TextBounds> GetTextBounds(int start, int length)
    {
        var bounds = Line.GetTextBounds(start, length);
        if (_box is { } box)
            foreach (var segment in bounds)
                SetRectangle(segment, segment.Rectangle.WithHeight(box.Height));
        return bounds;
    }
    public override void Justify(JustificationProperties properties) => Line.Justify(properties);
    public override TextLine Collapse(params TextCollapsingProperties?[] properties) => Line.Collapse(properties);
    public override void Dispose() => Line.Dispose();
}
