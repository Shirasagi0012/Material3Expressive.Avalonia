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
    protected TextLine Line { get; } = line;
    private SecureTextPresenter? _first, _last;
    private ParagraphLine? _box;

    internal static void Install(TextLayout layout, SecureTextPresenter presenter)
    {
        var lines = (TextLine[])layout.TextLines;
        if (lines.Length == 0) return;
        Wrap(ref lines[0])._first = presenter;
        Wrap(ref lines[^1])._last = presenter;

        if (presenter.TrimsLineHeight && ParagraphLine.Measure(layout,
            new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch),
            presenter.FontSize, presenter.LineHeight, centered: false, (float)LayoutHelper.GetLayoutScale(presenter),
            presenter.IsDisplayEmpty) is { } boxes)
        {
            for (var i = 0; i < lines.Length; ++i) Wrap(ref lines[i])._box = boxes[i];
            var metrics = Metrics.GetValue(layout)!;
            LayoutHeight(metrics) = boxes[^1].Bottom;
            LayoutBaseline(metrics) = boxes[0].Baseline;
        }

        static EditorTextLine Wrap(ref TextLine current)
        {
            if (current is EditorTextLine wrapped) return wrapped;
            var result = new EditorTextLine(current);
            current = result;
            return result;
        }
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
        _first?.DrawHighlight(context, origin);
        DrawText(context, _box is { } box ? origin.WithY(origin.Y + box.DrawBaseline - Line.Baseline) : origin);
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
    public override CharacterHit GetCharacterHitFromDistance(double distance) => Line.GetCharacterHitFromDistance(distance);
    public override double GetDistanceFromCharacterHit(CharacterHit hit) => Line.GetDistanceFromCharacterHit(hit);
    public override CharacterHit GetNextCaretCharacterHit(CharacterHit hit) => Line.GetNextCaretCharacterHit(hit);
    public override CharacterHit GetPreviousCaretCharacterHit(CharacterHit hit) => Line.GetPreviousCaretCharacterHit(hit);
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
