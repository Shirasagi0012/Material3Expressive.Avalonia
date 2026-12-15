using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Components;

// TextLayout.CollapseForTruncation normally reserves the symbol inside the
// last line's used width, even on a hard break. SkParagraph uses the paragraph
// constraint and the style at the remaining edge of a soft-wrapped line.
internal sealed class ParagraphEllipsis(double width) : TextTrimming
{
    public override TextCollapsingProperties CreateCollapsingProperties(TextCollapsingCreateInfo info) =>
        new Trailing(width, info);

    private sealed class Trailing(double width, TextCollapsingCreateInfo info) : TextCollapsingProperties
    {
        public override double Width => width;
        public override FlowDirection FlowDirection => info.FlowDirection;
        public override TextRun Symbol { get; } = new TextCharacters("…", info.TextRunProperties);

        public override TextRun[]? Collapse(TextLine line)
        {
            if (line.HasCollapsed || !line.HasOverflowed && line.TextLineBreak is not { IsSplit: true })
                return null;

            // A visual last run need not be the logical last run in a bidi line.
            var runs = line.GetTextBounds(line.FirstTextSourceIndex, line.Length)
                .SelectMany(b => b.TextRunBounds).OrderByDescending(r => r.TextSourceCharacterIndex);
            var before = line.WidthIncludingTrailingWhitespace;
            foreach (var bound in runs)
            {
                if (bound.TextRun is not ShapedTextRun run) continue;
                before -= run.Size.Width;
                var symbol = TextFormatter.CreateSymbol(new TextCharacters("…", run.Properties), FlowDirection);
                var available = Width - before - symbol.Size.Width;
                var start = bound.TextSourceCharacterIndex - line.FirstTextSourceIndex;
                var length = run.Length;
                if (available < run.Size.Width) run.TryMeasureCharacters(available, out length);
                if (length > 0 || start == 0 && available >= 0)
                    return CreateCollapsedRuns(line, start + length, symbol);
                symbol.Dispose();
            }
            return [];
        }
    }
}
