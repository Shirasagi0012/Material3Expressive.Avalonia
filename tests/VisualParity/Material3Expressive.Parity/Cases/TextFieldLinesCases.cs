using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record FieldLinesConfig(bool Search);

[ParitySuite("text-field-lines")]
public sealed class TextFieldLinesCases
{
    public static IEnumerable<CaseData<FieldLinesConfig>> Configurations()
    {
        yield return new("filled", "Line bounds and single-line projection without changing the draft", new(false));
        yield return new("search", "Multi-line search editing and returning to single-line submit", new(true));
    }
    [ParityScenario("lines", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<FieldLinesConfig>();
        await using var host = new AvaloniaHost(writer, 400, 220);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse("#E6E0E9");
        var state = new TextFieldState("a\r\nb\nc");
        var submits = 0;
        StateTextField field;
        if (c.Search)
        {
            var search = new SearchBarInputField { State = new SearchBarState() };
            search.SearchRequested += (_, _) => submits++;
            field = search;
        }
        else field = new StateTextField { Theme = (ControlTheme)host.Window.FindResource("MaterialFilledTextFieldTheme")! };
        field.Width = 360;
        field.HorizontalAlignment = HorizontalAlignment.Center;
        field.VerticalAlignment = VerticalAlignment.Center;
        field.EditingState = state;
        host.Mount(new Grid { Background = Brushes.White, Children = { field } });
        for (var frame = 0; frame <= 18; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: field.Focus(); break;
                case 4: field.LineLimits = TextFieldLineLimits.MultiLine(2, 3); break;
                case 6: case 14:
                    host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); break;
                case 8: state.SetTextAndPlaceCursorAtEnd("1\n2\n3\n4\n5"); break;
                case 10: field.LineLimits = TextFieldLineLimits.SingleLine; break;
                case 12: state.SetTextAndPlaceCursorAtEnd("x\r\ny\n"); break;
                case 16: field.EditingState = state = new TextFieldState("r\ns", new(1, 1)); break;
            }
            host.Frame(time);
            if (frame % 2 != 0) continue;
            var fields = AvaloniaMeasurements.Geometry(field, host.Window).Where(x => x.Name == "box").ToList();
            fields.Add(Measurement.Text("raw", state.Text, "text", "editor.text"));
            fields.Add(Measurement.Numeric("caret", state.Selection.End, "utf16"));
            fields.Add(Measurement.Numeric("submits", submits, "count"));
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("field", "editor", null, fields.ToArray())]));
        }
    }
}
