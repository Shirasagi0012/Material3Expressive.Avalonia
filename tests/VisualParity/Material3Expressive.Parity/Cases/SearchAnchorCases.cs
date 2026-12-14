using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record SearchAnchorConfig(string Host, bool Dark, bool Rtl, string Query, bool Affixes = false, bool Enabled = true, int Width = 480);

[ParitySuite("search-anchor")]
public sealed class SearchAnchorCases
{
    public static IEnumerable<CaseData<SearchAnchorConfig>> Configurations()
    {
        foreach (var host in new[] { "standalone", "collapsed", "app-bar" })
        {
            yield return new($"{host}.placeholder", "Unfocused placeholder then platform input request", new(host, false, false, ""));
            yield return new($"{host}.query-rtl", "Dark RTL search with an existing query", new(host, true, true, "Material"));
        }
        yield return new("decorated.placeholder", "Custom editor typography with default decoration", new("collapsed", false, false, "", true));
        yield return new("decorated.disabled-rtl", "Disabled suffix and prefix colors", new("collapsed", true, true, "10", true, false));
        yield return new("narrow.decorated", "Decorations in a narrow window", new("collapsed", false, false, "", true, Width: 248));
        yield return new("wide.app-bar", "Search app bar in a wide RTL window", new("app-bar", true, true, "Material", Width: 840));
    }

    [ParityScenario("field", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<SearchAnchorConfig>();
        await using var host = new AvaloniaHost(writer, c.Width, 160);
        CaseDefaults.SetThemeColors(host, c.Dark);
        host.Window.Resources[Sys.Color.Surface] = Color.Parse(c.Dark ? "#141218" : "#FEF7FF");
        host.Window.Resources[Sys.Color.SurfaceContainerHigh] = Color.Parse(c.Dark ? "#2B2930" : "#ECE6F0");
        var state = new SearchBarState();
        var field = new SearchBarInputField { State = state, Text = c.Query, PlaceholderText = "Search", IsEnabled = c.Enabled,
            FontFamily = new FontFamily("fonts:Roboto#Roboto") };
        var slots = new Dictionary<string, TextBlock>();
        if (c.Affixes)
        {
            field.FontSize = 30;
            field.LineHeight = 36;
            slots["prefix"] = new TextBlock { Text = "in:" };
            slots["suffix"] = new TextBlock { Text = "km" };
            MaterialTextField.SetPrefix(field, slots["prefix"]);
            MaterialTextField.SetSuffix(field, slots["suffix"]);
            if (c.Query.Length == 0)
            {
                slots["placeholder"] = new TextBlock { Text = "Search" };
                MaterialTextField.SetPlaceholder(field, slots["placeholder"]);
            }
        }
        Control entry = c.Host switch
        {
            "collapsed" => new SearchBar { State = state, Content = field },
            "app-bar" => new AppBarWithSearch { State = state, InputField = field },
            _ => field
        };
        host.Mount(new Grid { Margin = new Thickness(16), FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Children = { entry } });
        host.Frame(-1000);
        host.Frame(0);
        void Sample(string id, bool image, bool session)
        {
            List<ProbePoint> points = [
                new("input", "search-input", null, AvaloniaMeasurements.Geometry(field, host.Window, physicalCorners: true)),
                new("platform", "text-input", "input", [
                    Measurement.Flag("focused", field.IsFocused, definition: "search-input.focused"),
                    Measurement.Flag("session", session, definition: "search-input.platform-session"),
                    Measurement.Text("query", field.Text ?? "", "text", "search-input.query")])
            ];
            foreach (var (name, slot) in slots)
            {
                var color = ((ISolidColorBrush)slot.Foreground!).Color;
                points.Add(new(name, "decoration", "input", [
                    .. AvaloniaMeasurements.Geometry(slot, host.Window, physicalCorners: true),
                    Measurement.Vector("color", "color", [color.R, color.G, color.B, color.A], "srgba8", "none", "properties", "search-input.slot-color"),
                    Measurement.Numeric("fontSize", slot.FontSize, "sp", definition: "search-input.slot-font-size")]));
            }
            writer.Submit(host.Snapshot(id, id, points.ToArray(), image: image));
        }
        Sample("initial", true, false);
        if (!c.Enabled) return;
        field.Focus(NavigationMethod.Tab);
        host.Draw();
        host.Frame(16000);
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        field.RaiseEvent(request);
        Sample("focused", false, request.Client is not null);
    }
}
