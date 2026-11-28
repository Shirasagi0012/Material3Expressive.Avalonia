using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record TextAutoSizeConfig(string Text, int MaxLines = 1, bool Ellipsis = false, bool Rich = false, double Step = 2);

[ParitySuite("text-auto-size")]
public sealed class TextAutoSizeCases
{
    public static IEnumerable<CaseData<TextAutoSizeConfig>> Configurations()
    {
        yield return new("single", "Fit one unwrapped line", new("Material caption"));
        yield return new("wrap", "Fit two wrapped lines", new("Material expressive caption", 2));
        yield return new("ellipsis", "Last-line ellipsis and fractional step", new("Material expressive caption", 2, true, Step: 1.25));
        yield return new("rich", "Fixed-size span within adaptive text", new("Fixed size, fitting caption", 2, Rich: true));
        yield return new("minimum", "Minimum when even the smallest text overflows", new("One long caption with far more letters than the available size"));
    }

    [ParityScenario("fit", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TextAutoSizeConfig>();
        await using var host = new AvaloniaHost(writer, 260, 130);
        var block = new MaterialTextBlock { Width = 160, Height = 50, VerticalAlignment = VerticalAlignment.Top,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), FontSize = 16, LetterSpacing = 0,
            Foreground = Brushes.Black, Background = Brushes.LightGray, MaxLines = c.MaxLines,
            TextWrapping = c.MaxLines == 1 ? TextWrapping.NoWrap : TextWrapping.Wrap,
            TextTrimming = c.Ellipsis ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            AutoSize = new() { MinFontSize = 10, MaxFontSize = 34, StepSize = c.Step } };
        if (c.Rich) { block.Inlines!.Add(new Run("Fixed") { FontSize = 18 }); block.Inlines.Add(new Run(c.Text[5..])); }
        else block.Text = c.Text;
        host.Mount(new Grid { Children = { block }, Background = Brushes.White }); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null, [
            Measurement.Numeric("font", block.FontSize, "dip", definition: "text-auto-size.base-font"),
            Measurement.Numeric("lines", block.TextLayout.TextLines.Count, "count", definition: "text.lineCount"),
            Measurement.Flag("ellipsized", block.TextLayout.TextLines[^1].HasCollapsed, definition: "text.last-line-ellipsized")])]));
        Sample("initial");
        host.AdvanceTo(16000); block.Width = 92; writer.Record(16000, "mutation", "narrow"); host.Frame(16000); Sample("narrow");
        host.AdvanceTo(32000); block.Width = 220; writer.Record(32000, "mutation", "wide"); host.Frame(32000); Sample("wide");
    }
}
