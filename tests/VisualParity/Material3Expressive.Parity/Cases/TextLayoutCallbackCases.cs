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
        new[] { "wrap", "ellipsis", "min-lines", "auto-size" }.Select(kind =>
            new CaseData<TextLayoutCallbackConfig>(kind, "Final layout after edits and width changes", new(kind)));

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TextLayoutCallbackConfig>();
        await using var host = new AvaloniaHost(writer, 220, 110);
        var block = new MaterialTextBlock { Width = 160, Height = 80, FontSize = 16, LetterSpacing = 0,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), Foreground = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            MinLines = c.Kind == "min-lines" ? 3 : 1, MaxLines = c.Kind == "ellipsis" ? 1 : 4,
            TextWrapping = TextWrapping.Wrap, TextTrimming = c.Kind == "ellipsis" ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            Text = "Material layout" };
        if (c.Kind == "auto-size") block.AutoSize = new() { MinFontSize = 12, MaxFontSize = 24, StepSize = 2 };
        var calls = 0;
        MaterialTextLayoutEventArgs? last = null;
        block.TextLayoutChanged += (_, e) => { calls++; last = e; };
        host.Mount(new Grid { Background = Brushes.White, Children = { block } }); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null, [
            Measurement.Numeric("callbacks", calls, "count", definition: "text.layout-callback-count"),
            Measurement.Numeric("lines", last!.LineCount, "count", definition: "text.lineCount"),
            Measurement.Numeric("width", last.Size.Width, "dip", definition: "text.layout-width"),
            Measurement.Numeric("height", last.Size.Height, "dip", definition: "text.layout-height"),
            Measurement.Numeric("first", last.FirstBaseline, "dip", definition: "text.first-baseline"),
            Measurement.Numeric("last", last.LastBaseline, "dip", definition: "text.last-baseline"),
            Measurement.Flag("ellipsis", last.IsLastLineEllipsized, definition: "text.last-line-ellipsized")])]));
        Sample("initial");
        block.Width = 73; host.Frame(16000); Sample("narrow");
        block.Text = "One\nTwo"; host.Frame(32000); Sample("edit");
        host.Frame(48000); Sample("idle");
    }
}
