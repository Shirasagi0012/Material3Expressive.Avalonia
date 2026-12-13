using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record StyledOutputConfig(string Kind, string? Cluster = null);

public sealed partial class StateTextFieldCases
{
    public static IEnumerable<CaseData<StyledOutputConfig>> StyledOutputs()
    {
        foreach (var kind in new[] { "filled", "outlined", "search" })
        {
            yield return new("styled-output." + kind, "Styled booking code, directed selection, overlapping styles and Unicode", new(kind));
            if (kind == "outlined") continue;
            foreach (var cluster in new[] { "high", "low", "marks" })
                yield return new($"cluster-edit.{kind}.{cluster}", "Click and delete across a styled Unicode cluster", new(kind, cluster));
        }
    }

    [ParityScenario("styled-output", Data = nameof(StyledOutputs))]
    public async Task StyledOutput(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<StyledOutputConfig>();
        await using var host = new AvaloniaHost(writer, 360, 144);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse("#E6E0E9");
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        var state = new TextFieldState("ABC123");
        StateTextField editor = c.Kind == "search"
            ? new SearchBarInputField { State = new SearchBarState() }
            : new StateTextField { Theme = (ControlTheme)host.Window.FindResource(
                c.Kind == "outlined" ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")! };
        editor.EditingState = state;
        editor.LineLimits = TextFieldLineLimits.SingleLine;
        editor.Width = 280;
        editor.HorizontalAlignment = HorizontalAlignment.Center;
        editor.VerticalAlignment = VerticalAlignment.Center;
        editor.FontFamily = new FontFamily("fonts:Roboto#Roboto");
        editor.FontSize = 16;
        editor.FontWeight = FontWeight.Normal;
        editor.Foreground = Brushes.Black;
        editor.LineHeight = 24;
        editor.LetterSpacing = .5;
        editor.CaretBrush = Brushes.Transparent;
        var red = Color.Parse("#B52438");
        var blue = Color.Parse("#12638B");
        host.Mount(new Grid { Background = Brushes.White, Children = { editor } });

        void Sample(string id, long time, string? clipboard = null)
        {
            host.Frame(time);
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            // Without a formatter the presenter uses Avalonia's native text layout directly.
            var display = editor.OutputTransformation is null ? presenter.Text! : presenter.DisplayedText;
            var line = presenter.TextLayout.TextLines.Single();
            var styles = new List<string>();
            foreach (var run in line.TextRuns)
            {
                var remaining = display.Length - styles.Count;
                if (remaining == 0) break;
                var props = run.Properties!;
                var color = ((ISolidColorBrush)props.ForegroundBrush!).Color;
                styles.AddRange(Enumerable.Repeat($"{(int)props.Typeface.Weight}@{color.ToUInt32():x8}", Math.Min(remaining, run.Length)));
            }
            List<Measurement> fields = [
                Measurement.Text("raw", state.Text, "text", "editor.text"),
                Measurement.Text("display", display, "text", "editor.display"),
                Measurement.Numeric("rawStart", state.Selection.Start, "utf16"),
                Measurement.Numeric("rawEnd", state.Selection.End, "utf16"),
                Measurement.Numeric("displayStart", editor.PresentedSelection.Start, "utf16"),
                Measurement.Numeric("displayEnd", editor.PresentedSelection.End, "utf16"),
                Measurement.Text("stylePerUtf16", string.Join("|", styles), "text", "text.resolved-weight-argb"),
                Measurement.Numeric("lineWidth", line.WidthIncludingTrailingWhitespace, "dip", definition: "text.advance-width"),
                Measurement.Numeric("baseline", line.Baseline, "dip", definition: "text.first-baseline")
            ];
            // Preserve isolated surrogate values even when a JSON encoder replaces them.
            if (c.Cluster is not null)
                fields.Add(Measurement.Text("codeUnits", string.Join(" ", state.Text.Select(ch => $"{(int)ch:x4}")), "text", "editor.utf16-units"));
            if (clipboard is not null) fields.Add(Measurement.Text("clipboard", clipboard, "text", "clipboard.plain-text"));
            writer.Submit(host.Snapshot(id, id, [new ProbePoint("field", "editor", null, fields.ToArray())]));
        }

        if (c.Cluster is not null)
        {
            var original = c.Cluster == "marks" ? "Ae\u0301\u0308B" : "A😀B";
            state.SetTextAndPlaceCursorAtEnd(original);
            editor.OutputTransformation = b =>
            {
                if (b.ToString() != original) return;
                if (c.Cluster == "marks")
                {
                    b.AddStyle(new() { Foreground = red }, 2, 3);
                    b.AddStyle(new() { Foreground = blue }, 3, 4);
                }
                else
                {
                    var start = c.Cluster == "high" ? 1 : 2;
                    b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = red }, start, start + 1);
                }
            };
            Sample("styled", 0);
            foreach (var (time, x) in new[] { (16000L, 71), (640000L, 79) })
            {
                host.AdvanceTo(time);
                state.SetTextAndPlaceCursorAtEnd(original);
                host.Draw();
                var point = new Point(x, 72);
                host.Input("move", point);
                host.Input("down", point);
                host.Input("up", point);
                Sample($"click-{x}", time);
                host.AdvanceTo(time + 16000);
                host.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                host.Window.KeyRelease(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                Sample($"delete-{x}", time + 16000);
            }
            return;
        }

        void Booking(TextFieldBuffer buffer)
        {
            if (buffer.Length <= 3) return;
            buffer.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = red }, 3, buffer.Length);
            buffer.Insert(3, "-");
        }
        Sample("plain-code", 0);
        host.AdvanceTo(16000);
        editor.OutputTransformation = Booking;
        Sample("styled-code", 16000);
        host.AdvanceTo(32000);
        editor.Focus();
        state.Edit(b => b.Selection = new(6, 0));
        Sample("reverse-selection", 32000);
        host.AdvanceTo(48000);
        host.Window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
        host.Window.KeyRelease(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
        host.Draw();
        Sample("copy", 48000, await host.Window.Clipboard!.TryGetTextAsync() ?? throw new InvalidOperationException("Copy produced no text."));
        host.AdvanceTo(64000);
        host.Window.KeyTextInput("X");
        Sample("typed-replacement", 64000);
        host.AdvanceTo(80000);
        editor.OutputTransformation = null;
        state.SetTextAndPlaceCursorAtEnd("WiWiWi");
        Sample("plain-letters", 80000);
        host.AdvanceTo(96000);
        editor.OutputTransformation = b =>
        {
            b.AddStyle(new() { FontWeight = FontWeight.Bold }, 0, 4);
            b.AddStyle(new() { Foreground = red }, 2, 6);
            b.AddStyle(new() { Foreground = blue }, 3, 5);
            b.AddStyle(new() { FontWeight = FontWeight.Medium }, 4, 6);
        };
        Sample("overlap", 96000);
        host.AdvanceTo(112000);
        editor.OutputTransformation = Booking;
        state.SetTextAndPlaceCursorAtEnd("A😀BCD");
        Sample("utf16", 112000);
    }
}
