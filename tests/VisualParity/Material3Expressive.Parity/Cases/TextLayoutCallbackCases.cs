using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record TextLayoutCallbackConfig(string Kind);

[ParitySuite("text-layout-callback")]
public sealed class TextLayoutCallbackCases
{
    public static IEnumerable<CaseData<TextLayoutCallbackConfig>> Configurations() =>
        new[] { "wrap", "ellipsis", "min-lines", "auto-size", "geometry", "geometry-center", "geometry-rtl", "geometry-cluster",
            "geometry-bidi", "geometry-ligature", "geometry-height" }
            .Select(kind => new CaseData<TextLayoutCallbackConfig>(kind.StartsWith("geometry", StringComparison.Ordinal)
                ? $"dynamic.{kind}" : kind, "Final layout after edits and width changes", new(kind)));

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TextLayoutCallbackConfig>();
        await using var host = new AvaloniaHost(writer, 220, 110);
        var rtl = c.Kind == "geometry-rtl";
        var (initial, edited) = c.Kind switch
        {
            "geometry-rtl" => ("שלום עולם טוב", "יום\nטוב"),
            "geometry-cluster" => ("Ae\u0301\u0308B", "A😀B"),
            "geometry-bidi" => ("AאבCD", "ABאבC"),
            "geometry-ligature" => ("office", "affair"),
            _ => ("Material layout", "One\nTwo")
        };
        var block = new MaterialTextBlock { Width = 160, Height = 80, FontSize = 16, LetterSpacing = 0,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), Foreground = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            MinLines = c.Kind == "min-lines" ? 3 : 1, MaxLines = c.Kind == "ellipsis" ? 1 : 4,
            TextWrapping = TextWrapping.Wrap, TextTrimming = c.Kind == "ellipsis" ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            TextAlignment = c.Kind == "geometry-center" ? TextAlignment.Center : TextAlignment.Start,
            Text = initial };
        if (c.Kind == "auto-size") block.AutoSize = new() { MinFontSize = 12, MaxFontSize = 24, StepSize = 2 };
        if (c.Kind == "geometry-height") block.LineHeight = 24;
        var calls = 0;
        MaterialTextLayoutEventArgs? last = null;
        Measurement[] geometry = [];
        block.TextLayoutChanged += (_, e) =>
        {
            calls++; last = e;
            if (c.Kind.StartsWith("geometry", StringComparison.Ordinal)) geometry = ReadGeometry(e);
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { block } }); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null, [
            Measurement.Numeric("callbacks", calls, "count", definition: "text.layout-callback-count"),
            Measurement.Numeric("lines", last!.LineCount, "count", definition: "text.lineCount"),
            Measurement.Numeric("width", last.Size.Width, "dip", definition: "text.layout-width"),
            Measurement.Numeric("height", last.Size.Height, "dip", definition: "text.layout-height"),
            Measurement.Numeric("first", last.FirstBaseline, "dip", definition: "text.first-baseline"),
            Measurement.Numeric("last", last.LastBaseline, "dip", definition: "text.last-baseline"),
            Measurement.Flag("ellipsis", last.IsLastLineEllipsized, definition: "text.last-line-ellipsized"), .. geometry])]));
        Sample("initial");
        block.Width = 73; host.Frame(16000); Sample("narrow");
        block.Text = edited; host.Frame(32000); Sample("edit");
        host.Frame(48000); Sample("idle");
    }

    private static Measurement[] ReadGeometry(MaterialTextLayoutEventArgs layout)
    {
        var line = layout.LineCount - 1;
        var start = layout.GetLineStart(line);
        var offset = start + 1;
        var bounds = layout.GetLineBounds(line);
        var box = layout.GetBoundingBox(offset);
        var cursor = layout.GetCursorRect(offset);
        var range = layout.GetRangeBounds(start, offset + 1).Aggregate((a, b) => a.Union(b));
        var interior = layout.GetBoundingBox(offset + 1);
        var word = layout.GetWordBoundary(offset);
        var point = new Point(box.Left + box.Width * .25, box.Center.Y);
        static Measurement Dip(string key, double value) =>
            Measurement.Numeric(key, value, "dip", definition: $"text.geometry.{key}");
        static Measurement Index(string key, int value) =>
            Measurement.Numeric(key, value, "utf16", definition: $"text.geometry.{key}");
        return [
            Index("start", start), Index("firstEnd", layout.GetLineEnd(0)),
            Index("firstVisibleEnd", layout.GetLineEnd(0, visibleEnd: true)),
            Index("wordStart", word.Start), Index("wordEnd", word.End), Index("hit", layout.GetOffsetForPosition(point)),
            Dip("lineLeft", bounds.Left), Dip("lineRight", bounds.Right),
            Dip("lineTop", bounds.Top), Dip("lineBottom", bounds.Bottom),
            Dip("boxLeft", box.Left), Dip("boxRight", box.Right), Dip("boxTop", box.Top), Dip("boxBottom", box.Bottom),
            Dip("cursorX", cursor.Left), Dip("cursorTop", cursor.Top), Dip("cursorBottom", cursor.Bottom),
            Dip("rangeLeft", range.Left), Dip("rangeRight", range.Right),
            Dip("rangeTop", range.Top), Dip("rangeBottom", range.Bottom),
            Dip("nextLeft", interior.Left), Dip("nextRight", interior.Right),
            Dip("nextPrimary", layout.GetHorizontalPosition(offset + 1)),
            Dip("nextSecondary", layout.GetHorizontalPosition(offset + 1, usePrimaryDirection: false)),
            Dip("endX", layout.GetCursorRect(layout.TextLength).X),
            Measurement.Numeric("below", layout.GetLineForVerticalPosition(layout.Size.Height + 1), "index", definition: "text.geometry.below"),
            Measurement.Numeric("atStart", layout.GetLineForOffset(start), "index", definition: "text.geometry.atStart"),
            Measurement.Flag("nextRtl", layout.GetBidiRunDirection(offset + 1) == FlowDirection.RightToLeft,
                definition: "text.geometry.nextRtl")
        ];
    }
}
