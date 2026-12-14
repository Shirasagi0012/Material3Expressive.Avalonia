// AnnotatedString.normalizedParagraphStyles and MultiParagraphIntrinsics,
// at the pinned Compose baseline. Apache-2.0.
using System.Runtime.CompilerServices;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

internal sealed class TextFieldParagraphLayout
{
    private sealed record Part(int Start, int End, TextFieldParagraphStyle Style)
    {
        internal int FirstLine, Count;
    }

    private readonly List<Part> _parts = [];

    internal TextFieldParagraphLayout(string text, IReadOnlyList<TextFieldParagraphRange> ranges)
    {
        // Keep the stored offsets and the underlying string intact. A partial
        // overlap can arise during typing even when both ranges started disjoint.
        // Split it at both edges rather than failing a later measure pass.
        var ordered = ranges.Select(r => r with { Start = Edge(r.Start), End = Edge(r.End) })
            .Where(r => r.Start < r.End).OrderBy(r => r.Start).ThenByDescending(r => r.End).ToArray();
        var boundaries = ordered.SelectMany(r => new[] { r.Start, r.End })
            .Append(0).Append(text.Length).Distinct().Order().ToArray();
        var next = 0;
        List<TextFieldParagraphRange> active = [];
        for (var i = 1; i < boundaries.Length; i++)
        {
            var start = boundaries[i - 1];
            active.RemoveAll(r => r.End <= start);
            while (next < ordered.Length && ordered[next].Start <= start) active.Add(ordered[next++]);
            var style = new TextFieldParagraphStyle();
            foreach (var range in active)
            {
                style = new()
                {
                    Alignment = range.Style.Alignment ?? style.Alignment,
                    Direction = range.Style.Direction ?? style.Direction,
                    LineHeightStyle = range.Style.LineHeightStyle ?? style.LineHeightStyle,
                    LineHeight = range.Style.LineHeight ?? style.LineHeight
                };
            }
            _parts.Add(new(start, boundaries[i], style));
        }

        int Edge(int position)
        {
            if (position >= text.Length) return text.Length;
            return position > 0 && char.IsSurrogatePair(text, position - 1) ? position + 1 : position;
        }
    }

    internal TextLayout Format(SecureTextPresenter presenter, StyledOutputTextSource source, TextRunProperties defaults,
        double width, double height, bool singleLine, TextRunCache? cache)
    {
        GenericTextParagraphProperties Properties(Part part) => new(
            part.Style.Direction ?? presenter.FlowDirection, part.Style.Alignment ?? presenter.TextAlignment,
            true, false, defaults, presenter.TextWrapping, part.Style.LineHeight ?? presenter.LineHeight, 0, presenter.LetterSpacing);

        // Build the first paragraph normally. Subsequent paragraphs must use
        // absolute source indices for TextBox navigation, shaping and selection.
        // Weight fallback can request a second formatting pass on the same ranges.
        foreach (var part in _parts) part.FirstLine = part.Count = 0;
        var first = _parts[0];
        source.Limit = first.End;
        var initial = Properties(first);
        var count = singleLine ? 1 : 0;
        if (cache is not null) GlyphSpacing.Prepare(cache, source, initial, maxLines: count);
        var layout = new TextLayout(source, initial, maxWidth: width, maxHeight: height, maxLines: count, textRunCache: cache);
        first.Count = layout.TextLines.Count;
        if (_parts.Count == 1 || singleLine || width <= 0 || height <= 0) return layout;

        var lines = new List<TextLine>(layout.TextLines);
        try
        {
            var formatter = TextFormatter.Current;
            var firstLine = false;
            foreach (var part in _parts.Skip(1))
            {
                part.FirstLine = lines.Count;
                source.Limit = part.End;
                var properties = Properties(part);
                var index = part.Start;
                if (cache is not null) GlyphSpacing.Prepare(cache, source, properties, index);
                TextLine? previous = null;
                while (index < part.End || previous is { NewLineLength: > 0 })
                {
                    var line = formatter.FormatLine(source, index, width, properties, previous?.TextLineBreak, cache);
                    if (line is null && previous is { NewLineLength: > 0 })
                        line = (TextLine)EmptyLine(null, index, width, properties);
                    if (line is null) break;
                    if (layout.Height + line.Height > height)
                    {
                        line.Dispose();
                        Lines(layout) = lines.ToArray();
                        return layout;
                    }
                    lines.Add(line);
                    part.Count++;
                    UpdateMetrics(layout, line, ref firstLine);
                    if (line.Length == 0) break;
                    if (properties.TextAlignment == TextAlignment.Justify && double.IsFinite(width) &&
                        line.NewLineLength == 0 && index + line.Length < part.End)
                        line.Justify((JustificationProperties)Justification(width));
                    index += line.Length;
                    previous = line;
                }
            }
            Lines(layout) = lines.ToArray();
            return layout;
        }
        catch
        {
            foreach (var line in lines) line.Dispose();
            throw;
        }
    }

    internal FlowDirection Direction(int index, FlowDirection fallback, ref int paragraph)
    {
        while (index >= _parts[paragraph].FirstLine + _parts[paragraph].Count) paragraph++;
        return _parts[paragraph].Style.Direction ?? fallback;
    }

    internal ParagraphLine[]? Measure(TextLayout layout, SecureTextPresenter presenter)
    {
        var lines = (TextLine[])layout.TextLines;
        var result = new ParagraphLine[lines.Length];
        var typeface = new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch);
        var scale = (float)LayoutHelper.GetLayoutScale(presenter);
        var top = 0d;
        var nativeTop = 0d;
        foreach (var part in _parts)
        {
            if (part.Count == 0) break;
            var boxes = ParagraphLine.Measure(new ArraySegment<TextLine>(lines, part.FirstLine, part.Count),
                typeface, presenter.FontSize, part.Style.LineHeight ?? presenter.LineHeight,
                part.Style.LineHeightStyle ?? presenter.LineStyle ?? LineHeightStyle.Material, scale, empty: false);
            if (boxes is null) return null;
            for (var i = 0; i < boxes.Length; i++)
            {
                var box = boxes[i];
                result[part.FirstLine + i] = box with { Top = top, NativeTop = nativeTop };
                top += box.Height;
                nativeTop += lines[part.FirstLine + i].Height;
            }
        }
        return result;
    }

    // Avalonia 12.1.5 exposes the line formatter but its sealed TextLayout
    // has no paragraph collection. Retain its empty-line and metric rules.
    private const string LineType = "Avalonia.Media.TextFormatting.TextLineImpl, Avalonia.Base";
    private const string FormatterType = "Avalonia.Media.TextFormatting.TextFormatterImpl, Avalonia.Base";

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType("Avalonia.Media.TextFormatting.InterWordJustification, Avalonia.Base")]
    private static extern object Justification(double width);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_textLines")]
    private static extern ref TextLine[] Lines(TextLayout layout);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "UpdateMetrics")]
    private static extern void UpdateMetrics(TextLayout layout, [UnsafeAccessorType(LineType)] object line, ref bool first);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "CreateEmptyTextLine")]
    [return: UnsafeAccessorType(LineType)]
    private static extern object EmptyLine([UnsafeAccessorType(FormatterType)] object? formatter, int start, double width,
        TextParagraphProperties properties);
}
