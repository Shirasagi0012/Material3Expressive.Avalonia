using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

public sealed record MenuSourceConfig(string Kind = "baseline", string Action = "press");

[ParitySuite("menu-source")]
public sealed class MenuInteractionSourceCases
{
    public static IEnumerable<CaseData<MenuSourceConfig>> Configurations()
    {
        // Native activation is exercised in a real MenuFlyout by the behavior tests.
        foreach (var kind in new[] { "baseline", "expressive", "checkable", "selectable", "native-baseline", "native-expressive" })
        foreach (var action in ItemInteractionTimeline.Actions(includeNativeClick: !kind.StartsWith("native-")))
            yield return new($"{kind}.{action}", $"{kind} external source {action}", new(kind, action));
    }

    [ParityScenario("behavior", Data = nameof(Configurations))]
    public Task Behavior(CaptureWriter writer) => Capture(writer);

    internal static async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<MenuSourceConfig>();
        await using var host = new AvaloniaHost(writer, 240, 128);
        MenuCases.SetColors(host, false);
        host.Window.Resources[Tokens.MaterialTokens.Sys.Color.OnSurfaceVariant] = Color.Parse("#49454F");
        host.Window.Resources[Tokens.MaterialTokens.Sys.Color.OnSurface] = Color.Parse("#1D1B20");
        Control control = c.Kind switch
        {
            "combo-baseline" => new ComboBoxItem { Theme = (ControlTheme)host.Window.FindResource("MaterialBaselineComboBoxItemTheme")! },
            "combo-expressive" => new ComboBoxItem(),
            "native-baseline" => new MenuItem { Theme = (ControlTheme)host.Window.FindResource("MaterialBaselineMenuItemTheme")! },
            "native-expressive" => new MenuItem { Theme = (ControlTheme)host.Window.FindResource("MaterialVerticalMenuItemTheme")! },
            "expressive" => new DropdownMenuItem { Shapes = MenuDefaults.ItemShape(0, 1) },
            "checkable" => new CheckableDropdownMenuItem { IsChecked = true },
            "selectable" => new SelectableDropdownMenuItem { IsSelected = true },
            _ => new DropdownMenuItem()
        };
        // Native Margin is outside Bounds; Compose's outer modifier includes item padding.
        Control allocation = control is MenuItem or ComboBoxItem ? new Grid { Width = 180, Children = { control } } : control;
        if (control is not (MenuItem or ComboBoxItem)) control.Width = 180;
        if (c.Kind == "expressive") control.Theme = (ControlTheme)host.Window.FindResource("MaterialExpressiveDropdownMenuItemTheme")!;
        var marker = new Border { Width = 32, Height = 16, Background = Brushes.Blue };
        var clicks = 0;
        if (control is MenuItem native) { native.Header = marker; native.Click += (_, _) => clicks++; }
        else if (control is ComboBoxItem option) option.Content = marker;
        else { var item = (DropdownMenuItem)control; item.Content = marker; item.Click += (_, _) => clicks++; }
        var source = new MaterialInteractionSource();
        void SetSource(MaterialInteractionSource? value)
        {
            if (control is MenuItem native) MenuAppearance.SetInteractionSource(native, value);
            else if (control is ComboBoxItem option) MenuAppearance.SetInteractionSource(option, value);
            else ((DropdownMenuItem)control).InteractionSource = value;
        }
        SetSource(source);
        var content = CaseDefaults.Center(allocation);
        var root = new Border { Background = Brushes.White, Child = content };
        TextElement.SetForeground(root, new SolidColorBrush(Color.Parse("#1D1B20")));
        host.Mount(root); host.Frame(-1000); host.Frame(0);
        bool Selected() => control switch { MenuItem native => native.IsChecked, ComboBoxItem option => option.IsSelected, _ => ((DropdownMenuItem)control).Selected };
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("control", c.Kind, null,
            [.. AvaloniaMeasurements.Geometry(allocation, host.Window).Where(m => m.Name is "box" or "size"),
                Measurement.Numeric("state", Selected() ? 1 : 0, "enum", definition: "menu-source.state"),
                Measurement.Flag("enabled", control.IsEffectivelyEnabled, definition: "menu-source.enabled"),
                Measurement.Numeric("clicks", clicks, "count", definition: "menu-source.clicks")])]));

        // Compose Press is indication-local. ComboBoxItem includes the chrome margin in
        // its Bounds, so translate the reference surface point into the public owner's space.
        var origin = c.Kind == "combo-expressive"
            ? control.GetVisualDescendants().OfType<MaterialSurface>().Single().TranslatePoint(new Point(40, 22), control)!.Value
            : new Point(40, 24);
        ItemInteractionTimeline.Run(writer, host, c.Action, root, control,
            origin, source, SetSource, Sample);
    }
}
