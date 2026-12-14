using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Parity;

public sealed record MaterialTextLineConfig(string Text, int MinLines, double? LineHeight = null,
    double? HeightLimit = null, bool Rtl = false, float? TopRatio = null, string Trim = "Both",
    float FontSize = 16, float LetterSpacing = 0, double? Width = 160);

[ParitySuite("material-text-lines")]
public sealed class MaterialTextLineCases
{
    public static IEnumerable<CaseData<MaterialTextLineConfig>> Configurations()
    {
        foreach (var (key, gap) in new[] { ("zero", 0f), ("small", .4f), ("large", 1f) })
            yield return new($"mixed.{key}", "Fallback and primary faces with physical letter spacing",
                new("日期：YYYY/MM/DD\nYYYY/MM/DD\n日期要求", 4, 16, TopRatio: .5f, Trim: "None",
                    FontSize: 12, LetterSpacing: gap));
        yield return new("mixed.single", "A single line with a fallback prefix and primary suffix",
            new("日期不符合格式要求：YYYY/MM/DD", 2, 16, TopRatio: .5f, Trim: "None",
                FontSize: 12, LetterSpacing: .4f, Width: 220));
        foreach (var (key, text, gap) in new[] {
            ("mixed", "日期不符合格式要求：YYYY/MM/DD", .4f), ("latin", "YYYY/MM/DD", .4f),
            ("fallback", "日期", .5f), ("negative", "日期", -.5f), ("fractional", "日期", .4f),
            ("break", "YYYY/MM/DD\nY", .5f), ("break-negative", "YYYY/MM/DD\nY", -.5f),
            ("trailing", "YYYY/MM/DD  \nY", .5f), ("crlf", "YYYY/MM/DD\r\nY", .5f),
            ("cursive", "سلام", .5f), ("cursive-space", "سلام علیکم", .5f),
            ("cursive-digits", "سلام 12", .5f), ("cursive-symbol", "X Yسلام!", .5f) })
            yield return new($"natural.{key}", "Letter spacing at the natural paragraph width",
                new(text, 2, 16, TopRatio: .5f, Trim: "None", FontSize: 12, LetterSpacing: gap, Width: null));
        yield return new("style.top", "All extra space below the line", new("H\nH", 3, 24, TopRatio: 0, Trim: "None"));
        yield return new("style.first", "Trim only the first ascent", new("H\nH", 3, 24, TopRatio: .25f, Trim: "FirstLineTop"));
        yield return new("style.last", "Trim only the last descent", new("H\nH", 3, 24, TopRatio: .25f, Trim: "LastLineBottom"));
        yield return new("style.both", "Distribute leading equally, trim both edges", new("H\nH", 3, 24, TopRatio: .5f));
        yield return new("style.bottom", "All extra space above the line", new("H\nH", 3, 24, TopRatio: 1, Trim: "None"));
        yield return new("style.empty", "Empty paragraph uses the reference face", new("", 2, 32, TopRatio: .75f, Trim: "None"));
        yield return new("style.small", "Line height equal to font size", new("H\nH", 2, 16, TopRatio: .5f, Trim: "None"));
        yield return new("style.proportional", "Keep both edges with proportional spacing", new("H\nH", 2, 24, TopRatio: -1, Trim: "None"));
        yield return new("empty", "Empty text reserves two lines", new("", 2));
        yield return new("natural", "Measured font line spacing", new("Caption", 3));
        yield return new("explicit", "Explicit line height", new("Caption", 3, 24));
        yield return new("overflow", "Content exceeds the minimum", new("One\nTwo\nThree\nFour", 2, 24));
        yield return new("limited", "Parent limits reserved height", new("A", 4, 24, 39));
        yield return new("rtl", "RTL text and a fractional line height", new("שלום", 3, 23.375, Rtl: true));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<MaterialTextLineConfig>();
        await using var host = new AvaloniaHost(writer, 240, 160);
        var block = new MaterialTextBlock
        {
            Text = c.Text, Width = c.Width ?? double.NaN, MinLines = c.MinLines, MaxHeight = c.HeightLimit ?? double.PositiveInfinity,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), FontSize = c.FontSize, LetterSpacing = c.LetterSpacing,
            LineHeight = c.LineHeight ?? double.NaN, VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = c.Width is null ? HorizontalAlignment.Left : HorizontalAlignment.Stretch,
            TextWrapping = TextWrapping.Wrap, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Foreground = Brushes.Black, Background = Brushes.LightGray
        };
        Measurement[] metrics = [];
        if (c.TopRatio is { } ratio)
        {
            MaterialText.SetLineHeightStyle(block, new() { TopRatio = ratio, Trim = Enum.Parse<LineHeightTrim>(c.Trim) });
            block.TextLayoutChanged += (_, e) => metrics = [
                Measurement.Numeric("first", e.FirstBaseline, "dip", definition: "text.first-baseline"),
                Measurement.Numeric("last", e.LastBaseline, "dip", definition: "text.last-baseline"),
                Measurement.Numeric("top", e.GetLineBounds(0).Top, "dip"),
                Measurement.Numeric("bottom", e.GetLineBounds(e.LineCount - 1).Bottom, "dip"),
                .. c.Width is null ? new[] {
                    Measurement.Numeric("lineLeft", e.GetLineBounds(0).Left, "dip"),
                    Measurement.Numeric("glyphLeft", e.GetBoundingBox(0).Left, "dip"),
                    Measurement.Numeric("paragraphWidth", e.Size.Width, "dip")
                } : Array.Empty<Measurement>()
            ];
        }
        host.Mount(new Grid { Background = Brushes.White, Children = { block } });
        host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null,
            [Measurement.Numeric("height", block.Bounds.Height, "dip", definition: "text.height"),
             Measurement.Numeric("lines", block.TextLayout.TextLines.Count, "count", definition: "text.lineCount"), .. metrics])]));
        Sample("initial");
        host.AdvanceTo(16000);
        block.MinLines = 1;
        writer.Record(16000, "mutation", "minimum one line");
        host.Draw(); host.Frame(16000); Sample("one-line-minimum");
    }
}
