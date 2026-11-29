using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record TextAutoSizeConfig(string Text, int MaxLines = 1, bool Ellipsis = false, bool Rich = false, double Step = 2, bool Custom = false, string? Relative = null);

[ParitySuite("text-auto-size")]
public sealed class TextAutoSizeCases
{
    public static IEnumerable<CaseData<TextAutoSizeConfig>> Configurations()
    {
        yield return new("em.bounds", "Relative bounds and absolute step", new("Fit", Relative: "bounds"));
        yield return new("em.step", "Absolute bounds and relative step", new("Material caption", Relative: "step"));
        yield return new("em.mixed", "Mixed reversed bounds retain the lower bound's unit", new("Fit", Relative: "mixed"));
        yield return new("em.custom", "Custom trial and returned em size", new("Material caption", Custom: true, Relative: "custom"));
        yield return new("custom.presets", "Caller selects among three title sizes", new("Material caption", Custom: true));
        yield return new("custom.rich", "Trial of a styled span at a narrower width", new("Fixed location and time", 2, Rich: true, Custom: true));
        yield return new("custom.ellipsis", "Policy inspects last-line ellipsis", new("Material caption", 1, true, Custom: true));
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
        TextAutoSizeLayoutResult trial = default;
        if (c.Relative == "custom")
            block.AutoSize = TextAutoSize.Custom(scope =>
            {
                trial = scope.PerformLayout(TextFontSize.Em(1.5));
                return scope.Resolve(TextFontSize.Em(.75));
            });
        else if (c.Relative is { } relative)
            block.AutoSize = relative switch {
                "bounds" => new() { MinFontSize = TextFontSize.Em(.5), MaxFontSize = TextFontSize.Em(1.25), StepSize = 1 },
                "step" => new() { MinFontSize = 9, MaxFontSize = 32, StepSize = TextFontSize.Em(.125) },
                "mixed" => new() { MinFontSize = TextFontSize.Em(1.5), MaxFontSize = 12, StepSize = 2 },
                _ => throw new ArgumentOutOfRangeException()
            };
        else if (c.Custom)
        {
            block.AutoSize = TextAutoSize.Custom(scope =>
            {
                var constraint = c.Rich ? scope.AvailableSize.WithWidth(scope.AvailableSize.Width * .75) : scope.AvailableSize;
                trial = scope.PerformLayout(constraint, 28);
                if (c.Ellipsis ? !trial.IsLastLineEllipsized : !trial.HasVisualOverflow) return 28;
                var medium = scope.PerformLayout(constraint, 18);
                return (c.Ellipsis ? medium.IsLastLineEllipsized : medium.HasVisualOverflow) ? 12 : 18;
            });
        }
        if (c.Rich) { block.Inlines!.Add(new Run("Fixed") { FontSize = 18 }); block.Inlines.Add(new Run(c.Text[5..])); }
        else block.Text = c.Text;
        host.Mount(new Grid { Children = { block }, Background = Brushes.White }); host.Frame(0);
        void Sample(string id)
        {
            var readings = new List<Measurement> {
                Measurement.Numeric("font", block.FontSize, "dip", definition: "text-auto-size.base-font"),
                Measurement.Numeric("lines", block.TextLayout.TextLines.Count, "count", definition: "text.lineCount"),
                Measurement.Flag("ellipsized", block.TextLayout.TextLines[^1].HasCollapsed, definition: "text.last-line-ellipsized") };
            if (c.Custom)
            {
                readings.Add(Measurement.Numeric("trial-lines", trial.LineCount, "count", definition: "text-auto-size.trial.lines"));
                readings.Add(Measurement.Flag("trial-overflow", trial.HasVisualOverflow, definition: "text-auto-size.trial.overflow"));
                readings.Add(Measurement.Flag("trial-ellipsized", trial.IsLastLineEllipsized, definition: "text-auto-size.trial.ellipsized"));
            }
            writer.Submit(host.Snapshot(id, id, [new ProbePoint("text", "text", null, readings.ToArray())]));
        }
        Sample("initial");
        host.AdvanceTo(16000); block.Width = 92; writer.Record(16000, "mutation", "narrow"); host.Frame(16000); Sample("narrow");
        host.AdvanceTo(32000); block.Width = 220; writer.Record(32000, "mutation", "wide"); host.Frame(32000); Sample("wide");
        if (c.Relative is not null)
        {
            host.AdvanceTo(48000); block.FontSize = 24; writer.Record(48000, "mutation", "style"); host.Frame(48000); Sample("style");
        }
    }
}
