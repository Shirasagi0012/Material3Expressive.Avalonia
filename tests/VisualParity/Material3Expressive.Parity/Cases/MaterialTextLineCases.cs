using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record MaterialTextLineConfig(string Text, int MinLines, double? LineHeight = null,
    double? HeightLimit = null, bool Rtl = false);

[ParitySuite("material-text-lines")]
public sealed class MaterialTextLineCases
{
    public static IEnumerable<CaseData<MaterialTextLineConfig>> Configurations()
    {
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
            Text = c.Text, Width = 160, MinLines = c.MinLines, MaxHeight = c.HeightLimit ?? double.PositiveInfinity,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), FontSize = 16, LetterSpacing = 0,
            LineHeight = c.LineHeight ?? double.NaN, VerticalAlignment = VerticalAlignment.Top,
            TextWrapping = TextWrapping.Wrap, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Foreground = Brushes.Black, Background = Brushes.LightGray
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { block } });
        host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null,
            [Measurement.Numeric("height", block.Bounds.Height, "dip", definition: "text.height"),
             Measurement.Numeric("lines", block.TextLayout.TextLines.Count, "count", definition: "text.lineCount")])]));
        Sample("initial");
        host.AdvanceTo(16000);
        block.MinLines = 1;
        writer.Record(16000, "mutation", "minimum one line");
        host.Draw(); host.Frame(16000); Sample("one-line-minimum");
    }
}
