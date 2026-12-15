using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record StateTextConfig(bool Outlined, bool Filter = false, bool Changes = false, bool Ime = false, bool Output = false, bool ReplaceOutput = false, bool Affixes = false, bool Trim = false, bool Roboto = false);

[ParitySuite("state-text-field")]
public sealed partial class StateTextFieldCases
{
    public static IEnumerable<CaseData<StateTextConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
        {
            var style = outlined ? "outlined" : "filled";
            yield return new(style, "Atomic edits, directed selection and a native typed replacement", new(outlined));
            yield return new(style + ".output", "Format a draft, navigate a separator, reverse a selection and replace it", new(outlined, Output: true));
            yield return new(style + ".output-replace", "Move and delete across hidden and replaced source ranges", new(outlined, Output: true, ReplaceOutput: true));
            yield return new(style + ".output-affixes", "Navigate a formatted amount with Home, End and Shift selection", new(outlined, Output: true, Affixes: true));
            yield return new(style + ".ime", "Accepted and rejected selection changes through the platform input method", new(outlined, Ime: true));
            yield return new(style + ".changes", "Original and current ranges through disjoint, adjacent and reverted edits", new(outlined, Changes: true));
            yield return new(style + ".filter", "Chained text rejection, replacement and programmatic bypass", new(outlined, true));
            yield return new(style + ".filter-trim", "Trim replacements, keep suffixes and handle existing overlong text", new(outlined, Trim: true));
            yield return new("dynamic." + style + ".filter.roboto", "Chained input filter with the same font", new(outlined, Filter: true, Roboto: true));
            yield return new("dynamic." + style + ".ime.roboto", "IME selection changes with the same font", new(outlined, Ime: true, Roboto: true));
        }
    }

    [ParityScenario("edit", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<StateTextConfig>();
        await using var host = new AvaloniaHost(writer, 360, 144);
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.Outline);
        var state = new TextFieldState("draft", new(4, 1));
        var editor = new StateTextField { LineLimits = TextFieldLineLimits.SingleLine, EditingState = state, Width = 280, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Theme = (ControlTheme)host.Window.FindResource(c.Outlined ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")! };
        if (c.Roboto) editor.FontFamily = new FontFamily("fonts:Roboto#Roboto");
        if (c.Trim) editor.InputTransformation = TextFieldInputTransformation.MaxLengthTrim(4);
        if (c.Filter) editor.InputTransformation = TextFieldInputTransformation.MaxLengthReject(4)
            .Then(TextFieldInputTransformation.ByValue((old, next) => next.Contains('!') ? old : next.ToUpperInvariant()));
        string ranges = "";
        void Record(TextFieldBuffer b) => ranges = string.Join("|", b.Changes.Select(x =>
            $"{x.OriginalRange.Start},{x.OriginalRange.End}>{x.Range.Start},{x.Range.End}"));
        if (c.Changes) editor.InputTransformation = new(Record);
        if (c.Output) editor.OutputTransformation = b => { if (b.Length > 3) b.Insert(3, " -- "); b.SelectAll(); };
        if (c.Affixes) editor.OutputTransformation = b => { b.Insert(0, "$"); b.Append(" USD"); };
        if (c.ReplaceOutput) editor.OutputTransformation = b =>
        {
            if (b.Length >= 7) { b.Delete(1, 3); b.Replace(2, 4, "XYZ"); }
        };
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
            if (c.Output)
            {
                if (c.Affixes) switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: state.SetTextAndPlaceCursorAtEnd("123"); state.Edit(b => b.Selection = new(2, 2)); break;
                    case 6: case 10: case 12: case 16: case 24: case 32:
                        var key = frame is 6 or 10 or 16 ? Key.Home : Key.End;
                        var modifiers = frame == 16 ? RawInputModifiers.Shift : frame == 24 ? RawInputModifiers.Control : RawInputModifiers.None;
                        var physical = key == Key.Home ? PhysicalKey.Home : PhysicalKey.End;
                        host.Window.KeyPress(key, modifiers, physical, null);
                        host.Window.KeyRelease(key, modifiers, physical, null);
                        break;
                    case 8: Arrow(true); break;
                    case 20: host.Window.KeyTextInput("7"); break;
                    case 28: Arrow(false); break;
                }
                else if (c.ReplaceOutput) switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: state.SetTextAndPlaceCursorAtEnd("01234567"); state.Edit(b => b.Selection = new(0, 0)); break;
                    case 6: case 8: case 10: case 12: Arrow(true); break;
                    case 16: Arrow(false, true); break;
                    case 20: state.Edit(b => b.Selection = new(4, 4)); break;
                    case 24: host.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                        host.Window.KeyRelease(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null); break;
                    case 26: state.SetTextAndPlaceCursorAtEnd("abc def"); state.Edit(b => b.Selection = new(0, 0)); break;
                    case 28: Arrow(true, byWord: true); break;
                    case 30: state.SetTextAndPlaceCursorAtEnd("אבגדהוז"); state.Edit(b => b.Selection = new(0, 0)); break;
                    case 32: Arrow(false); break;
                }
                else switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: state.SetTextAndPlaceCursorAtEnd("123456"); state.Edit(b => b.Selection = new(2, 2)); break;
                    case 6: case 8: case 10: Arrow(true); break;
                    case 12: Arrow(false, true); break;
                    case 16: host.Window.KeyTextInput("X"); break;
                    case 20: case 30: case 32: host.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                        host.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null); break;
                    case 24: case 28:
                        var point = new Point(frame == 24 ? 86 : 100, 72);
                        host.Input("move", point); host.Input("down", point); host.Input("up", point);
                        break;
                }
                void Arrow(bool right, bool shift = false, bool byWord = false)
                {
                    var modifiers = byWord ? RawInputModifiers.Control : shift ? RawInputModifiers.Shift : RawInputModifiers.None;
                    var key = right ? Key.Right : Key.Left;
                    var physical = right ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft;
                    host.Window.KeyPress(key, modifiers, physical, null);
                    host.Window.KeyRelease(key, modifiers, physical, null);
                }
            }
            else if (c.Trim)
            {
                switch (frame)
                {
                    case 2: editor.Focus(); break;
                    case 4: host.Window.KeyTextInput("12345"); break;
                    case 6: state.SetTextAndPlaceCursorAtEnd("abcdef"); break;
                    case 8: host.Window.KeyTextInput("g"); break;
                    case 10: state.SetTextAndPlaceCursorAtEnd("ac"); state.Edit(b => b.Selection = new(1, 1)); break;
                    case 12: host.Window.KeyTextInput("xyz"); break;
                    case 16: host.Window.KeyTextInput("z"); break;
                }
            }
            else if (c.Ime)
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
                !(c.Filter && frame is 18 or 22 or 24 or 28) && !(c.Output && frame is 24 or 28 or 30) && !(c.ReplaceOutput && frame == 26)) continue;
            List<Measurement> fields = [Measurement.Text("text", state.Text, "text", "editor.text"),
                Measurement.Numeric("start", state.Selection.Start, "utf16"), Measurement.Numeric("end", state.Selection.End, "utf16"),
                Measurement.Flag("focus", editor.IsFocused)];
            if (c.Changes) fields.Add(Measurement.Text("ranges", ranges, "text", "editor.changes"));
            if (c.Ime) fields.Add(Measurement.Numeric("proposals", proposals, "count"));
            if (c.Filter) fields.Add(Measurement.Numeric("maxTextLength", TextFieldThemeDefaults.GetMaxTextLength(editor) ?? -1, "utf16"));
            if (c.Output)
            {
                fields.Add(Measurement.Text("display", editor.FindDescendantOfType<SecureTextPresenter>()!.DisplayedText, "text", "editor.display"));
                fields.Add(Measurement.Numeric("displayStart", editor.PresentedSelection.Start, "utf16"));
                fields.Add(Measurement.Numeric("displayEnd", editor.PresentedSelection.End, "utf16"));
            }
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("field", "editor", null, fields.ToArray())]));
        }
    }
}
