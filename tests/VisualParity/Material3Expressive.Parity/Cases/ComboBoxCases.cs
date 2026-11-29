using FieldMarker = Material3Expressive.Parity.TextFieldCases.FieldMarker;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record ComboBoxConfig(bool Outlined = false, bool Slots = false, bool Label = true,
    bool Enabled = true, bool Error = false, bool Dark = false, bool Rtl = false,
    double? Width = null, double? Height = null, double LabelWidth = 40, double LabelHeight = 12,
    int Items = 0, int Selected = -1, string Action = "none", bool MatchAnchorWidth = true, double ItemWidth = 48, bool AtEnd = false, double? MenuMaxHeight = null, string ExpandedAlign = "Start", string MinimizedAlign = "Start", bool AlwaysMinimized = false, bool Above = false, string Affixes = "none", string Shape = "none", string Trailing = "arrow", bool ScopeLabel = false);

[ParitySuite("combo-box")]
public sealed class ComboBoxCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> StaticConfigurations()
    {
        // This family uses each theme's default position. The label-position family covers other alignments. PlaceholderText is a string,
        // so it stays outside the current non-text coverage. The trailing arrow is real template
        // chrome, not a rectangle substitute.
        foreach (var outlined in new[] { false, true })
        foreach (var slots in new[] { false, true })
            yield return Data($"static.appearance.{Variant(outlined)}.{(slots ? "slots" : "plain")}",
                new(outlined, Slots: slots, Height: 96));
        foreach (var outlined in new[] { false, true })
        {
            foreach (var state in new[] { "dark", "error", "disabled", "disabled-error" })
                yield return Data($"static.state.{Variant(outlined)}.{state}", new(outlined, Slots: true,
                    Enabled: !state.Contains("disabled"), Error: state.Contains("error"), Dark: state == "dark", Height: 96));
            yield return Data($"static.rtl.{Variant(outlined)}", new(outlined, Slots: true, Rtl: true, Height: 96));
            yield return Data($"static.empty.{Variant(outlined)}", new(outlined, Label: false));
            yield return Data($"static.wide-label.{Variant(outlined)}", new(outlined, LabelWidth: 340, LabelHeight: 36));
            yield return Data($"static.narrow.{Variant(outlined)}", new(outlined, Slots: true, Width: 180, Height: 96));
            yield return Data($"static.tall.{Variant(outlined)}", new(outlined, Slots: true, Height: 100));
        }
        // One group, rectangle rows. These static cases capture the settled menu.
        // Fixed height keeps the empty-line metric (56 vs 58.5) out of the menu comparison.
        // static.empty still records that metric.
        yield return Data("static.menu.filled.items-1", new(Items: 1, Height: 96));
        yield return Data("static.menu.filled.items-3", new(Items: 3, Height: 96));
        yield return Data("static.menu.outlined.items-3", new(true, Items: 3, Height: 96));
        yield return Data("static.menu.filled.items-3.rtl", new(Items: 3, Rtl: true, Height: 96));
        yield return Data("static.menu.filled.items-3.dark", new(Items: 3, Dark: true, Height: 96));
        yield return Data("static.menu.filled.items-3.selected", new(Items: 3, Selected: 1, Height: 96));
        yield return Data("static.menu.filled.items-3.slots", new(Slots: true, Items: 3, Height: 96));
    }

    public static IEnumerable<CaseData<ComboBoxConfig>> DynamicConfigurations()
    {
        // Closed-field colors and labels. The combo-box-menu-motion suite exercises popup transitions.
        foreach (var outlined in new[] { false, true })
        foreach (var action in new[] { "focus", "reverse", "disable", "error", "theme" })
            yield return Data($"dynamic.{action}.{Variant(outlined)}", new(outlined, Slots: true, Action: action, Height: 96));
    }

    static string Variant(bool outlined) => outlined ? "outlined" : "filled";
    static CaseData<ComboBoxConfig> Data(string id, ComboBoxConfig config) => new(id, id, config);

    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public async Task Static(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ComboBoxConfig>();
        var menu = config.Items > 0;
        await using var host = new AvaloniaHost(writer, menu ? 560 : 400, menu ? 480 : 200);
        if (menu) InstallOverlay(host);
        var scene = new FieldScene(host, config);
        host.Mount(scene.Root);
        host.Frame(-1000);
        host.Frame(0);
        if (menu)
        {
            // Observe both opened menus after the same enter-transition timeline.
            long next = 16000;
            while (next <= 800000) { host.Frame(next); next += 16000; }
            host.AdvanceTo(800000);
        }
        writer.Submit(host.Snapshot("initial", "initial", scene.Measure()));
    }

    [ParityScenario("changes", Data = nameof(DynamicConfigurations))]
    public async Task Changes(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ComboBoxConfig>();
        await using var host = new AvaloniaHost(writer, 400, 200);
        var scene = new FieldScene(host, config);
        host.Mount(scene.Root);
        host.Frame(-1000);
        host.Frame(0);
        // Focus can move a platform caret on the editable path. These cases stay non-editable;
        // error and theme keep raster, and the others record geometry and label progress.
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, scene.Measure(), image: config.Action is "error" or "theme" || config.ExpandedAlign != "Start" || config.Affixes != "none" || config.Shape != "none" || config.Trailing != "arrow" || config.ScopeLabel));
        long next = 16000;
        void Advance(long time) { while (next <= time) { host.Frame(next); next += 16000; } host.AdvanceTo(time); }
        void Change(long time, string id, Action change)
        {
            Advance(time);
            change();
            writer.Record(time, "mutation", id);
            host.Draw();
            host.Frame(time);
            Sample(id);
        }
        Sample("initial");
        Change(1000, "start", () =>
        {
            if (config.Action == "error") MaterialComboBox.SetIsError(scene.Box, true);
            else if (config.Action == "theme") scene.Theme(true);
            else if (config.Action == "shape") MaterialComboBox.SetShape(scene.Box, MaterialShapeCases.CreateShape("percent"));
            else scene.Box.Focus();
        });
        foreach (var time in new long[] { 16000, 32000, 64000 }) { Advance(time); Sample($"time-{time}"); }
        if (config.Action == "reverse") Change(65000, "reverse", () => scene.FocusTarget.Focus());
        if (config.Action == "disable") Change(65000, "disable", () => scene.Box.IsEnabled = false);
        foreach (var time in new long[] { 96000, 160000, 240000, 400000, 800000 }) { Advance(time); Sample($"time-{time}"); }
    }

    internal static void InstallOverlay(AvaloniaHost host)
    {
        host.Window.Template = new FuncControlTemplate<Window>((owner, names) =>
        {
            var presenter = new ContentPresenter { Name = "PART_ContentPresenter" };
            presenter.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentControl.ContentProperty));
            names.Register(presenter.Name, presenter);
            var layers = new VisualLayerManager { Name = "PART_VisualLayerManager", Child = presenter };
            names.Register(layers.Name, layers);
            return layers;
        });
    }

    internal sealed class FieldScene
    {
        readonly AvaloniaHost host;
        readonly ComboBoxConfig config;
        readonly Dictionary<string, Control> slots = new();
        readonly List<FieldMarker> markers = new();
        public ComboBox Box { get; } = new();
        public Control FocusTarget { get; } = new Border { Focusable = true, Width = 1, Height = 1 };
        public Control Root { get; }

        public FieldScene(AvaloniaHost host, ComboBoxConfig config)
        {
            this.host = host;
            this.config = config;
            MaterialComboBox.SetMatchAnchorWidth(Box, config.MatchAnchorWidth);
            if (config.Shape != "none") MaterialComboBox.SetShape(Box, MaterialShapeCases.CreateShape(config.Shape));
            host.Window.Styles.Insert(0, new FluentTheme());
            Theme(config.Dark);
            Box.Theme = (ControlTheme)host.Window.FindResource(config.Outlined ? "MaterialOutlinedComboBoxTheme" : "MaterialFilledComboBoxTheme")!;
            if (config.Action == "menu-vibrant") MenuAppearance.SetColorStyle(Box, MenuColorStyle.Vibrant);
            if (config.Action == "baseline-menu") MaterialComboBox.SetMenuVariant(Box, ComboBoxMenuVariant.Baseline);
            if (config.Action is "menu-cut" or "menu-tonal")
            {
                MaterialComboBox.SetMenuShape(Box, MaterialShapeCases.CreateShape(config.Action == "menu-cut" ? "asymmetric" : "rounded"));
                var background = config.Action == "menu-cut" ? Color.Parse("#66BBAA") : Color.Parse(config.Dark ? "#141218" : "#FEF7FF");
                if (config.Action == "menu-tonal")
                {
                    host.Window.Resources[Sys.Color.Surface] = background;
                    host.Window.Resources[Sys.Color.SurfaceTint] = Color.Parse(config.Dark ? "#D0BCFF" : "#6750A4");
                }
                MaterialComboBox.SetMenuBackground(Box, new SolidColorBrush(background));
                MaterialComboBox.SetMenuBorderBrush(Box, Brushes.Blue);
                MaterialComboBox.SetMenuBorderThickness(Box, new Thickness(2));
                MaterialComboBox.SetMenuTonalElevation(Box, 6);
                MaterialComboBox.SetMenuShadowElevation(Box, config.Action == "menu-cut" ? 0 : 8);
            }
            Box.IsEnabled = config.Enabled;
            if (config.MenuMaxHeight is { } limit) Box.MaxDropDownHeight = limit;
            if (config.Width is { } width) Box.Width = width;
            if (config.Height is { } height) Box.Height = height;
            Box.FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            MaterialComboBox.SetIsError(Box, config.Error);
            MaterialComboBox.SetExpandedLabelAlignment(Box, Enum.Parse<TextFieldLabelAlignment>(config.ExpandedAlign));
            MaterialComboBox.SetMinimizedLabelAlignment(Box, Enum.Parse<TextFieldLabelAlignment>(config.MinimizedAlign));
            MaterialComboBox.SetAlwaysMinimizeLabel(Box, config.AlwaysMinimized);
            if (config.Above) MaterialComboBox.SetLabelPosition(Box, TextFieldLabelPosition.Above);
            Control Slot(string name, double width, double height)
            {
                var rectangle = new FieldMarker(width, height, config.ScopeLabel && name == "label")
                {
                    HorizontalAlignment = name == "leading" ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                slots.Add(name, rectangle);
                return rectangle;
            }
            if (config.Trailing == "none") MaterialComboBox.SetShowDropDownArrow(Box, false);
            if (config.Trailing is "custom" or "wide") MaterialComboBox.SetTrailingIcon(Box, Slot("trailing", config.Trailing == "wide" ? 72 : 20, 18));
            if (config.Label) MaterialComboBox.SetLabel(Box, Slot("label", config.LabelWidth, config.LabelHeight));
            if (config.Affixes is "prefix" or "both") MaterialTextField.SetPrefix(Box, Slot("prefix", 28, 16));
            if (config.Affixes is "suffix" or "both") MaterialTextField.SetSuffix(Box, Slot("suffix", 36, 12));
            if (config.Slots)
            {
                MaterialComboBox.SetLeadingIcon(Box, Slot("leading", 24, 24));
                MaterialComboBox.SetSupportingText(Box, Slot("supporting", 60, 12));
            }
            if (config.Items > 0)
            {
                Box.ItemTemplate = new FuncDataTemplate<Row>((_, _) =>
                {
                    var marker = new FieldMarker(config.ItemWidth, 16)
                    {
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    markers.Add(marker);
                    return new Panel { Children = { marker } };
                });
                for (var i = 0; i < config.Items; i++) Box.Items.Add(new Row(i));
                if (config.Selected >= 0) Box.SelectedIndex = config.Selected;
                Box.IsDropDownOpen = config.Action is not ("open-close" or "reopen" or "interrupt");
            }
            if (config.Items > 0)
            {
                Box.HorizontalAlignment = !config.AtEnd ? HorizontalAlignment.Center :
                    config.Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                Box.VerticalAlignment = config.AtEnd ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                Box.Margin = config.AtEnd ? new Thickness(8, 0, 8, 32) : new Thickness(0, 32, 0, 0);
                Root = new Grid { Background = Brushes.White, Children = { Box } };
            }
            else Root = new Grid { Children = { FocusTarget, CaseDefaults.Center(Box) } };
        }

        public void Theme(bool dark)
        {
            MenuCases.SetColors(host, dark);
            host.Window.Resources[Sys.Color.Outline] = Color.Parse(dark ? "#938F99" : "#79747E");
            host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse(dark ? "#36343B" : "#E6E0E9");
            host.Window.Resources[Sys.Color.Error] = Color.Parse(dark ? "#F2B8B5" : "#B3261E");
        }

        public ProbePoint[] Measure()
        {
            if (config.Action == "height")
            {
                var menu = Box.GetVisualDescendants().OfType<Popup>().Single().Child!;
                return [new("field", "field", null, AvaloniaMeasurements.Geometry(Box, host.Window).Where(m => m.Name is "box" or "size").ToArray()),
                    new("menu", "menu", null, AvaloniaMeasurements.Geometry(menu, host.Window).Where(m => m.Name is "box" or "size").ToArray())];
            }
            var menuItems = markers.Where(marker => marker.GetVisualAncestors().OfType<ComboBoxItem>().Any())
                .OrderBy(marker => marker.TranslatePoint(default, host.Window)!.Value.Y).ToList();
            if (config.Items > 0 && menuItems.Count != config.Items)
                throw new InvalidOperationException($"Expected {config.Items} menu markers, found {menuItems.Count}.");
            var result = new List<ProbePoint>
            {
                new("field", "field", null, AvaloniaMeasurements.Geometry(Box, host.Window).Where(measurement => measurement.Name is "box" or "size").ToArray()),
                new("state", "state", null,
                [
                    Measurement.Flag("expanded", Box.IsDropDownOpen, definition: "combo-box.menu-expanded"),
                    Measurement.Numeric("items", menuItems.Count, "count", definition: "combo-box.menu-items-presented"),
                ]),
            };
            foreach (var (name, slot) in slots.Where(pair => pair.Value.IsEffectivelyVisible && TopLevel.GetTopLevel(pair.Value) != null))
                result.Add(new(name, name, "field", AvaloniaMeasurements.Geometry(slot, host.Window).Where(measurement => measurement.Name is "box" or "size").ToArray()));
            if (config.Label)
            {
                var value = MaterialTextField.GetLabelMinimizedProgress(slots["label"]);
                result.Add(new("motion", "motion", "field", [Measurement.Numeric("labelProgress", value, "ratio", category: "motion", definition: "combo-box.label-minimized-progress")]));
            }
            if (config.Action is "menu-cut" or "menu-tonal" or "baseline-menu" or "menu-vibrant")
            {
                var popup = Box.GetVisualDescendants().OfType<Popup>().Single();
                var surface = popup.Child!.GetVisualDescendants().OfType<MaterialSurface>().First();
                result.Add(new("menu", "menu", null, AvaloniaMeasurements.Geometry(surface, host.Window)
                    .Where(m => m.Name is "box" or "size").ToArray()));
            }
            if (config.Action == "width")
            {
                var surface = Box.GetVisualDescendants().OfType<Popup>().Single().Child!;
                result.Add(new("menu", "menu", null, [Measurement.Numeric("width", surface.Bounds.Width, "dip")]));
            }
            for (var i = 0; i < menuItems.Count; i++)
                result.Add(new($"item-{i}", "content", "field", AvaloniaMeasurements.Geometry(menuItems[i], host.Window).Where(measurement => measurement.Name is "box" or "size").ToArray()));
            var valueMarker = markers.SingleOrDefault(marker => marker.IsEffectivelyVisible && marker.IsAttachedToVisualTree()
                && !marker.GetVisualAncestors().OfType<ComboBoxItem>().Any());
            if (valueMarker != null)
                result.Add(new("value", "value", "field", AvaloniaMeasurements.Geometry(valueMarker, host.Window).Where(measurement => measurement.Name is "box" or "size").ToArray()));
            return result.ToArray();
        }
    }

    sealed record Row(int Index);

}

[ParitySuite("combo-box-baseline-menu")]
public sealed class ComboBoxBaselineMenuCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var (name, width, itemWidth, match) in new[] { ("compact", 96, 48, true), ("intrinsic", 180, 400, false), ("wide", 360, 72, true) })
            yield return new($"{name}.{(rtl ? "rtl" : "ltr")}", "Baseline popup bounds and item content under width constraints",
                new(Outlined: rtl, Items: 3, Height: 96, Width: width, ItemWidth: itemWidth, Action: "baseline-menu", MatchAnchorWidth: match, Dark: rtl, Rtl: rtl));
    }

    [ParityScenario("static", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}

[ParitySuite("combo-box-menu-surface")]
public sealed class ComboBoxMenuSurfaceCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var action in new[] { "menu-cut", "menu-tonal" })
        foreach (var rtl in new[] { false, true })
        foreach (var dark in new[] { false, true })
            yield return new($"{action}.{(rtl ? "rtl" : "ltr")}.{(dark ? "dark" : "light")}", "Open menu with independent shape, fill, border and elevations",
                new(Items: 2, Height: 96, Width: 216, Action: action, Dark: dark, Rtl: rtl));
    }

    [ParityScenario("static", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}

[ParitySuite("combo-box-menu-width")]
public sealed class ComboBoxMenuWidthCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var match in new[] { true, false })
        foreach (var itemWidth in new[] { 40, 192, 400 })
        foreach (var outlined in new[] { false, true })
            yield return new($"{(outlined ? "outlined" : "filled")}.{(match ? "anchor" : "content")}.item-{itemWidth}",
                "Measure the real menu surface and item under the requested width policy",
                new(Outlined: outlined, Items: 2, Height: 96, Width: 200, MatchAnchorWidth: match, ItemWidth: itemWidth, Action: "width"));
        foreach (var itemWidth in new[] { 40, 192, 400 })
            yield return new($"rtl.content.item-{itemWidth}", "Align content-sized menus to the RTL anchor",
                new(Items: 2, Height: 96, Width: 200, MatchAnchorWidth: false, ItemWidth: itemWidth, Action: "width", Rtl: true));
        foreach (var rtl in new[] { false, true })
            yield return new($"bottom-end.{(rtl ? "rtl" : "ltr")}", "Flip the menu above and align the opposite edge",
                new(Items: 3, Height: 96, Width: 180, MatchAnchorWidth: false, ItemWidth: 400, Action: "width", Rtl: rtl, AtEnd: true));
    }
    [ParityScenario("static", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}

[ParitySuite("combo-box-menu-height")]
public sealed class ComboBoxMenuHeightCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var atEnd in new[] { false, true })
        foreach (var (name, count, cap) in new (string, int, double?)[] { ("long", 12, null), ("short", 2, null), ("limited", 12, 128) })
            yield return new($"{(atEnd ? "above" : "below")}.{name}", "Actual field and menu bounds inside the window",
                new(Outlined: atEnd, Items: count, Height: 96, Width: 200, Action: "height", AtEnd: atEnd, MenuMaxHeight: cap));
    }

    [ParityScenario("static", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}

[ParitySuite("combo-box-menu-motion")]
public sealed class ComboBoxMenuMotionCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var action in new[] { "open-close", "reopen", "interrupt" })
        foreach (var atEnd in new[] { false, true })
            yield return new($"{action}.{(atEnd ? "above-rtl" : "below-ltr")}", "Requested and presented menu during scale and opacity transitions",
                new(Outlined: atEnd, Items: 2, Height: 96, Width: 200, AtEnd: atEnd, Rtl: atEnd, Action: action));
    }

    [ParityScenario("motion", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ComboBoxConfig>();
        await using var host = new AvaloniaHost(writer, 560, 480);
        ComboBoxCases.InstallOverlay(host);
        var scene = new ComboBoxCases.FieldScene(host, config);
        host.Mount(scene.Root);
        host.Frame(-1000);
        host.Frame(0);
        var popup = scene.Box.GetVisualDescendants().OfType<Popup>().Single();
        long nextFrame = 16000;
        void Sample(string id)
        {
            var layer = popup.Child!;
            var presented = popup.IsOpen && layer.IsVisible && layer.IsAttachedToVisualTree();
            var points = new List<ProbePoint> { new("state", "state", null, [
                Measurement.Flag("expanded", scene.Box.IsDropDownOpen), Measurement.Flag("presented", presented)]) };
            if (presented)
                points.Add(new("menu", "menu", null, AvaloniaMeasurements.Geometry(layer, host.Window)
                    .Where(m => m.Name is "box" or "size").ToArray()));
            writer.Submit(host.Snapshot(id, id, points.ToArray()));
        }
        void At(long time, string id, bool? expanded = null)
        {
            while (nextFrame <= time) { host.Frame(nextFrame); nextFrame += 16000; }
            host.AdvanceTo(time);
            if (expanded is { } open)
            {
                scene.Box.IsDropDownOpen = open;
                writer.Record(time, "mutation", id);
                host.Draw();
                host.Frame(time);
            }
            Sample(id);
        }
        Sample("initial");
        At(1000, "open", true);
        At(16000, "first-frame");
        At(64000, "entering");
        var close = config.Action == "interrupt" ? 65000 : 801000;
        if (close == 801000) At(800000, "fully-open");
        At(close, "close", false);
        At(close + 31000, "exiting");
        if (config.Action == "reopen") At(close + 32000, "reopen", true);
        At(close + 95000, "later");
        At(close + 800000, "final");
    }
}

[ParitySuite("combo-box-label-position")]
public sealed class ComboBoxLabelPositionCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var variant in new[] { "inside", "cutout", "above", "always-minimized" })
            yield return new($"{variant}.{(rtl ? "rtl" : "ltr")}", "Expanded center, minimized end and cutout tracking",
                new(Outlined: variant is "cutout" or "always-minimized", Slots: true, Height: 96, Rtl: rtl,
                    ExpandedAlign: "Center", MinimizedAlign: "End", Above: variant == "above",
                    AlwaysMinimized: variant == "always-minimized", Action: variant == "inside" ? "reverse" : "focus"));
    }

    [ParityScenario("changes", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Changes(writer);
}

[ParitySuite("combo-box-affix")]
public sealed class ComboBoxAffixCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
        foreach (var action in new[] { "reverse", "focus", "error", "disable", "narrow" })
            yield return new($"{(outlined ? "outlined" : "filled")}.{action}", "Prefix and suffix layout and opacity",
                new(Outlined: outlined, Slots: true, Height: 96, Rtl: action is "focus" or "narrow",
                    Width: action == "narrow" ? 132 : 280, AlwaysMinimized: action == "error",
                    Affixes: action == "focus" ? "prefix" : action == "disable" ? "suffix" : "both",
                    Action: action));
    }

    [ParityScenario("changes", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Changes(writer);
}

[ParitySuite("combo-box-field-shape")]
public sealed class ComboBoxFieldShapeCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Shapes()
    {
        foreach (var outlined in new[] { false, true })
        foreach (var shape in new[] { "asymmetric", "percent", "round-percent", "offset", "hole" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{(outlined ? "outlined" : "filled")}.{shape}.{(rtl ? "rtl" : "ltr")}",
                "The field shape clips decoration and retains the label opening",
                new(Outlined: outlined, Slots: true, AlwaysMinimized: true, Rtl: rtl, Height: 96, Shape: shape));
    }

    public static IEnumerable<CaseData<ComboBoxConfig>> Changes()
    {
        foreach (var outlined in new[] { false, true })
        foreach (var action in new[] { "shape", "reverse" })
            yield return new($"{(outlined ? "outlined" : "filled")}.{action}", "Replace field shape or reverse a floating label",
                new(Outlined: outlined, Slots: true, Rtl: true, Height: 96, Shape: "asymmetric", Action: action));
    }

    [ParityScenario("static", Data = nameof(Shapes))]
    public Task Static(CaptureWriter writer) => new ComboBoxCases().Static(writer);
    [ParityScenario("changes", Data = nameof(Changes))]
    public Task Dynamic(CaptureWriter writer) => new ComboBoxCases().Changes(writer);
}

[ParitySuite("combo-box-trailing-icon")]
public sealed class ComboBoxTrailingIconCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
        foreach (var trailing in new[] { "none", "custom", "wide" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{(outlined ? "outlined" : "filled")}.{trailing}.{(rtl ? "rtl" : "ltr")}",
                "Optional trailing content and icon slot measurement",
                new(Outlined: outlined, Trailing: trailing, Height: 96, Rtl: rtl, Error: trailing == "custom",
                    Enabled: trailing != "wide", Slots: true));
    }

    [ParityScenario("static", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}

[ParitySuite("combo-box-label-scope")]
public sealed class ComboBoxLabelScopeCases
{
    public static IEnumerable<CaseData<ComboBoxConfig>> Configurations()
    {
        foreach (var outlined in new[] { false, true })
        foreach (var action in new[] { "focus", "reverse", "disable" })
            yield return new($"{(outlined ? "outlined" : "filled")}.{action}", "A custom label draws from the live label scope",
                new(Outlined: outlined, Slots: true, Height: 96, Rtl: action == "reverse", ScopeLabel: true, Action: action));
    }

    [ParityScenario("changes", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ComboBoxCases().Changes(writer);
}
