using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;

namespace Material3Expressive.Components;

// Avalonia's TextBox and TextPresenter share source UTF-16 offsets. Shape and wrap the
// output normally, and translate at the TextLine boundary used by their native hit testing.
internal sealed class OutputTextLine(TextLine line, OutputOffsetMapping map, StateTextField owner,
    int sourceLength, int displayLength, IReadOnlyList<TextSelection>? styledClusters, OutputGlyphPaint? paint) : TextLine
{
    private Dictionary<ShapedTextRun, List<OutputGlyphPaint.Slice>>? _paints = paint?.Prepare(line);

    internal static void Install(TextLayout layout, OutputOffsetMapping map, StateTextField owner, int sourceLength,
        int displayLength, IReadOnlyList<TextSelection>? styledClusters = null, OutputGlyphPaint? paint = null)
    {
        var lines = (TextLine[])layout.TextLines;
        for (var i = 0; i < lines.Length; i++)
            lines[i] = new OutputTextLine(lines[i], map, owner, sourceLength, displayLength, styledClusters, paint);
        // GetLineIndexFromCharacterIndex also checks this cached length before reading TextLines.
        SourceLength(layout) = sourceLength;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_textSourceLength")]
    private static extern ref int SourceLength(TextLayout layout);

    private int Display(int raw) => owner.DisplayOffset(map, Math.Clamp(raw, 0, sourceLength));
    private int Raw(int visual) => map.FromDisplay(Math.Clamp(visual, 0, displayLength)).Start;
    private static int Index(CharacterHit hit) => hit.FirstCharacterIndex + hit.TrailingLength;

    internal int DisplayLineEnd => Math.Min(displayLength, line.FirstTextSourceIndex + line.Length);

    internal (int Offset, bool EndAffinity) MoveToBoundary(bool end, bool document, int raw, bool currentAffinity)
    {
        var boundary = line.FirstTextSourceIndex;
        if (document) boundary = end ? displayLength : 0;
        else if (end) boundary = Math.Clamp(boundary + line.Length - line.TrailingWhitespaceLength, 0, displayLength);
        var range = map.FromSource(raw);
        var current = currentAffinity ? range.End : range.Start;
        return boundary == current ? (raw, currentAffinity) : Snap(boundary, boundary > current);
    }

    private (int Offset, bool EndAffinity) Snap(int visual, bool forward, double? x = null)
    {
        var raw = map.FromDisplay(Math.Clamp(visual, 0, displayLength));
        var start = map.FromSource(raw.Start).Start;
        var end = map.FromSource(raw.End).End;
        if (end == start) return (raw.Start, false);
        var trailing = x is { } distance
            ? Math.Abs(distance - line.GetDistanceFromCharacterHit(new(end))) <=
              Math.Abs(distance - line.GetDistanceFromCharacterHit(new(start)))
            : forward ? visual > start : visual >= end;
        return (trailing ? raw.End : raw.Start, trailing);
    }

    internal (int Offset, bool EndAffinity)? MoveCursor(int raw, bool endAffinity, bool forward, bool deleting, bool byWord)
    {
        var backspace = deleting && !forward;
        var range = map.FromSource(raw);
        var current = endAffinity ? range.End : range.Start;
        if (byWord)
        {
            var words = new WordBreakEnumerator(owner.PresentedText);
            while (words.MoveNext(out var word))
            {
                var end = word.Offset + word.Length;
                if (forward && current >= word.Offset && current < end) return Snap(end, true);
                if (!forward && current > word.Offset && current <= end) return Snap(word.Offset, false);
            }
            return null;
        }
        // Core's paragraph can expose a pointer stop between differently shaped parts of one
        // grapheme. Arrows and forward deletion still move by the displayed text's graphemes.
        // Backspace uses the native backward deletion boundary.
        if (!backspace && styledClusters is not null)
        {
            foreach (var cluster in styledClusters)
            {
                if (cluster.Start > current) break;
                if (forward && current < cluster.End)
                {
                    var boundary = Snap(cluster.End, true);
                    // Deleting an inserted mark removes no source characters. Core restores the
                    // start affinity after deletion, even when the text itself was unchanged.
                    return deleting && boundary.Offset == raw ? (raw, false) : boundary;
                }
                if (!forward && current > cluster.Start && current <= cluster.End) return Snap(cluster.Start, false);
            }
        }
        if (range.Start != range.End && forward != endAffinity) return (raw, forward);
        var hit = new CharacterHit(current);
        var next = Index(forward ? line.GetNextCaretCharacterHit(hit)
            : backspace ? line.GetBackspaceCaretCharacterHit(hit) : line.GetPreviousCaretCharacterHit(hit));
        if (next == current) return null;
        return Snap(next, forward);
    }

    public override CharacterHit GetCharacterHitFromDistance(double distance)
    {
        var (offset, end) = Snap(Index(line.GetCharacterHitFromDistance(distance)), true, distance);
        if (owner.TrackingOutputPointer) owner.SetPointerAffinity(end);
        return new(offset);
    }

    public override double GetDistanceFromCharacterHit(CharacterHit characterHit)
        => line.GetDistanceFromCharacterHit(new(Display(Index(characterHit))));

    private CharacterHit Adjacent(CharacterHit hit, bool forward, bool backspace = false)
    {
        var raw = Index(hit);
        var range = map.FromSource(raw);
        // Walking the source editor skips inserted-only glyphs. Directional keys also
        // track the two visual edges of an insertion in MoveCursor.
        var edge = new CharacterHit(forward ? range.End : range.Start);
        var next = forward ? line.GetNextCaretCharacterHit(edge)
            : backspace ? line.GetBackspaceCaretCharacterHit(edge) : line.GetPreviousCaretCharacterHit(edge);
        var offset = Snap(Index(next), forward).Offset;
        return new(offset);
    }

    public override CharacterHit GetNextCaretCharacterHit(CharacterHit hit) => Adjacent(hit, true);
    public override CharacterHit GetPreviousCaretCharacterHit(CharacterHit hit) => Adjacent(hit, false);
    public override CharacterHit GetBackspaceCaretCharacterHit(CharacterHit hit) => Adjacent(hit, false, true);

    public override IReadOnlyList<TextBounds> GetTextBounds(int start, int length)
    {
        var from = Display(start);
        var to = Display(start + length);
        var bounds = line.GetTextBounds(from, to - from);
        // HitTestTextRange advances to the next line using the lengths in these bounds.
        foreach (var segment in bounds)
            for (var i = 0; i < segment.TextRunBounds.Count; i++)
            {
                var run = segment.TextRunBounds[i];
                var rawStart = Raw(run.TextSourceCharacterIndex);
                var rawEnd = Raw(run.TextSourceCharacterIndex + run.Length);
                segment.TextRunBounds[i] = RunBounds(run.Rectangle, rawStart, rawEnd - rawStart, run.TextRun);
            }
        return bounds;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern TextRunBounds RunBounds(Rect bounds, int firstCharacterIndex, int length, TextRun textRun);

    // A synthetic line break or a wrapped insertion may put the same source offset on
    // two different lines. Assign it to the line containing its active visual edge.
    private int Boundary(int visual)
    {
        var raw = Raw(visual);
        return Display(raw) < visual && map.FromSource(raw).End >= visual ? raw + 1 : raw;
    }

    public override int FirstTextSourceIndex => Boundary(line.FirstTextSourceIndex);
    public override int Length => Math.Max(0, (line.FirstTextSourceIndex + line.Length >= displayLength
        ? sourceLength : Boundary(line.FirstTextSourceIndex + line.Length)) - FirstTextSourceIndex);
    public override int NewLineLength => Raw(line.FirstTextSourceIndex + line.Length)
        - Raw(line.FirstTextSourceIndex + line.Length - line.NewLineLength);
    public override int TrailingWhitespaceLength => Raw(line.FirstTextSourceIndex + line.Length)
        - Raw(line.FirstTextSourceIndex + line.Length - line.TrailingWhitespaceLength);
    public override IReadOnlyList<TextRun> TextRuns => line.TextRuns;
    public override TextLineBreak? TextLineBreak => line.TextLineBreak;
    public override double Baseline => line.Baseline;
    public override double Extent => line.Extent;
    public override bool HasCollapsed => line.HasCollapsed;
    public override bool HasOverflowed => line.HasOverflowed;
    public override double Height => line.Height;
    public override double OverhangAfter => line.OverhangAfter;
    public override double OverhangLeading => line.OverhangLeading;
    public override double OverhangTrailing => line.OverhangTrailing;
    public override double Start => line.Start;
    public override double Width => line.Width;
    public override double WidthIncludingTrailingWhitespace => line.WidthIncludingTrailingWhitespace;
    public override void Draw(DrawingContext context, Point origin)
    {
        if (_paints is { } paints) OutputGlyphPaint.Draw(line, paints, context, origin);
        else line.Draw(context, origin);
    }

    public override void Justify(JustificationProperties properties)
    {
        line.Justify(properties);
        OutputGlyphPaint.Release(_paints);
        _paints = paint?.Prepare(line);
    }
    public override TextLine Collapse(params TextCollapsingProperties?[] properties)
    {
        var collapsed = line.Collapse(properties);
        return ReferenceEquals(collapsed, line) ? this
            : new OutputTextLine(collapsed, map, owner, sourceLength, displayLength, styledClusters, paint);
    }
    public override void Dispose()
    {
        OutputGlyphPaint.Release(_paints);
        _paints = null;
        line.Dispose();
    }
}
