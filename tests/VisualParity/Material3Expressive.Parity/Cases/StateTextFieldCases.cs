using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record StateTextConfig(bool Outlined, bool Filter = false, bool Changes = false, bool Ime = false);

[ParitySuite("state-text-field")]
public sealed class StateTextFieldCases
{
    public static IEnumerable<CaseData<StateTextConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
        {
            var style = outlined ? "outlined" : "filled";
            yield return new(style, "Atomic edits, directed selection and a native typed replacement", new(outlined));
            yield return new(style + ".ime", "Accepted and rejected selection changes through the platform input method", new(outlined, Ime: true));
            yield return new(style + ".changes", "Original and current ranges through disjoint, adjacent and reverted edits", new(outlined, Changes: true));
            yield return new(style + ".filter", "Chained text rejection, replacement and programmatic bypass", new(outlined, true));
        }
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
        var editor = new StateTextField { LineLimits = TextFieldLineLimits.SingleLine, EditingState = state, Width = 280, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Theme = (ControlTheme)host.Window.FindResource(c.Outlined ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")! };
        if (c.Filter) editor.InputTransformation = TextFieldInputTransformation.MaxLength(4)
            .Then(TextFieldInputTransformation.ByValue((old, next) => next.Contains('!') ? old : next.ToUpperInvariant()));
        string ranges = "";
        void Record(TextFieldBuffer b) => ranges = string.Join("|", b.Changes.Select(x =>
            $"{x.OriginalRange.Start},{x.OriginalRange.End}>{x.Range.Start},{x.Range.End}"));
        if (c.Changes) editor.InputTransformation = new(Record);
        var proposals = 0;
        if (c.Ime) editor.InputTransformation = new(buffer =>
        {
            proposals++;
            if (buffer.Selection == new TextSelection(0, buffer.Length)) buffer.RevertAllChanges();
        });
        host.Mount(new Grid { Background = Brushes.White, Children = { editor } });
        for (var frame = 0; frame <= 32; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            if (c.Ime)
            {
                if (frame == 2) editor.Focus();
                if (frame is 4 or 6 or 8)
                {
                    var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
                    editor.RaiseEvent(request);
                    var client = request.Client ?? throw new InvalidOperationException("Missing input method client.");
                    if (frame == 6) client.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
                    else client.Selection = frame == 4 ? new(1, 3) : new(3, 1);
                }
            }
            else if (c.Changes)
            {
                switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: state.SetTextAndPlaceCursorAtEnd("abcdefghij"); break;
                    case 6: state.Edit(b => { b.Replace(1, 3, "X"); b.Delete(6, 8); Record(b); }); break;
                    case 8: state.Edit(b => { b.Insert(0, "!"); b.Insert(b.Length, "?"); b.Replace(2, b.Length - 1, "xy"); Record(b); }); break;
                    case 10: state.Edit(b => { b.Delete(0, b.Length); b.RevertAllChanges(); Record(b); }); break;
                    case 12: state.SetTextAndSelectAll("aaaa"); state.Edit(b => b.Selection = new(1, 2)); break;
                    case 16: host.Window.KeyTextInput("a"); break;
                    case 20: host.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                        host.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null); break;
                }
            }
            else if (c.Filter)
            {
                switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: state.SetTextAndSelectAll("abcde"); break;
                    case 6: case 12: case 16: host.Window.KeyTextInput("k"); break;
                    case 8: case 20: host.Window.KeyTextInput("!"); break;
                    case 10: host.Window.KeyTextInput("3"); break;
                    case 18: host.Window.KeyTextInput("f"); break;
                    case 22: state.SetTextAndSelectAll("raw-over-limit"); break;
                    case 24: host.Window.KeyTextInput("z"); break;
                    case 26: editor.InputTransformation = null; break;
                    case 28: host.Window.KeyTextInput("!"); break;
                }
            }
            else switch (frame)
            {
                case 2: editor.Focus(); break;
                case 4: state.Edit(b => { b.Insert(0, "["); b.Append("]"); b.Selection = new(5, 2); }); break;
                case 6: host.Window.KeyTextInput("Q"); break;
                case 8: state.SetTextAndSelectAll("two"); break;
                case 10: state.Edit(b => { b.Delete(0, 2); b.RevertAllChanges(); }); break;
                case 12: state.ClearText(); break;
                case 16: editor.EditingState = state = new("a😀b", new(3, 1)); break;
                case 20: state.Edit(b => b.Replace(1, 3, "ok")); break;
            }
            host.Frame(time);
            if (frame is not (0 or 2 or 4 or 6 or 8 or 10 or 12 or 16 or 20 or 32) &&
                !(c.Filter && frame is 18 or 22 or 24 or 28)) continue;
            List<Measurement> fields = [Measurement.Text("text", state.Text, "text", "editor.text"),
                Measurement.Numeric("start", state.Selection.Start, "utf16"), Measurement.Numeric("end", state.Selection.End, "utf16"),
                Measurement.Flag("focus", editor.IsFocused)];
            if (c.Changes) fields.Add(Measurement.Text("ranges", ranges, "text", "editor.changes"));
            if (c.Ime) fields.Add(Measurement.Numeric("proposals", proposals, "count"));
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("field", "editor", null, fields.ToArray())]));
        }
    }
}
