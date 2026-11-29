using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record StateTextConfig(bool Outlined);

[ParitySuite("state-text-field")]
public sealed class StateTextFieldCases
{
    public static IEnumerable<CaseData<StateTextConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
            yield return new(outlined ? "outlined" : "filled", "Atomic edits, directed selection and a native typed replacement", new(outlined));
    }

    [ParityScenario("edit", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<StateTextConfig>();
        await using var host = new AvaloniaHost(writer, 360, 144);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse("#E6E0E9");
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        var state = new TextFieldState("draft", new(4, 1));
        var editor = new StateTextField { State = state, Width = 280, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Theme = (ControlTheme)host.Window.FindResource(c.Outlined ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")! };
        host.Mount(new Grid { Background = Brushes.White, Children = { editor } });
        for (var frame = 0; frame <= 32; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: editor.Focus(); break;
                case 4: state.Edit(b => { b.Insert(0, "["); b.Append("]"); b.Selection = new(5, 2); }); break;
                case 6: host.Window.KeyTextInput("Q"); break;
                case 8: state.SetTextAndSelectAll("two"); break;
                case 10: state.Edit(b => { b.Delete(0, 2); b.RevertAllChanges(); }); break;
                case 12: state.ClearText(); break;
                case 16: editor.State = state = new("a😀b", new(3, 1)); break;
                case 20: state.Edit(b => b.Replace(1, 3, "ok")); break;
            }
            host.Frame(time);
            if (frame is not (0 or 2 or 4 or 6 or 8 or 10 or 12 or 16 or 20 or 32)) continue;
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("field", "editor", null, [
                Measurement.Text("text", state.Text, "text", "editor.text"), Measurement.Numeric("start", state.Selection.Start, "utf16"),
                Measurement.Numeric("end", state.Selection.End, "utf16"), Measurement.Flag("focus", editor.IsFocused)
            ])]));
        }
    }
}
