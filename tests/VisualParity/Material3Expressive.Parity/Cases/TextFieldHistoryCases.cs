using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record TextHistoryConfig(bool Outlined, bool Restore = false);

[ParitySuite("text-field-history")]
public sealed class TextFieldHistoryCases
{
    public static IEnumerable<CaseData<TextHistoryConfig>> Configurations()
    {
        yield return new("filled", "Typing groups, compound edits, redo invalidation and shared selection", new(false));
        yield return new("filled.restore", "Saved pending edit, redo stack and branched history", new(false, true));
        yield return new("outlined.restore", "Saved pending edit, redo stack and branched history", new(true, true));
        yield return new("outlined", "Typing groups, compound edits, redo invalidation and shared selection", new(true));
    }

    [ParityScenario("history", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TextHistoryConfig>();
        await using var host = new AvaloniaHost(writer, 360, 144);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse("#E6E0E9");
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        var state = new TextFieldState("P");
        var history = state.UndoState;
        var field = new StateTextField { LineLimits = TextFieldLineLimits.SingleLine, EditingState = state, Width = 280, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Theme = (ControlTheme)host.Window.FindResource(
                c.Outlined ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")! };
        host.Mount(new Grid { Background = Brushes.White, Children = { field } });
        void Recreate()
        {
            var json = System.Text.Json.JsonSerializer.Serialize(state.Save());
            field.EditingState = state = TextFieldState.Restore(System.Text.Json.JsonSerializer.Deserialize<TextFieldStateSnapshot>(json)!);
            history = state.UndoState;
        }
        for (var frame = 0; frame <= 34; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            if (c.Restore)
            {
                switch (frame)
                {
                    case 2: field.Focus(); break;
                    case 4: case 6: case 10: case 20: host.Window.KeyTextInput("a"); break;
                    case 8: case 18: case 24: case 32: Recreate(); break;
                    case 12: case 22: case 28: case 34: history.Undo(); break;
                    case 14: case 26: history.Redo(); break;
                    case 16: state.Edit(b => { b.Append("!"); b.PlaceCursorAtEnd(); }); break;
                    case 30: state.SetTextAndSelectAll("branch"); break;
                }
            }
            else switch (frame)
            {
                case 2: field.Focus(); break;
                case 4: host.Window.KeyTextInput("a"); break;
                case 6: host.Window.KeyTextInput("b"); break;
                case 8: history.Undo(); break;
                case 10: history.Redo(); break;
                case 12: state.Edit(b => { b.Insert(0, "["); b.Append("]"); b.Selection = new(4, 1); }); break;
                case 14: host.Window.KeyTextInput("x"); break;
                case 16: case 18: history.Undo(); break;
                case 20: history.Redo(); break;
                case 22: state.SetTextAndPlaceCursorAtEnd("aaa"); break;
                case 24: case 26:
                    host.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                    host.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null); break;
                case 28: history.Undo(); break;
                case 30: history.ClearHistory(); break;
                case 32: history.Redo(); break;
            }
            host.Frame(time);
            if (frame % 2 != 0) continue;
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("history", "editor", null, [
                Measurement.Text("text", state.Text, "text", "editor.text"),
                Measurement.Numeric("start", state.Selection.Start, "utf16"), Measurement.Numeric("end", state.Selection.End, "utf16"),
                Measurement.Flag("can-undo", history.CanUndo), Measurement.Flag("can-redo", history.CanRedo)
            ])]));
        }
    }
}
