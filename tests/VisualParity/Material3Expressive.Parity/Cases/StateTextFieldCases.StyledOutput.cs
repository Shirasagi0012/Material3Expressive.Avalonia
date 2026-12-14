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

public sealed record StyledOutputConfig(string Kind, string? Cluster = null, bool Draft = false);

public sealed partial class StateTextFieldCases
{
    public static IEnumerable<CaseData<StyledOutputConfig>> StyledOutputs()
    {
        foreach (var cluster in new[] { "navigation", "navigation-prefix" })
            yield return new($"dynamic.cluster-{cluster}", "Arrow, pointer and deletion stops inside a ligature", new("filled", cluster));
        yield return new("dynamic.cluster-selection", "Directed selections over ligatures and incomplete graphemes, with and without output", new("filled", "selection"));
        foreach (var kind in new[] { "filled", "outlined", "search" })
        {
            yield return new("styled-output." + kind, "Styled booking code, directed selection, overlapping styles and Unicode", new(kind));
            if (kind != "search")
                yield return new($"dynamic.styled-draft.{kind}", "Persisted spans, filtered input, undo and overlaid formatting", new(kind, Draft: true));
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
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.Outline);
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
        // The reference supplies a standalone TextStyle, not a copy of BodyLarge.
        Material3Expressive.Foundation.Typography.MaterialText.SetStyle(editor, null);
        editor.FontFamily = new FontFamily("fonts:Roboto#Roboto");
        editor.FontSize = 16;
        editor.FontWeight = FontWeight.Normal;
        editor.Foreground = Brushes.Black;
        editor.LineHeight = 24;
        var navigation = c.Cluster is "navigation" or "navigation-prefix";
        editor.LetterSpacing = navigation || c.Cluster == "selection" ? 0 : .5;
        editor.CaretBrush = Brushes.Transparent;
        var red = Color.Parse("#B52438");
        var blue = Color.Parse("#12638B");
        if (c.Draft) editor.InputTransformation = new(b =>
        {
            if (b[b.Length - 1] == '!') b.RevertAllChanges();
            else if (b[b.Length - 1] == 'x') b.AddStyle(new() { Foreground = blue }, b.Length - 1, b.Length);
        });
        host.Mount(new Grid { Background = Brushes.White, Children = { editor } });

        void Sample(string id, long time, string? clipboard = null)
        {
            host.Frame(time);
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            var display = editor.HasFormattedOutput ? presenter.DisplayedText : presenter.Text!;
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
            if (navigation)
                fields.Add(Measurement.Numeric("caretX", presenter.CursorRectangle.X, "dip", definition: "text.caret-left"));
            // Preserve isolated surrogate values even when a JSON encoder replaces them.
            if (c.Cluster is not null)
                fields.Add(Measurement.Text("codeUnits", string.Join(" ", state.Text.Select(ch => $"{(int)ch:x4}")), "text", "editor.utf16-units"));
            if (c.Draft)
            {
                fields.Add(Measurement.Text("spans", string.Join("|", state.TextStyles.Select(s => $"{s.Start}..{s.End}")), "text", "editor.style-ranges"));
                fields.Add(Measurement.Flag("canUndo", state.UndoState.CanUndo));
                fields.Add(Measurement.Flag("canRedo", state.UndoState.CanRedo));
            }
            if (clipboard is not null) fields.Add(Measurement.Text("clipboard", clipboard, "text", "clipboard.plain-text"));
            writer.Submit(host.Snapshot(id, id, [new ProbePoint("field", "editor", null, fields.ToArray())]));
        }

        if (navigation)
        {
            CaptureClusterNavigation(host, editor, c.Cluster == "navigation-prefix", (id, time) => Sample(id, time));
            return;
        }

        if (c.Cluster == "selection")
        {
            Sample("initial", 0);
            host.AdvanceTo(16000);
            editor.Focus();
            host.Frame(16000);
            var time = 16000L;
            foreach (var mode in new[] { "plain", "formatted", "mouse" })
            {
                if (mode == "formatted") editor.OutputTransformation = b => b.Insert(0, "$");
                if (mode == "mouse") host.Input("move", new Point(100, 72));
                foreach (var (id, text, start, end) in new[]
                {
                    ("first", "office", 1, 2), ("middle", "office", 3, 2), ("whole", "office", 1, 4),
                    ("base", "Ae\u0301B", 1, 2), ("mark", "Ae\u0301B", 3, 2), ("combined", "Ae\u0301B", 1, 3)
                })
                {
                    time += 16000;
                    host.AdvanceTo(time);
                    state.Edit(b => { b.Replace(0, b.Length, text); b.Selection = new(start, end); });
                    Sample(mode == "plain" ? id : $"{mode}-{id}", time);
                }
            }
            return;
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
        if (c.Draft)
        {
            for (var frame = 0; frame <= 24; ++frame)
            {
                var time = frame * 16000L;
                host.AdvanceTo(time);
                switch (frame)
                {
                    case 2:
                        state.Edit(b =>
                        {
                            b.AddStyle(new() { FontWeight = FontWeight.Bold }, new(0, 3), TextFieldStyleExpansion.AtBoth);
                            b.AddStyle(new() { Foreground = red }, 1, 5);
                        });
                        break;
                    case 4: case 12:
                        var json = System.Text.Json.JsonSerializer.Serialize(state.Save());
                        editor.EditingState = state = TextFieldState.Restore(System.Text.Json.JsonSerializer.Deserialize<TextFieldStateSnapshot>(json)!);
                        break;
                    case 6: state.Edit(b => { b.Insert(0, "A"); b.PlaceCursorAtEnd(); }); break;
                    case 8: editor.Focus(); break;
                    case 10: host.Window.KeyTextInput("x"); break;
                    case 14: host.Window.KeyTextInput("!"); break;
                    case 16: state.UndoState.Undo(); break;
                    case 18: state.UndoState.Redo(); break;
                    case 20: state.Edit(b => b.RemoveStyle(b.GetSpanStyles(new(0, b.Length)).First())); break;
                    case 22: editor.OutputTransformation = Booking; break;
                    case 24: state.Edit(b => b.Replace(2, 4, "W")); break;
                }
                if (frame % 2 == 0) Sample($"frame-{frame}", time);
                else host.Frame(time);
            }
            return;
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
