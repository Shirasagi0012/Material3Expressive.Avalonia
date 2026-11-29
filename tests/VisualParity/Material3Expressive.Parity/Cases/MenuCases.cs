using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record MenuConfig(string Variant = "standard", bool Selected = false, bool Enabled = true,
    bool Dark = false, bool Rtl = false, bool Icon = true, double Width = 200,
    double ContentWidth = 48, double ContentHeight = 16, string Action = "none", bool SelectedIcon = false, bool NativeCheck = false, bool AutoWidth = false, bool ComboItem = false,
    bool Precision = false, bool Trailing = false, string Path = "none", string? Arrangement = null, bool Supporting = false);

[ParitySuite("menu")]
public sealed class MenuCases
{
    public static IEnumerable<CaseData<MenuConfig>> StaticConfigurations()
    {
        // Baseline has no selectable Surface; Vertical has two palette families.
        foreach (var variant in new[] { "baseline", "standard", "vibrant" })
        foreach (var selected in variant == "baseline" ? new[] { false } : new[] { false, true })
        foreach (var enabled in new[] { false, true })
        foreach (var dark in new[] { false, true })
            yield return Data($"static.{variant}.{(selected ? "selected" : "normal")}.{(enabled ? "enabled" : "disabled")}.{(dark ? "dark" : "light")}", new(variant, selected, enabled, dark));
        foreach (var variant in new[] { "baseline", "standard", "vibrant" })
        {
            yield return Data($"layout.{variant}.rtl", new(variant, Rtl: true));
            yield return Data($"layout.{variant}.no-icon", new(variant, Icon: false));
            yield return Data($"layout.{variant}.tall", new(variant, ContentHeight: 40));
            yield return Data($"layout.{variant}.minimum", new(variant, Icon: false, Width: 120, ContentWidth: 8, ContentHeight: 8));
            yield return Data($"layout.{variant}.constrained", new(variant, Width: 80));
        }
    }
    public static IEnumerable<CaseData<MenuConfig>> DynamicConfigurations()
    {
        foreach (var variant in new[] { "baseline", "standard", "vibrant" })
        foreach (var action in new[] { "hover", "press", "disabled-input" })
            yield return Data($"dynamic.{variant}.{action}", new(variant, Enabled: action != "disabled-input", Action: action));
        foreach (var variant in new[] { "standard", "vibrant" })
        foreach (var action in new[] { "selection", "reverse", "theme" })
            yield return Data($"dynamic.{variant}.{action}", new(variant, Action: action));
    }
    private static CaseData<MenuConfig> Data(string id, MenuConfig config) => new(id, id, config);

    public static IEnumerable<CaseData<MenuConfig>> NativeSelectionConfigurations()
    {
        foreach (var variant in new[] { "standard", "vibrant" })
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "selection", "reverse", "icon-enter", "icon-exit" })
            yield return Data($"native-selection.{variant}.{action}.{(rtl ? "rtl" : "ltr")}",
                new(variant, Selected: action == "icon-exit", Rtl: rtl, Icon: false, Action: action, NativeCheck: true));
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "selection", "reverse", "icon-enter", "icon-exit" })
            yield return Data($"native-selection.auto.{action}.{(rtl ? "rtl" : "ltr")}",
                new(Selected: action == "icon-exit", Rtl: rtl, Icon: false, ContentWidth: 144, Action: action, NativeCheck: true, AutoWidth: true));
    }
    [ParityScenario("native-selection", Data = nameof(NativeSelectionConfigurations))]
    public Task NativeSelection(CaptureWriter writer) => Capture(writer, true);

    public static IEnumerable<CaseData<MenuConfig>> NativeCheckConfigurations()
    {
        foreach (var variant in new[] { "baseline", "standard", "vibrant" })
        foreach (var enabled in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var dark in new[] { false, true })
            yield return Data($"native-check.{variant}.{(enabled ? "enabled" : "disabled")}.{(rtl ? "rtl" : "ltr")}.{(dark ? "dark" : "light")}",
                new(variant, Selected: true, Enabled: enabled, Rtl: rtl, Dark: dark, Icon: false, NativeCheck: true));
    }
    [ParityScenario("native-check", Data = nameof(NativeCheckConfigurations))]
    public Task NativeCheck(CaptureWriter writer) => Capture(writer, false);

    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public async Task Static(CaptureWriter writer) => await Capture(writer, false);
    [ParityScenario("dynamic", Data = nameof(DynamicConfigurations))]
    public async Task Dynamic(CaptureWriter writer) => await Capture(writer, true);

    internal static async Task Capture(CaptureWriter writer, bool dynamic, bool independent = false)
    {
        var config = writer.Metadata.ReadConfig<MenuConfig>();
        await using var host = new AvaloniaHost(writer, 320, 160);
        SetColors(host, config.Dark);
        if (config.Rtl) host.Window.FlowDirection = FlowDirection.RightToLeft;
        var marker = new MenuMarker(new Size(config.ContentWidth, config.ContentHeight));
        var clicks = 0;
        Control item;
        Func<bool> selected;
        Action<bool> select;
        var iconSize = config.Variant == "baseline" ? 24 : 20;
        var icon = new MenuMarker(new Size(iconSize, iconSize));
        var selectedIcon = new MenuMarker(new Size(iconSize, iconSize));
        var trailing = new MenuMarker(new Size(20, 20));
        var supporting = new MenuMarker(new Size(72, 28));
        if (independent)
        {
            DropdownMenuItem dropdown = config.Variant == "baseline" ? new DropdownMenuItem()
                : new SelectableDropdownMenuItem { IsSelected = config.Selected };
            dropdown.Content = marker; dropdown.LeadingIcon = config.Icon ? icon : null;
            if (config.Path != "none")
            {
                dropdown.Shape = new CutCornerShape { TopStart = new(20, RelativeUnit.Absolute), TopEnd = new(4, RelativeUnit.Absolute),
                    BottomEnd = new(12, RelativeUnit.Absolute), BottomStart = new(2, RelativeUnit.Absolute) };
                if (config.Path == "rounded") dropdown.Shape = new RoundedCornerShape { TopStart = new(20, RelativeUnit.Absolute), TopEnd = new(4, RelativeUnit.Absolute), BottomEnd = new(12, RelativeUnit.Absolute), BottomStart = new(2, RelativeUnit.Absolute) };
                dropdown.SelectedShape = config.Path is "rounded" or "round-cut" ? new RoundedCornerShape(new RelativeScalar(.35, RelativeUnit.Relative)) : config.Path == "cut" ? new CutCornerShape(new RelativeScalar(.35, RelativeUnit.Relative))
                    : config.Path == "generic" ? new MenuNotchedShape() : null;
            }
            dropdown.TrailingContent = config.Trailing ? trailing : null;
            if (config.SelectedIcon) dropdown.SelectedLeadingIcon = new MenuMarker(new Size(iconSize, iconSize));
            dropdown.Click += (_, _) => clicks++;
            selected = () => dropdown is SelectableDropdownMenuItem { IsSelected: true };
            select = value => ((SelectableDropdownMenuItem)dropdown).IsSelected = value;
            item = dropdown;
        }
        else if (config.ComboItem)
        {
            var comboItem = new ComboBoxItem { Content = marker, IsSelected = config.Selected };
            if (config.Variant == "baseline") comboItem.Theme = (ControlTheme)host.Window.FindResource("MaterialBaselineComboBoxItemTheme")!;
            MenuAppearance.SetLeadingIcon(comboItem, config.Icon ? icon : null);
            MenuAppearance.SetSelectedLeadingIcon(comboItem, config.SelectedIcon ? selectedIcon : null);
            MenuAppearance.SetShowDefaultSelectionIndicator(comboItem, config.NativeCheck);
            MenuAppearance.SetSupportingText(comboItem, config.Supporting ? supporting : null);
            MenuAppearance.SetTrailingContent(comboItem, config.Trailing ? trailing : null);
            if (config.Arrangement is { } arrangement)
                MenuAppearance.SetHorizontalArrangement(comboItem, ChipCases.ResolveArrangement(arrangement));
            selected = () => comboItem.IsSelected;
            select = value => comboItem.IsSelected = value;
            item = comboItem;
        }
        else
        {
            var native = new MenuItem { Header = marker, IsChecked = config.Selected, Icon = config.Icon ? icon : null,
                ToggleType = config.NativeCheck ? MenuItemToggleType.CheckBox : MenuItemToggleType.None,
                Theme = (ControlTheme)host.Window.FindResource(config.Variant == "baseline" ? "MaterialBaselineMenuItemTheme" : "MaterialVerticalMenuItemTheme")! };
            native.Click += (_, _) => clicks++;
            selected = () => native.IsChecked; select = value => native.IsChecked = value;
            item = native;
        }
        if (!independent && config.Path != "none")
        {
            item.SetValue(MenuAppearance.ShapeProperty, new CutCornerShape { TopStart = new(20, RelativeUnit.Absolute), TopEnd = new(4, RelativeUnit.Absolute),
                BottomEnd = new(12, RelativeUnit.Absolute), BottomStart = new(2, RelativeUnit.Absolute) });
            if (config.Path == "rounded") item.SetValue(MenuAppearance.ShapeProperty, new RoundedCornerShape { TopStart = new(20, RelativeUnit.Absolute), TopEnd = new(4, RelativeUnit.Absolute), BottomEnd = new(12, RelativeUnit.Absolute), BottomStart = new(2, RelativeUnit.Absolute) });
            item.SetValue(MenuAppearance.SelectedShapeProperty, config.Path is "rounded" or "round-cut" ? new RoundedCornerShape(new RelativeScalar(.35, RelativeUnit.Relative)) : config.Path == "cut" ? new CutCornerShape(new RelativeScalar(.35, RelativeUnit.Relative))
                : config.Path == "generic" ? new MenuNotchedShape() : null);
        }
        item.IsEnabled = config.Enabled;
        MaterialPrecisionPointer.SetIsEnabled(item, config.Precision);
        MenuAppearance.SetColorStyle(item, config.Variant == "vibrant" ? MenuColorStyle.Vibrant : MenuColorStyle.Standard);
        var allocation = new Grid { Width = config.Width, Children = { item } };
        // The Compose fixture supplies DropdownMenu's ambient content color around the
        // isolated baseline item. Supply that same real theme environment here; standalone
        // DropdownMenuItem intentionally consumes its parent's foreground for the ripple.
        if (independent && config.Variant == "baseline")
            TextElement.SetForeground(allocation, new SolidColorBrush((Color)host.Window.FindResource(Sys.Color.OnSurface)!));
        Control container = allocation;
        if (config.AutoWidth)
        {
            allocation.Children.Clear();
            container = new MenuFlyoutPresenter { Items = { item } };
        }
        host.Mount(CaseDefaults.Center(container)); host.Frame(-1000); host.Frame(0);
        double VisibleTopLeftRadius()
        {
            var surface = item.GetVisualDescendants().OfType<MaterialSurface>()
                .Single(s => config.ComboItem || s.Name == "PART_ItemSurface");
            var corners = surface.EffectiveCornerRadius;
            var transform = surface.TransformToVisual(host.Window) ?? throw new InvalidOperationException("Menu surface is detached");
            return transform.M11 < 0 ? corners.TopRight : corners.TopLeft;
        }
        ProbePoint[] Measure() =>
        [
            new("content", "content", null, AvaloniaMeasurements.Geometry(marker, host.Window).Where(m => m.Name is "box" or "size").ToArray()),
            .. SlotGeometry("supporting", supporting),
            .. SlotGeometry("trailing", trailing),
            .. SlotGeometry("leading", icon),
            .. SlotGeometry("selected-leading", selectedIcon),
            new("item", "item", null,
            [
                Measurement.Flag("selected", selected(), definition: "menu.selected", source: independent ? "SelectableDropdownMenuItem.IsSelected" : config.ComboItem ? "native ComboBoxItem.IsSelected" : "native MenuItem.IsChecked"),
                Measurement.Numeric("clicks", clicks, "count", definition: "menu.click-count"),
                config.Variant == "baseline" ? Measurement.Numeric("cornerRadius", 0, "dip", category: "motion", definition: "menu.item.visible-rounded-corner") :
                    Measurement.Numeric("cornerRadius", VisibleTopLeftRadius(), "dip", category: "motion",
                        definition: "menu.item.visible-rounded-corner", source: "MaterialSurface chrome corner mapped to window coordinates"),
            ])
        ];
        IEnumerable<ProbePoint> SlotGeometry(string id, Control slot)
        {
            if (config.ComboItem && slot.IsAttachedToVisualTree())
                yield return new(id, id, null, AvaloniaMeasurements.Geometry(slot, host.Window).Where(m => m.Name is "box" or "size").ToArray());
        }
        void Sample(string id, bool image = true) => writer.Submit(host.Snapshot(id, id, Measure(), image));
        Sample("initial"); if (!dynamic) return;
        long nextFrame = 16000;
        void Advance(long time) { while (nextFrame <= time) { host.Frame(nextFrame); nextFrame += 16000; } host.AdvanceTo(time); }
        void Times(params long[] times) { foreach (var time in times) { Advance(time); host.Draw(); Sample($"time-{time}", time != 32000); } }
        void Change(long time, string id, Action action) { Advance(time); action(); writer.Record(time, "mutation", id); host.Draw(); host.Frame(time); Sample(id); }
        var center = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), host.Window)!.Value;
        var outside = new Point(8, 8);
        void Event(long time, string action, Point point) { Advance(time); host.Input(action, point); host.Draw(); host.Frame(time); }
        void SetIcon(object? value)
        {
            if (item is DropdownMenuItem dropdown) dropdown.LeadingIcon = value;
            else if (item is ComboBoxItem option) MenuAppearance.SetLeadingIcon(option, value);
            else ((MenuItem)item).Icon = value;
        }
        switch (config.Action)
        {
            case "baseline-slots":
                Change(1000, "add-leading", () => SetIcon(icon));
                Change(17000, "add-tail", () => MenuAppearance.SetTrailingContent((ComboBoxItem)item, trailing));
                Change(33000, "remove-leading", () => SetIcon(null));
                Change(49000, "remove-tail", () => MenuAppearance.SetTrailingContent((ComboBoxItem)item, null));
                break;
            case "option-slots":
                var option = (ComboBoxItem)item;
                Change(1000, "add-support", () => MenuAppearance.SetSupportingText(option, supporting));
                Change(17000, "add-tail", () => MenuAppearance.SetTrailingContent(option, trailing));
                Change(33000, "select", () => select(true)); Times(64000, 160000, 400000);
                Change(401000, "remove-support", () => MenuAppearance.SetSupportingText(option, null));
                Change(417000, "remove-tail", () => MenuAppearance.SetTrailingContent(option, null));
                break;
            case "precision":
                Change(1000, "precision-on", () => MaterialPrecisionPointer.SetIsEnabled(item, true));
                Change(2000, "precision-off", () => MaterialPrecisionPointer.SetIsEnabled(item, false)); break;
            case "icon-enter": case "icon-exit":
                Change(1000, "toggle-selection", () => select(!config.Selected)); Times(16000, 32000, 64000);
                Change(65000, "add-leading", () => SetIcon(icon));
                Times(80000, 96000, 160000, 400000);
                Change(401000, "remove-leading", () => { select(false); SetIcon(null); });
                Times(416000);
                Change(450000, "select-again", () => select(true)); Times(464000, 512000, 800000);
                break;
            case "selection": case "reverse":
                Change(1000, "selected", () => select(true)); Times(16000, 32000, 64000);
                if (config.Action == "reverse") Change(65000, "reversed", () => select(false));
                Times(80000, 160000, 400000); break;
            case "theme":
                Change(1000, "dark", () => SetColors(host, true)); Times(16000, 64000, 400000);
                Change(401000, "light", () => SetColors(host, false)); Times(416000, 480000, 800000); break;
            case "hover":
                Event(1000, "move", center); Sample("hover"); Times(16000, 80000);
                Event(81000, "move", outside); Sample("exit"); Times(96000, 240000, 400000); break;
            default:
                Event(1000, "move", center); Event(2000, "down", center); Sample("press"); Times(16000, 32000, 64000, 160000);
                Event(161000, "up", center); Sample("release"); Times(176000, 240000, 400000); break;
        }
    }
    internal static void SetColors(AvaloniaHost host, bool dark)
    {
        CaseDefaults.SetThemeColors(host, dark);
        host.Window.Resources[Sys.Color.Tertiary] = Color.Parse(dark ? "#EFB8C8" : "#7D5260");
        host.Window.Resources[Sys.Color.OnTertiary] = Color.Parse(dark ? "#492532" : "#FFFFFF");
        host.Window.Resources[Sys.Color.TertiaryContainer] = Color.Parse(dark ? "#633B48" : "#FFD8E4");
        host.Window.Resources[Sys.Color.OnTertiaryContainer] = Color.Parse(dark ? "#FFD8E4" : "#31111D");
        host.Window.Resources[Sys.Color.SurfaceContainer] = Color.Parse(dark ? "#211F26" : "#F3EDF7");
    }
    private sealed class MenuNotchedShape : MaterialShape
    {
        public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density)
        {
            var path = new PathGeometry(); using var context = path.Open();
            context.BeginFigure(default, true); context.LineTo(new(size.Width, 0));
            context.LineTo(new(size.Width - 12, size.Height / 2)); context.LineTo(new(size.Width, size.Height));
            context.LineTo(new(0, size.Height)); context.EndFigure(true); return path;
        }
    }
    private sealed class MenuMarker(Size desiredSize) : Control
    {
        static MenuMarker() => AffectsRender<MenuMarker>(TextElement.ForegroundProperty);
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(desiredSize.Width, availableSize.Width), Math.Min(desiredSize.Height, availableSize.Height));
        public override void Render(DrawingContext context)
        {
            if (TextElement.GetForeground(this) is { } brush) context.FillRectangle(brush, new Rect(Bounds.Size));
        }
    }
}

