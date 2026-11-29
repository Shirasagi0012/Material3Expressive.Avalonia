using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record SearchQueryConfig(bool BooleanExpanded);

[ParitySuite("shared-search-query")]
public sealed class SearchQueryCases
{
    public static IEnumerable<CaseData<SearchQueryConfig>> Configurations()
    {
        yield return new("search-state", "Shared query across two state-driven search fields", new(false));
        yield return new("boolean", "Shared query across two controlled search fields", new(true));
    }

    [ParityScenario("query", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<SearchQueryConfig>();
        await using var host = new AvaloniaHost(writer, 400, 160);
        CaseDefaults.SetThemeColors(host, false);
        var query = new TextFieldState("abc", new(2, 1));
        var search = new SearchBarState();
        var old = query;
        var submitted = "";
        SearchBarInputField Field() => new() { EditingState = query, State = config.BooleanExpanded ? null : search,
            InputTransformation = TextFieldInputTransformation.MaxLength(3), Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
        var anchor = Field();
        var mirror = Field();
        anchor.ExpansionRequested += (_, _) => anchor.IsExpanded = mirror.IsExpanded = true;
        anchor.SearchRequested += (_, _) => submitted = anchor.EditingState.Text;
        host.Mount(new StackPanel { Spacing = 8, Background = Brushes.White, Children = { anchor, mirror } });
        for (var frame = 0; frame <= 55; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: anchor.Focus(); break;
                case 4: query.Edit(b => b.Selection = new(2, 1)); break;
                case 6: host.Window.KeyTextInput("x"); break;
                case 8: host.Window.KeyTextInput("y"); break;
                case 10: anchor.EditingState = mirror.EditingState = query = new("new-query", new(7, 2)); break;
                case 12: old.SetTextAndPlaceCursorAtEnd("old record"); break;
                case 14: query.SetTextAndSelectAll("go"); break;
                case 16: host.Window.KeyTextInput("q"); break;
                case 18: host.Window.KeyTextInput("z"); break;
                case 50: host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); break;
            }
            host.Frame(time);
            if (frame is not (0 or 3 or 4 or 6 or 8 or 11 or 12 or 14 or 16 or 18 or 24 or 50 or 55)) continue;
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("search", "query", null, [
                Measurement.Text("query", query.Text, "text", "search.query"),
                Measurement.Text("submitted", submitted, "text", "search.submitted"),
                Measurement.Numeric("start", mirror.SelectionStart, "utf16"), Measurement.Numeric("end", mirror.SelectionEnd, "utf16"),
                Measurement.Flag("expanded", config.BooleanExpanded ? anchor.IsExpanded : search.TargetValue == SearchBarValue.Expanded)
            ])]));
        }
    }
}
