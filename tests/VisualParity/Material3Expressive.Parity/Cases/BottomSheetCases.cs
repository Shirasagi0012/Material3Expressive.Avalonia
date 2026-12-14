using System.Globalization;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Sys = Material3Expressive.Tokens.MaterialTokens.Sys;

namespace Material3Expressive.Parity;

public sealed record BottomSheetConfig(string Initial = "Expanded", double ContentHeight = 320, bool Handle = true,
    bool Partial = true, bool Dark = false, bool Rtl = false, bool Insets = false, bool Gestures = true, bool Veto = false,
    double MaxWidth = 640, string Action = "none", bool Scaffold = false, double Peek = 56,
    bool Modal = false, bool Outside = true, bool Scrim = true, string Shape = "default", bool Legacy = false,
    bool Window = false, bool ParentInsets = false);

[ParitySuite("bottom-sheet")]
public sealed class BottomSheetCases
{
    public static IEnumerable<CaseData<BottomSheetConfig>> StaticConfigurations()
    {
        foreach (var kind in new[] { "plain", "modal", "scaffold" })
        foreach (var shape in new[] { "cut", "round-percent" })
        foreach (var rtl in new[] { false, true })
        foreach (var partial in new[] { false, true })
            yield return Data($"static.shape.{kind}.{shape}.{(rtl ? "rtl" : "ltr")}.{(partial ? "partial" : "expanded")}",
                new(Initial: partial ? "PartiallyExpanded" : "Expanded", Modal: kind == "modal", Scaffold: kind == "scaffold", Shape: shape, Rtl: rtl));

        foreach (var initial in new[] { "Expanded", "PartiallyExpanded" })
        foreach (var height in new[] { 80d, 320d })
        foreach (var handle in new[] { false, true })
        foreach (var dark in new[] { false, true })
            yield return Data($"static.modal.{initial.ToLowerInvariant()}.{height}.{(handle ? "handle" : "plain")}.{(dark ? "dark" : "light")}", new(Initial: initial, ContentHeight: height, Handle: handle, Dark: dark, Modal: true));
        yield return Data("static.window.modal", new(Window: true, Modal: true));
        yield return Data("static.window.standard", new(Window: true));
        yield return Data("static.window.scaffold", new(Window: true, Scaffold: true));
        yield return Data("static.window.parent-modal", new(Window: true, Modal: true, ParentInsets: true, Rtl: true));
        yield return Data("static.window.parent-standard", new(Window: true, ParentInsets: true));
        yield return Data("static.insets.parent-rtl", new(Insets: true, ParentInsets: true, Rtl: true));
        yield return Data("static.modal.insets", new(Insets: true, Modal: true));
        yield return Data("static.modal.rtl-insets", new(Insets: true, Rtl: true, Modal: true));
        yield return Data("static.modal.narrow", new(MaxWidth: 360, Modal: true));
        yield return Data("static.modal.no-scrim", new(Scrim: false, Modal: true));
        foreach (var initial in Enum.GetNames<SheetValue>())
        foreach (var height in new[] { 80d, 320d })
            yield return Data($"static.{initial.ToLowerInvariant()}.{height}", new(Initial: initial, ContentHeight: height));
        yield return Data("static.no-handle", new(Handle: false));
        yield return Data("static.no-partial", new(Partial: false));
        yield return Data("static.dark", new(Dark: true));
        yield return Data("static.insets", new(Insets: true));
        yield return Data("static.rtl-insets", new(Rtl: true, Insets: true));
        yield return Data("static.narrow", new(MaxWidth: 360));
        yield return Data("static.empty", new(ContentHeight: 0, Handle: false));
        foreach (var initial in new[] { "Expanded", "PartiallyExpanded" })
        foreach (var peek in new[] { 0d, 56d, 100d })
            yield return Data($"static.scaffold.{initial.ToLowerInvariant()}.peek-{peek}", new(Initial: initial, Scaffold: true, Peek: peek));
        yield return Data("static.scaffold.equal-peek", new(Initial: "PartiallyExpanded", ContentHeight: 8, Scaffold: true));
        yield return Data("static.scaffold.empty", new(Initial: "PartiallyExpanded", ContentHeight: 0, Handle: false, Scaffold: true));
        yield return Data("static.scaffold.rtl", new(Initial: "PartiallyExpanded", Rtl: true, Scaffold: true));
    }
    public static IEnumerable<CaseData<BottomSheetConfig>> DynamicConfigurations()
    {
        foreach (var kind in new[] { "plain", "modal", "scaffold" })
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "expand", "drag-up", "shape-change" })
            yield return Data($"dynamic.shape.{kind}.{action}.{(rtl ? "rtl" : "ltr")}",
                new(Initial: "PartiallyExpanded", Modal: kind == "modal", Scaffold: kind == "scaffold", Shape: "cut", Rtl: rtl, Action: action));

        foreach (var action in new[] { "auto-show", "expand", "hide", "reverse", "outside", "outside-veto", "outside-disabled", "escape-expanded", "escape-partial", "escape-veto", "escape-disabled", "drag-dismiss" })
            yield return Data($"dynamic.modal.{action}", new(Initial: action is "auto-show" or "reverse" ? "Hidden" : action == "escape-expanded" ? "Expanded" : "PartiallyExpanded",
                Veto: action.EndsWith("veto"), Outside: action != "outside-disabled", Modal: true, Action: action));
        yield return Data("dynamic.modal.auto-show-no-partial", new(Initial: "Hidden", Partial: false, Modal: true, Action: "auto-show"));
        foreach (var action in new[] { "show", "expand", "hide", "partial", "reverse", "resize", "grow", "veto", "drag-down", "drag-up", "drag-return", "drag-fast", "drag-disabled", "disable-during-drag", "handle" })
            yield return Data($"dynamic.{action}", new(Initial: action is "show" or "reverse" or "resize" ? "Hidden" : action is "expand" or "grow" or "drag-up" or "handle" ? "PartiallyExpanded" : "Expanded",
                ContentHeight: action == "grow" ? 80 : 320, Veto: action == "veto", Gestures: action != "drag-disabled", Action: action));
        foreach (var action in new[] { "drag-dismiss", "drag-floor-fast", "drag-veto", "handle-disabled", "escape-partial" })
            yield return Data($"dynamic.{action}", new(Initial: "PartiallyExpanded", Veto: action == "drag-veto", Gestures: action != "handle-disabled", Action: action));
        yield return Data("dynamic.escape-expanded", new(Action: "escape-expanded"));
        yield return Data("dynamic.escape-disabled", new(Action: "escape-disabled"));
        foreach (var action in new[] { "expand", "partial", "peek-change", "drag-down", "handle" })
            yield return Data($"dynamic.scaffold.{action}", new(Initial: action is "expand" or "handle" ? "PartiallyExpanded" : "Expanded", Scaffold: true, Action: action));
        yield return Data("dynamic.scaffold.zero-peek-hidden", new(Initial: "PartiallyExpanded", Scaffold: true, Peek: 0, Action: "zero-peek-hidden"));
    }
    private static CaseData<BottomSheetConfig> Data(string id, BottomSheetConfig c) => new(id, id.Replace('.', ' '), c);
    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public async Task Static(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<BottomSheetConfig>(); await using var host = new AvaloniaHost(writer, 720, 480);
        var scene = new Scene(host, c);
        var previousCulture = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US"); host.Mount(scene.Root); host.Frame(-1000); host.Frame(0); }
        finally { CultureInfo.CurrentUICulture = previousCulture; }
        writer.Submit(host.Snapshot("initial", "initial", scene.Measure()));
    }
    [ParityScenario("behavior", Data = nameof(DynamicConfigurations))]
    public async Task Behavior(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<BottomSheetConfig>(); await using var host = new AvaloniaHost(writer, 720, 480);
        var scene = new Scene(host, c);
        var previousCulture = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US"); host.Mount(scene.Root); host.Frame(-1000); host.Frame(0); }
        finally { CultureInfo.CurrentUICulture = previousCulture; }
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, scene.Measure()));
        void Times(params long[] times) { foreach (var t in times) { host.AdvanceWithFrames(t); host.Draw(); Sample($"time-{t}"); } }
        void Mutate(long t, string id, Action action, bool sample = true) { host.AdvanceWithFrames(t); action(); writer.Record(t, "mutation", id); host.Draw(); if (sample) Sample(id); }
        void Input(long t, string action, Point p) { host.AdvanceWithFrames(t); scene.Input(action, p); host.Draw(); }
        Sample("initial");
        if (c.Action == "back-progress")
        {
            void Progress(float value)
            {
                if (scene.Modal is { } modal) modal.TryUpdateBackProgress(value);
                else scene.Sheet.TryUpdateBackProgress(value);
            }
            Mutate(1000, "begin", () => Progress(0), false);
            Mutate(17000, "quarter", () => Progress(.25f), false);
            Times(32000);
            Mutate(33000, "full", () => Progress(1), false);
            Times(48000);
            Mutate(49000, "cancel", () => _ = scene.Modal?.CancelBackProgressAsync() ?? scene.Sheet.CancelBackProgressAsync(), false);
            Times(64000, 96000, 160000, 400000);
            Mutate(401000, "restart", () => Progress(0), false);
            Mutate(417000, "half", () => Progress(.5f), false);
            Times(432000);
            Mutate(433000, "complete", () => _ = scene.Modal?.CompleteBackProgressAsync() ?? scene.Sheet.CompleteBackProgressAsync(), false);
            Times(448000, 496000, 624000, 1008000);
        }
        else if (c.Action.StartsWith("semantics-"))
        {
            Mutate(1000, "semantic-action", () =>
            {
                var handle = scene.Sheet.GetVisualDescendants().OfType<BottomSheetHandle>().Single();
                var value = c.Action.Contains("expand") ? SheetValue.Expanded : c.Action.Contains("collapse") ? SheetValue.PartiallyExpanded : SheetValue.Hidden;
                var action = ControlAutomationPeer.CreatePeerForElement(handle).GetChildren().SingleOrDefault(p => p.GetAutomationId() == "BottomSheet." + value);
                if (action is IInvokeProvider invoke) invoke.Invoke();
            }, false);
            Times(16000, 64000, 192000, 416000, 800000);
        }
        else if (c.Action == "shape-change")
        {
            Mutate(1000, "shape-round", () => scene.SetShape("round-percent"), false); Times(16000);
            Mutate(17000, "shape-default", () => scene.SetShape("default"), false); Times(32000);
        }
        else if (c.Action == "auto-show") Times(16000, 64000, 96000, 192000, 416000, 800000);
        else if (c.Action.StartsWith("outside"))
        {
            Input(1000, "move", new Point(10, 10)); Input(2000, "down", new Point(10, 10));
            Input(18000, "up", new Point(10, 10)); Times(32000, 96000, 192000, 416000, 800000);
        }
        else if (c.Action == "zero-peek-hidden")
        {
            Mutate(1000, "settle-hidden", () => { _ = scene.Scaffold!.OnPostFlingAsync(0); }, false); Times(16000);
            Mutate(17000, "restore-peek", () => scene.Scaffold!.SheetPeekHeight = 56, false); Times(32000);
            Mutate(33000, "show", () => { _ = scene.Sheet.State.ShowAsync(); }); Times(48000, 96000, 192000, 416000, 800000);
        }
        else if (c.Action.StartsWith("drag") || c.Action == "disable-during-drag")
        {
            var origin = new Point(300, c.Initial == "Expanded" ? 200 : 320);
            Input(1000, "move", origin); Input(2000, "down", origin); Sample("drag-down");
            var sign = c.Action == "drag-up" ? -1 : 1;
            Input(18000, "move", origin + new Vector(0, 32 * sign)); Sample("drag-start");
            var end = origin + new Vector(0, (c.Action == "drag-return" ? 40 : 150) * sign);
            Input(34000, "move", end); Sample("drag-move");
            if (c.Action == "disable-during-drag") Mutate(35000, "disable", () => scene.Sheet.GesturesEnabled = false, false);
            Input(c.Action.EndsWith("fast") ? 35000 : 100000, "up", end); Sample("drag-up");
            Times(112000, 160000, 256000, 416000, 800000);
        }
        else if (c.Action.StartsWith("escape"))
        {
            Mutate(1000, "escape-down", () => host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null));
            Mutate(2000, "escape-up", () => host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null));
            Times(16000, 64000, 192000, 416000, 800000);
        }
        else if (c.Action.StartsWith("handle"))
        {
            var handlePoint = new Point(360, c.Scaffold ? 480 - c.Peek + 24 : 264);
            Input(1000, "move", handlePoint); Input(2000, "down", handlePoint);
            Input(18000, "up", handlePoint); Times(32000, 96000, 192000, 416000, 800000);
        }
        else
        {
            Mutate(1000, "state-change", () =>
            {
                if (c.Action == "grow") scene.Content.Height = 320;
                else _ = c.Action switch { "hide" or "veto" => scene.Sheet.State.HideAsync(), "partial" or "peek-change" => scene.Sheet.State.PartialExpandAsync(), "expand" => scene.Sheet.State.ExpandAsync(), _ => scene.Sheet.State.ShowAsync() };
            }, c.Action != "grow");
            Times(16000, 64000, 96000);
            if (c.Action == "reverse") Mutate(97000, "reverse", () => { _ = scene.Sheet.State.HideAsync(); });
            if (c.Action == "resize") Mutate(97000, "resize", () => scene.Content.Height = 80, false);
            if (c.Action == "peek-change") Mutate(97000, "peek-change", () => scene.Scaffold!.SheetPeekHeight = 100, false);
            Times(192000, 320000, 416000, 800000);
        }
    }
    internal static MaterialShape? ResolveShape(string name) => name switch
    {
        "cut" => new CutCornerShape { TopStart = new(36, RelativeUnit.Absolute), TopEnd = new(12, RelativeUnit.Absolute), BottomEnd = new(24, RelativeUnit.Absolute), BottomStart = new(0, RelativeUnit.Absolute) },
        "round-percent" => new RoundedCornerShape { TopStart = new(.25, RelativeUnit.Relative), TopEnd = new(.08, RelativeUnit.Relative), BottomEnd = new(.15, RelativeUnit.Relative) },
        _ => null
    };
    private sealed class Scene
    {
        private readonly AvaloniaHost _host; private int _dismissals;
        private readonly BottomSheet? _sheet;
        private readonly bool _observeInsets;
        public BottomSheet Sheet => _sheet ?? Modal?.PresentedSheet ?? Scaffold!.GetVisualDescendants().OfType<BottomSheet>().Single();
        public ModalBottomSheet? Modal { get; }
        public BottomSheetScaffold? Scaffold { get; }
        private readonly Border _body = new() { Background = Brush.Parse("#F3EDF7") };
        private readonly Border _top = new() { Height = 56, Background = Brush.Parse("#E8DEF8") };
        private readonly Border _snack = new() { Width = 120, Height = 32, Background = Brush.Parse("#993344") };
        public Border Content { get; } public Control Root { get; }
        public Scene(AvaloniaHost host, BottomSheetConfig c)
        {
            _host = host; CaseDefaults.SetThemeColors(host, c.Dark);
            _observeInsets = c.Window || c.ParentInsets;
            if (c.Window)
            {
                MaterialWindowInsets.SetSystemBarsOverride(host.Window, new(13, 7, 5, 11));
                MaterialWindowInsets.SetSoftwareKeyboardOverride(host.Window, new(0, 0, 0, 80));
            }
            CaseDefaults.SetColorRoles(host, c.Dark, Sys.Color.InverseSurface, Sys.Color.InverseOnSurface);
            // Compose size(24.dp) obeys the zero-height Box's maximum constraint. Avalonia's
            // explicit child Height can overflow its Border, so give the marker the same bound.
            Content = new Border { Height = c.ContentHeight, Background = Brush.Parse("#336699"), Child = new Border { Width = 24, Height = Math.Min(24, c.ContentHeight), Background = Brush.Parse("#FFD166"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top } };
            var initial = Enum.Parse<SheetValue>(c.Initial);
            bool Confirm(SheetValue value) => !c.Veto || value != SheetValue.Hidden;
            var state = c.Legacy
                ? SheetState.CreateLegacy(!c.Partial, initial, c.Scaffold, Confirm)
                : new SheetState(initial, c.Scaffold ? [SheetValue.PartiallyExpanded, SheetValue.Expanded] :
                    c.Partial ? null : [SheetValue.Hidden, SheetValue.Expanded], Confirm);
            if (c.Modal)
            {
                Modal = new ModalBottomSheet { IsOpen = true, State = state,
                    Content = Content, SheetMaxWidth = c.MaxWidth, GesturesEnabled = c.Gestures,
                    ShouldDismissOnBackPress = c.Action != "escape-disabled", ShouldDismissOnClickOutside = c.Outside };
                if (!c.Handle) Modal.DragHandle = null;
                if (c.Insets) Modal.WindowInsets = new Thickness(13, 7, 5, 11);
                if (!c.Scrim) Modal.ScrimColor = null;
                Modal.DismissRequested += (_, _) => _dismissals++;
            }
            else if (c.Scaffold)
            {
                Scaffold = new BottomSheetScaffold { State = new(state, new SnackbarHostState()),
                    SheetContent = Content, SheetPeekHeight = c.Peek, SheetMaxWidth = c.MaxWidth, SheetSwipeEnabled = c.Gestures, TopBar = _top, Content = _body, SnackbarHost = _snack };
                if (!c.Handle) Scaffold.SheetDragHandle = null;
            }
            else
            {
                _sheet = new BottomSheet { State = state, Content = Content, SheetMaxWidth = c.MaxWidth, GesturesEnabled = c.Gestures };
                Sheet.BackHandlerEnabled = c.Action != "escape-disabled";
                if (!c.Handle) Sheet.DragHandle = null;
                if (c.Insets) Sheet.WindowInsets = new Thickness(13, 7, 5, 11);
                Sheet.DismissRequested += (_, _) => _dismissals++;
            }
            SetShape(c.Shape);
            Root = new Border { Background = Brushes.White, Child = (Control?)Modal ?? (Control?)Scaffold ?? Sheet, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            if (c.ParentInsets) MaterialWindowInsets.SetConsumePadding(Root, new(8, 3, 2, 6));
        }
        public void SetShape(string name)
        {
            var shape = ResolveShape(name);
            if (Modal is not null) Modal.Shape = shape;
            else if (Scaffold is not null) Scaffold.SheetShape = shape;
            else Sheet.Shape = shape;
        }
        public void Input(string action, Point p) => _host.Input(action, p);
        public ProbePoint[] Measure()
        {
            Measurement[] Geometry(Control control) => AvaloniaMeasurements.Geometry(control, _host.Window).Where(m => m.Name is "box" or "size").ToArray();
            var state = Sheet.State; var surface = Sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
            var points = new List<ProbePoint> { new("state", "state", null, [
                Measurement.Text("currentValue", state.CurrentValue.ToString(), definition: "sheet.current-value"),
                Measurement.Text("targetValue", state.TargetValue.ToString(), definition: "sheet.target-value"),
                Measurement.Flag("visible", state.IsVisible, definition: "sheet.visible"),
                Measurement.Flag("animating", state.IsAnimationRunning, definition: "sheet.animating"),
                Measurement.Flag("hasPartial", state.HasPartiallyExpandedState, definition: "sheet.has-partial"),
                Measurement.Numeric("offset", state.CurrentOffset, "dip", "local", "motion", "sheet.offset", "SheetState.requireOffset / density"),
                Measurement.Numeric("dismissals", _dismissals, "count", definition: "sheet.dismissals")]),
                new("sheet", "sheet", null, Geometry(surface)), new("content", "content", "sheet", Geometry(Content)) };
            if (_observeInsets)
            {
                var total = Content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty);
                points.Add(new("consumption", "consumption", "content", [Measurement.Vector("insets", "rect",
                    [total.Left, total.Top, total.Right, total.Bottom], "dip", "physical", "properties", "window-insets.consumed",
                    "MaterialWindowInsets.ConsumedPadding", ["left", "top", "right", "bottom"])]));
            }
            if (Scaffold is not null) points.AddRange([new("body", "body", null, Geometry(_body)), new("top", "top", null, Geometry(_top)), new("snackbar", "snackbar", null, Geometry(_snack)),
                new("padding", "padding", null, [Measurement.Numeric("bottom", Scaffold.ContentPadding.Bottom, "dip", definition: "sheet.body-bottom-padding")])]);
            return points.ToArray();
        }
    }
}
