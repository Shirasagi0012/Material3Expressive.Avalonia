using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Components;

// TextPresenter.Render is sealed and snaps selection and cursor to whole DIPs.
// Bracket the layout's actual draw calls, preserving native shaping and hit tests.
internal class EditorTextLine(TextLine line) : TextLine
{
    protected TextLine Line { get; } = line;
    private SecureTextPresenter? _first, _last;

    internal static void Install(TextLayout layout, SecureTextPresenter presenter)
    {
        var lines = (TextLine[])layout.TextLines;
        if (lines.Length == 0) return;
        Wrap(ref lines[0])._first = presenter;
        Wrap(ref lines[^1])._last = presenter;

        static EditorTextLine Wrap(ref TextLine current)
        {
            if (current is EditorTextLine wrapped) return wrapped;
            var result = new EditorTextLine(current);
            current = result;
            return result;
        }
    }

    public sealed override void Draw(DrawingContext context, Point origin)
    {
        _first?.DrawHighlight(context, origin);
        DrawText(context, origin);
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
    public override double Baseline => Line.Baseline;
    public override double Extent => Line.Extent;
    public override bool HasCollapsed => Line.HasCollapsed;
    public override bool HasOverflowed => Line.HasOverflowed;
    public override double Height => Line.Height;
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
    public override IReadOnlyList<TextBounds> GetTextBounds(int start, int length) => Line.GetTextBounds(start, length);
    public override void Justify(JustificationProperties properties) => Line.Justify(properties);
    public override TextLine Collapse(params TextCollapsingProperties?[] properties) => Line.Collapse(properties);
    public override void Dispose() => Line.Dispose();
}
