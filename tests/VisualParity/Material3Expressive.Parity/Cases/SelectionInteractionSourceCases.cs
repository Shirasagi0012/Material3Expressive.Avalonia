using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

public sealed record SelectionSourceConfig(string Kind = "checkbox", string Action = "press");

[ParitySuite("selection-source")]
public sealed class SelectionInteractionSourceCases
{
    public static IEnumerable<CaseData<SelectionSourceConfig>> Configurations()
    {
        foreach (var kind in new[] { "checkbox", "tri", "radio" })
        foreach (var action in ItemInteractionTimeline.Actions(includeNativeClick: true))
            yield return new($"{kind}.{action}", $"{kind} external source {action}", new(kind, action));
    }

    [ParityScenario("behavior", Data = nameof(Configurations))]
    public async Task Behavior(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<SelectionSourceConfig>();
        await using var host = new AvaloniaHost(writer, 160, 128);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Tokens.MaterialTokens.Sys.Color.OnSurfaceVariant] = Color.Parse("#49454F");
        host.Window.Resources[Tokens.MaterialTokens.Sys.Color.OnSurface] = Color.Parse("#1D1B20");
        ToggleButton control = c.Kind == "radio" ? new RadioButton() : new CheckBox { IsThreeState = c.Kind == "tri", IsChecked = c.Kind == "tri" ? null : false };
        var clicks = 0; control.Click += (_, _) => clicks++;
        var source = new MaterialInteractionSource();
        void SetSource(MaterialInteractionSource? value)
        {
            if (control is RadioButton radio) RadioButtonAppearance.SetInteractionSource(radio, value);
            else CheckBoxAppearance.SetInteractionSource((CheckBox)control, value);
        }
        SetSource(source);
        var content = CaseDefaults.Center(control);
        var root = new Border { Background = Brushes.White, Child = content };
        host.Mount(root); host.Frame(-1000); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("control", c.Kind, null,
            [.. AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size"),
                Measurement.Numeric("state", control.IsChecked switch { true => 1, null => 2, _ => 0 }, "enum", definition: "selection-source.state"),
                Measurement.Flag("enabled", control.IsEffectivelyEnabled, definition: "selection-source.enabled"),
                Measurement.Numeric("clicks", clicks, "count", definition: "selection-source.clicks")])]));

        ItemInteractionTimeline.Run(writer, host, c.Action, root, control,
            new Point(24, 24), source, SetSource, Sample);
    }
}
