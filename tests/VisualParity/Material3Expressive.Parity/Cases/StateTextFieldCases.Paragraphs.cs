using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record TextFieldParagraphConfig(bool Outlined, bool Spacing = false);

public sealed partial class StateTextFieldCases
{
    public static IEnumerable<CaseData<TextFieldParagraphConfig>> ParagraphCases()
    {
        foreach (var outlined in new[] { false, true })
            yield return new("dynamic.paragraphs." + (outlined ? "outlined" : "filled"),
                "Nested paragraph boundaries, persistence, output and hit testing", new(outlined));
        yield return new("dynamic.paragraphs.spacing", "Cursive runs with digits, output, paragraph styles and line breaks",
            new(false, Spacing: true));
    }

    [ParityScenario("paragraphs", Data = nameof(ParagraphCases))]
    public async Task Paragraphs(CaptureWriter writer)
    {
        var (outlined, spacing) = writer.Metadata.ReadConfig<TextFieldParagraphConfig>();
        await using var host = new AvaloniaHost(writer, 360, 240);
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.Outline);
        var state = new TextFieldState(spacing ? "سلام" : "ABCDEF");
        var editor = new StateTextField
        {
            Theme = (ControlTheme)host.Window.FindResource(outlined ? "MaterialOutlinedTextFieldTheme" : "MaterialFilledTextFieldTheme")!,
            EditingState = state,
            Width = 280, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("fonts:Roboto#Roboto"), FontSize = 16, FontWeight = FontWeight.Normal,
            Foreground = Brushes.Black, LineHeight = 24, LetterSpacing = spacing ? .5 : 0
        };
        MaterialText.SetStyle(editor, null);
        host.Mount(new Grid { Background = Brushes.White, Children = { CaseDefaults.Center(editor) } });

        string[] frames = spacing
            ? ["initial", "digits", "output", "separate", "break", "negative", "spaced", "latin"]
            : ["initial", "middle", "outer", "restore", "direction", "insert", "lines", "clear", "trailing", "wrap", "single", "single-reset", "justify"];
        for (var frame = 0; frame <= 2 * (frames.Length - 1); ++frame)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            if (spacing)
            {
                switch (frame)
                {
                    case 1: editor.EditingState = state = new("سلام 12"); break;
                    case 3: editor.OutputTransformation = b => b.Insert(0, "A "); break;
                    case 5:
                        editor.OutputTransformation = null;
                        editor.EditingState = state = new("Leadسلام 12");
                        state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center }, 4, b.Length));
                        break;
                    case 7: editor.EditingState = state = new("ABC\nسلام علیکم"); break;
                    case 9: editor.LetterSpacing = -.5; break;
                    case 11: editor.EditingState = state = new("YYYY/MM/DD\nY"); break;
                    case 13: editor.LetterSpacing = 0; break;
                }
            }
            else switch (frame)
            {
                case 1: state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center }, 2, 4)); break;
                case 3:
                    state.Edit(b =>
                    {
                        b.AddParagraphStyle(new() { Alignment = TextAlignment.End, LineHeight = 30 }, 0, b.Length);
                        b.AddStyle(new() { FontWeight = FontWeight.Bold }, 2, 4);
                    });
                    break;
                case 5: editor.EditingState = state = TextFieldState.Restore(state.Save()); break;
                case 7:
                    editor.OutputTransformation = b =>
                        b.AddParagraphStyle(new() { Direction = FlowDirection.RightToLeft, Alignment = TextAlignment.Start }, b.Length - 2, b.Length);
                    break;
                case 9: state.Edit(b => b.Insert(4, "X")); break;
                case 11:
                    editor.OutputTransformation = null;
                    editor.EditingState = state = new("Top\nBottom\nEnd");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center, LineHeight = 32 }, 0, 10));
                    break;
                case 13:
                    state.Edit(b =>
                    {
                        foreach (var range in b.GetParagraphStyles(new(0, b.Length))) b.RemoveStyle(range);
                    });
                    break;
                case 15:
                    editor.EditingState = state = new("LeadTail\n");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.End, LineHeight = 28 }, 4, b.Length));
                    break;
                case 17:
                    editor.EditingState = state = new("LeadA long piece of text with a few short words for wrapping.");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center, LineHeight = 26 }, 4, b.Length));
                    break;
                case 19:
                    editor.LineLimits = TextFieldLineLimits.SingleLine;
                    editor.EditingState = state = new("HelloWorld");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center }, 0, 5));
                    break;
                case 21:
                    editor.LineLimits = TextFieldLineLimits.MultiLine();
                    editor.EditingState = state = new("HelloWorld");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Center }, 0, 5));
                    break;
                case 23:
                    editor.EditingState = state = new("LeadA long piece of text with a few short words for wrapping.");
                    state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Justify }, 4, b.Length));
                    break;
            }
            host.Frame(time);
            if (frame % 2 != 0) continue;
            var id = frames[frame / 2];
            var layout = editor.FindDescendantOfType<SecureTextPresenter>()!.TextLayout;
            List<Measurement> fields = [
                Measurement.Text("raw", state.Text, "text", "editor.text"),
                Measurement.Text("ranges", string.Join("|", state.ParagraphStyles.OrderBy(s => s.Start)
                    .Select(s => $"{s.Start}..{s.End}")), "text", "editor.paragraph-ranges"),
                Measurement.Numeric("count", layout.TextLines.Count, "count")
            ];
            double top = 0;
            for (var i = 0; i < layout.TextLines.Count; ++i)
            {
                var line = layout.TextLines[i];
                var scale = host.Window.RenderScaling;
                var bounds = line is EditorTextLine { MeasuredLine: { } box }
                    ? box.LineEdges(scale) : (Top: top, Bottom: top + line.Height);
                fields.Add(Measurement.Numeric($"start{i}", line.FirstTextSourceIndex, "utf16"));
                var end = line.FirstTextSourceIndex + line.Length - line.NewLineLength;
                fields.Add(Measurement.Numeric($"left{i}", line.Start, "dip"));
                fields.Add(Measurement.Numeric($"width{i}", line.Width, "dip"));
                fields.Add(Measurement.Numeric($"top{i}", bounds.Top, "dip"));
                fields.Add(Measurement.Numeric($"baseline{i}", top + line.Baseline, "dip"));
                fields.Add(Measurement.Numeric($"height{i}", bounds.Bottom - bounds.Top, "dip"));
                var hit = layout.HitTestPoint(new Point(line.Start + 8, (bounds.Top + bounds.Bottom) / 2));
                var offset = hit.TextPosition;
                if (spacing && id == "output")
                {
                    // A native TextBox routes positions in the source. The Compose
                    // TextLayoutResult returned via semantics exposes the projection.
                    fields.Add(Measurement.Numeric($"sourceEnd{i}", end, "utf16"));
                    fields.Add(Measurement.Numeric($"sourceHit{i}", offset, "utf16"));
                    var projection = ((OutputTextLine)line).Line;
                    end = projection.FirstTextSourceIndex + projection.Length - projection.NewLineLength;
                    var character = projection.GetCharacterHitFromDistance(line.Start + 8);
                    offset = character.FirstCharacterIndex + character.TrailingLength;
                }
                fields.Add(Measurement.Numeric($"end{i}", end, "utf16"));
                fields.Add(Measurement.Numeric($"hit{i}", offset, "utf16"));
                top += line.Height;
            }
            writer.Submit(host.Snapshot(id, id, [new("field", "editor", null, fields.ToArray())]));
        }
    }
}
