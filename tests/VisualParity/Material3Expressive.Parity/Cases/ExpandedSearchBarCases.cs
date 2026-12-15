using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Overlays;
using ComposeAnimation.Runtime;
using Avalonia.Animation.Easings;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record ExpandedSearchBarConfig(bool Expanded = true, bool Dark = false, bool Rtl = false,
    int HostWidth = 420, int HostHeight = 600, double ContentHeight = 40, double InputWidth = 360,
    double InputHeight = 56, bool Custom = false, string Action = "none", string Motion = "default", bool Anchor = true,
    double TonalElevation = 0, double ShadowElevation = 0, bool Gap = false, bool NoScrim = false, bool FullScreen = false, bool Insets = false, bool Contained = false, bool FilledInput = false, bool AppBar = false, string Shape = "none", string DropdownShape = "none", bool StableShapeDefaults = false,
    bool DismissOnEscape = true, bool DismissOnPointerOutside = true, bool EnableDismissalAfterAttempt = false, bool ClippingEnabled = false, int AnchorTop = 24, bool PlatformWidth = false, bool ConsumeOutside = true, string? Query = null, bool PopupFirst = false);

[ParitySuite("expanded-search-bar")]
public sealed class ExpandedSearchBarCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var expanded in new[] { false, true })
        foreach (var dark in new[] { false, true })
        foreach (var rtl in new[] { false, true })
            yield return new($"static.{(expanded ? "expanded" : "collapsed")}.{(dark ? "dark" : "light")}.{(rtl ? "rtl" : "ltr")}", "search surface and anchored popup", new(expanded, dark, rtl));
        yield return new("dynamic.popup-focus", "Keyboard routing, live focusability and escape",
            new(Action: "popup-focus", ConsumeOutside: false));
        yield return new("static.tall-results", "whole popup window maximum", new(ContentHeight: 700));
        yield return new("static.small-window", "height minimum constrained to maximum", new(HostWidth: 240, HostHeight: 240, ContentHeight: 700));
        yield return new("static.input-size", "custom input intrinsic size", new(InputWidth: 280, InputHeight: 72));
        yield return new("static.real-placeholder", "Expanded popup with a shared empty editor", new(Query: ""));
        yield return new("static.custom", "custom surface and divider", new(Custom: true));
        yield return new("static.no-anchor", "expanded popup without a collapsed anchor", new(Anchor: false));
        yield return new("static.zero-width", "a zero-width anchor is distinct from no anchor", new(InputWidth: 0));
        yield return new("static.elevation", "custom tonal and shadow elevation", new(TonalElevation: 3, ShadowElevation: 3));
        foreach (var motion in new[] { "tween", "overshoot", "content" })
            yield return new($"dynamic.motion-{motion}", "independent progress and content animation specifications", new(Expanded: false, Action: "open-close", Motion: motion));
        foreach (var action in new[] { "open-close", "reverse", "snap", "anchor", "content", "escape", "outside" })
            yield return new($"dynamic.{action}", "state progress, lifecycle and desktop dismissal", new(Expanded: action is "anchor" or "escape" or "outside", Action: action));
        yield return new("dynamic.remove-anchor", "remaining popup retains the application-owned state", new(Expanded: false, Action: "remove-anchor"));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<ExpandedSearchBarConfig>();
        await using var host = new AvaloniaHost(writer, c.HostWidth, c.HostHeight);
        if (c.Action is "system-bars" or "safe-drawing")
        {
            MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(18.25, 24.75, 21.25, 12));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(host.Window, new Thickness(0, 0, 0, 225));
        }
        CaseDefaults.SetThemeColors(host, c.Dark);
        CaseDefaults.SetColorRoles(host, c.Dark, Sys.Color.SurfaceContainerHigh, Sys.Color.Outline);
        if (c.AppBar) CaseDefaults.SetColorRoles(host, c.Dark, Sys.Color.Surface);
        var initial = c.Expanded ? SearchBarValue.Expanded : SearchBarValue.Collapsed;
        var state = c.Motion switch
        {
            "gap-default" => SearchBarState.CreateWithGap(initial),
            "tween" => new SearchBarState(initial, new TweenSpec<float>(TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(50), new LinearEasing()),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(300), easing: new LinearEasing()),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(100), new LinearEasing()),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(150), easing: new LinearEasing())),
            "overshoot" => new SearchBarState(initial, new SpringSpec<float>(.4f, 120f), new SpringSpec<float>(.4f, 120f)),
            "content" => new SearchBarState(initial, new SnapSpec<float>(), new SnapSpec<float>(),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(1000), easing: new LinearEasing()),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(1000), easing: new LinearEasing())),
            _ => c.Contained ? SearchBarState.CreateContained(initial) : new SearchBarState(initial)
        };
        var query = c.Query is null ? null : new TextFieldState(c.Query);
        Control Field(bool expanded) => query is null
            ? new InputMarker { PreferredWidth = c.InputWidth, PreferredHeight = c.InputHeight, Filled = expanded && c.FilledInput }
            : new SearchBarInputField { State = state, EditingState = query, PlaceholderText = "Search", FontFamily = new FontFamily("fonts:Roboto#Roboto") };
        var collapsed = Field(false);
        var input = Field(true);
        var results = new ResultsMarker { PreferredHeight = c.ContentHeight };
        var bar = new SearchBar { State = state, Content = collapsed, Margin = new(16, c.AnchorTop, 0, 0) };
        AppBarWithSearch? appBar = null;
        if (c.AppBar)
        {
            bar.Content = null;
            appBar = new AppBarWithSearch
            {
                State = state, InputField = collapsed, Margin = new(16, 24, 0, 0),
                NavigationIcon = new Border { Width = 48, Height = 48, Background = Brushes.Red }
            };
            appBar.Items.Add(new Border { Width = 48, Height = 48, Background = Brushes.Red });
        }
        ExpandedDockedSearchBar popup = c.Contained ? new ExpandedFullScreenContainedSearchBar() : c.FullScreen ? new ExpandedFullScreenSearchBar() : c.Gap ? new ExpandedDockedSearchBarWithGap() : new ExpandedDockedSearchBar();
        if (c.Shape != "none")
        {
            bar.Shape = popup.Shape = MaterialShapeCases.CreateShape(c.Shape);
            if (appBar is not null) appBar.Shape = bar.Shape;
        }
        if (c.DropdownShape != "none" && popup is ExpandedDockedSearchBarWithGap shapedGap)
            shapedGap.DropdownShape = MaterialShapeCases.CreateShape(c.DropdownShape);
        popup.State = state; popup.InputField = input; popup.Content = results;
        if (popup is ExpandedFullScreenSearchBar fullScreen) fullScreen.DismissOnEscape = c.DismissOnEscape;
        var rootKeys = 0;
        var popupKeys = 0;
        if (c.Action == "popup-focus")
        {
            popup.IsPopupFocusable = false;
            collapsed.Focusable = input.Focusable = true;
            collapsed.FocusAdorner = input.FocusAdorner = null;
            collapsed.KeyDown += (_, e) => { if (e.Key == Key.A) { rootKeys++; e.Handled = true; } };
            input.KeyDown += (_, e) => { if (e.Key == Key.A) { popupKeys++; e.Handled = true; } };
        }
        popup.UsePlatformDefaultWidth = c.PlatformWidth;
        popup.ConsumePointerInputOutside = c.ConsumeOutside;
        popup.ClippingEnabled = c.ClippingEnabled;
        popup.DismissOnPointerOutside = c.DismissOnPointerOutside;
        if (popup is ExpandedFullScreenSearchBar full && c.Insets) full.WindowInsets = new(12, 20, 24, 16);
        if (popup is ExpandedDockedSearchBarWithGap gap)
        {
            if (c.NoScrim) gap.DropdownScrimColor = Colors.Transparent;
            if (c.Custom) { gap.DropdownGapSize = 8; gap.DropdownCornerRadius = new(4); gap.DropdownScrimColor = Color.Parse("#400000FF"); }
        }
        bar.TonalElevation = popup.TonalElevation = c.TonalElevation;
        bar.ShadowElevation = popup.ShadowElevation = c.ShadowElevation;
        var root = new Grid { FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        if (c.Action is "parent-consumption" or "safe-drawing")
            MaterialWindowInsets.SetConsumeInsets(root, new Thickness(4, 8, 6, 10));
        // Core's surrounding Box has LocalContentColor's Black default (it is not a Surface).
        // A themed Avalonia Window supplies OnSurface; make the fixture's ambient scope explicit.
        root.SetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty, Brushes.Black);
        var presses = 0;
        var releases = 0;
        var clicks = 0;
        var wheels = 0;
        if (c.Action is "outside-consumption" or "outside-wheel")
        {
            var target = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                Template = new Avalonia.Controls.Templates.FuncControlTemplate<Button>((_, _) => new Border { Background = Brushes.Transparent })
            };
            target.AddHandler(InputElement.PointerPressedEvent, (_, _) => presses++, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
            target.AddHandler(InputElement.PointerReleasedEvent, (_, _) => releases++, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
            target.PointerWheelChanged += (_, _) => wheels++;
            target.Click += (_, _) => clicks++;
            root.Children.Add(target);
        }
        if (c.PopupFirst) root.Children.Add(popup);
        if (c.Anchor) root.Children.Add(appBar is not null ? appBar : bar);
        if (!c.PopupFirst) root.Children.Add(popup);
        if (c.Custom)
        {
            bar.Background = popup.Background = Brushes.Yellow;
            bar.CornerRadius = popup.CornerRadius = new(12);
            popup.DividerColor = Colors.Red;
        }
        host.Mount(root); host.Frame(-1000); host.Frame(0);
        if (appBar is not null) bar = appBar.CollapsedBar!;
        if (c.Action == "popup-focus") collapsed.Focus();
        void Sample(string id)
        {
            var points = new List<ProbePoint> { new("state", "search-state", null, [
                Measurement.Numeric("progress", state.Progress, "fraction", definition: "search-state.progress"),
                Measurement.Numeric("content-progress", state.ContentProgress, "fraction", definition: "search-state.content-progress"),
                Measurement.Text("current", state.CurrentValue.ToString(), definition: "search-state.current"),
                Measurement.Text("target", state.TargetValue.ToString(), definition: "search-state.target"),
                Measurement.Flag("animating", state.IsAnimating, definition: "search-state.animating"),
                Measurement.Flag("presented", popup.IsPresented, definition: "search-state.presented")]),
                new("bar", "collapsed-search-bar", "state", bar.IsAttachedToVisualTree() ? AvaloniaMeasurements.Geometry(bar, host.Window).ToArray() : []) };
            if (appBar is not null)
                points.Add(new("app-bar-state", "search-app-bar-state", "state", [
                    Measurement.Flag("full-screen", state.ExpandsToFullScreen),
                    Measurement.Flag("search-visible", state.IsCollapsedBarVisible, definition: "search.visibility.requested",
                        source: "AppBarWithSearch visibility expression"),
                    Measurement.Numeric("search-layer-alpha", bar.Opacity, "ratio", category: "motion",
                        definition: "search.visibility.layer-alpha", source: "SearchBar.Opacity")]));
            if (popup.IsPresented)
            {
                points.Add(new("popup", "expanded-search-bar", "state", AvaloniaMeasurements.Geometry(popup.PresentationLayout!, host.Window).ToArray()));
                points.Add(new("input", "input-slot", "popup", AvaloniaMeasurements.Geometry(input, host.Window).ToArray()));
                if (!c.Gap || results.IsAttachedToVisualTree())
                    points.Add(new("results", "results-slot", "popup", AvaloniaMeasurements.Geometry(results, host.Window).ToArray()));
            }
            if (c.Action == "popup-focus")
                points.Add(new("keyboard", "key-down", null,
                    [Measurement.Numeric("root", rootKeys, "count"), Measurement.Numeric("popup", popupKeys, "count")]));
            if (c.Action == "outside-consumption")
                points.Add(new("behind", "button", null, [Measurement.Numeric("presses", presses, "count"),
                    Measurement.Numeric("releases", releases, "count"), Measurement.Numeric("clicks", clicks, "count")]));
            if (c.Action == "outside-wheel") points.Add(new("behind", "button", null, [Measurement.Numeric("wheel", wheels, "count")]));
            writer.Submit(host.Snapshot(id, id, points.ToArray()));
        }
        void Change(long time, string id, Action action) { host.AdvanceWithFrames(time); action(); writer.Record(time, "mutation", id); host.Draw(); Sample(id); }
        void At(params long[] times) { foreach (var time in times) { host.AdvanceWithFrames(time); host.Draw(); Sample($"time-{time}"); } }
        Sample("initial");
        if (c.Action == "none") return;
        if (c.Action == "popup-focus")
        {
            void Send(Key key = Key.A)
            {
                var physical = key == Key.A ? PhysicalKey.A : PhysicalKey.Escape;
                host.Window.KeyPress(key, 0, physical, null);
                host.Window.KeyRelease(key, 0, physical, null);
            }
            Change(1000, "root", () => Send());
            Change(17000, "enable", () => { popup.IsPopupFocusable = true; Send(); });
            Change(33000, "popup", () => Send());
            Change(49000, "disable", () => { popup.IsPopupFocusable = false; Send(); });
            Change(65000, "root-again", () => Send());
            Change(81000, "escape", () => Send(Key.Escape));
            At(96000, 800000);
            return;
        }
        if (c.Action == "back-layout")
        {
            OverlayBackGesture Begin() => OverlayBackGesture.TryBegin(host.Window, out var gesture)
                ? gesture : throw new InvalidOperationException("Expected a full-screen search back target.");
            void Step(long time, string id, Action dispatch)
            {
                host.AdvanceWithFrames(time);
                dispatch();
                writer.Record(time, "mutation", id);
                At(time + 15000);
            }
            using var left = Begin();
            Step(1000, "left-start", () => left.Update(0, true, 100));
            Step(17000, "left-drag", () => left.Update(.5f, true, 400));
            Step(33000, "left-end", () => left.Update(1, true, 400));
            Step(49000, "cancel", left.Cancel);
            using var right = Begin();
            Step(65000, "right-start", () => right.Update(0, false, 400));
            Step(81000, "right-drag", () => right.Update(.7f, false, 220));
            Step(97000, "right-end", () => right.Update(1, false, 100));
            Step(113000, "commit", () => right.Commit());
            At(160000, 224000);
            return;
        }
        if (c.Action == "parent-consumption") return;
        if (c.Action == "safe-drawing")
        {
            Change(1000, "hide-keyboard", () => MaterialWindowInsets.SetSoftwareKeyboardOverride(host.Window, default(Thickness)));
            At(16000);
            Change(17000, "change-bars", () => MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(29, 17, 45, 31)));
            At(32000);
            return;
        }
        if (c.Action == "system-bars")
        {
            Change(1000, "disable", () => popup.UsePlatformInsets = false);
            At(16000);
            Change(17000, "restore", () =>
            {
                MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(29, 17, 45, 31));
                popup.UsePlatformInsets = true;
            });
            At(32000);
            return;
        }
        if (c.Action == "outside-wheel")
        {
            var point = new Point(c.HostWidth - 4, c.HostHeight - 4);
            Change(1000, "wheel", () => { host.Input("move", point); host.SendWheel(point, new Vector(0, -1)); });
            Change(17000, "toggle", () => popup.ConsumePointerInputOutside = !c.ConsumeOutside);
            At(32000);
            Change(33000, "second-wheel", () => host.SendWheel(point, new Vector(0, 1)));
            At(64000);
            return;
        }
        if (c.Action == "outside-consumption")
        {
            var point = new Point(c.HostWidth - 4, c.HostHeight - 4);
            Change(1000, "down", () => { host.Input("move", point); host.Input("down", point); });
            Change(17000, "up", () => host.Input("up", point));
            At(32000);
            if (!c.DismissOnPointerOutside)
            {
                Change(33000, "toggle-consumption", () => popup.ConsumePointerInputOutside = !c.ConsumeOutside);
                At(48000);
                Change(65000, "second-down", () => host.Input("down", point));
                Change(81000, "second-up", () => host.Input("up", point));
            }
            At(128000, 512000, 1024000);
            return;
        }
        if (c.Action == "toggle-width")
        {
            Change(1000, "toggle", () => popup.UsePlatformDefaultWidth = !popup.UsePlatformDefaultWidth);
            At(16000);
            return;
        }
        if (c.Action == "toggle-clipping")
        {
            Change(1000, "toggle", () => popup.ClippingEnabled = !popup.ClippingEnabled);
            At(16000);
            return;
        }
        if (c.Action == "restore")
        {
            Change(1000, "start", () => _ = c.Expanded ? state.AnimateToCollapsedAsync() : state.AnimateToExpandedAsync());
            At(16000, 80000, 176000);
            var saved = state.Save();
            state = new SearchBarState(saved,
                new TweenSpec<float>(TimeSpan.FromMilliseconds(240), easing: new LinearEasing()),
                new TweenSpec<float>(TimeSpan.FromMilliseconds(240), easing: new LinearEasing()));
            bar.State = popup.State = state;
            writer.Record(176000, "mutation", "restore");
            At(192000, 256000);
            Change(257000, "resume", () => _ = c.Expanded ? state.AnimateToExpandedAsync() : state.AnimateToCollapsedAsync());
            At(272000, 368000, 544000);
            return;
        }
        if (c.Action is "replace-shape" or "reset-shape")
        {
            Change(1000, "partial", () => _ = state.SnapToAsync(.25f)); At(16000);
            Change(17000, c.Action, () => bar.Shape = popup.Shape = c.Action == "reset-shape"
                ? null : MaterialShapeCases.CreateShape("percent")); At(32000);
            Change(33000, "half", () => _ = state.SnapToAsync(.5f)); At(48000);
            Change(49000, "reverse", () => _ = state.SnapToAsync(.25f)); At(64000);
            Change(65000, "close", () => _ = state.SnapToAsync(0)); At(80000);
            Change(81000, "reopen", () => _ = state.SnapToAsync(.25f)); At(96000); return;
        }
        if (c.Action == "anchor")
        {
            Change(1000, "move", () => bar.Margin = new(32, 48, 0, 0)); At(16000);
            Change(17000, "resize-input", () => ((InputMarker)collapsed).PreferredWidth = 280); At(32000); return;
        }
        if (c.Action == "snap")
        {
            foreach (var (time, value) in new[] { (1000L, .02f), (17000L, .021f), (33000L, .5f), (49000L, 1.2f), (65000L, -.1f) })
            { Change(time, $"snap-{time}", () => _ = state.SnapToAsync(value)); At(time + 15000); }
            return;
        }
        if (c.Action is "escape" or "outside")
        {
            Change(1000, c.Action, () =>
            {
                if (c.Action == "escape") host.Window.KeyPress(Key.Escape, 0, PhysicalKey.Escape, null);
                else { host.Input("move", new(c.HostWidth - 4, c.HostHeight - 4)); host.Input("down", new(c.HostWidth - 4, c.HostHeight - 4)); }
            });
            At(16000);
            if (c.Gap && c.Action == "outside") Change(17000, "outside-release", () => host.Input("up", new(c.HostWidth - 4, c.HostHeight - 4)));
            if (c.EnableDismissalAfterAttempt)
            {
                Change(33000, "enable-dismissal", () =>
                {
                    if (popup is ExpandedFullScreenSearchBar fullScreen) fullScreen.DismissOnEscape = true;
                    popup.DismissOnPointerOutside = true;
                });
                At(48000);
                Change(49000, "retry", () =>
                {
                    if (c.Action == "escape") host.Window.KeyPress(Key.Escape, 0, PhysicalKey.Escape, null);
                    else { host.Input("up", new(c.HostWidth - 4, c.HostHeight - 4)); host.Input("down", new(c.HostWidth - 4, c.HostHeight - 4)); }
                });
                if (c.Gap && c.Action == "outside") Change(65000, "retry-release", () => host.Input("up", new(c.HostWidth - 4, c.HostHeight - 4)));
                At(80000, 128000, 256000, 512000, 1024000); return;
            }
            At(32000, 64000, 128000, 256000, 512000, 1024000); return;
        }
        Change(1000, "expand", () => _ = state.AnimateToExpandedAsync());
        At(16000, 32000, 64000, 96000);
        if (c.Action == "reverse") Change(97000, "reverse", () => _ = state.AnimateToCollapsedAsync());
        if (c.Action == "remove-anchor") Change(97000, "remove-anchor", () => root.Children.Remove(bar));
        if (c.Action == "content") Change(97000, "grow-results", () => results.PreferredHeight = 700);
        At(128000, 192000, 320000, 512000, 1024000);
        Change(1025000, "collapse", () => _ = state.AnimateToCollapsedAsync());
        At(1040000, 1088000, 1152000, 1280000, 1536000, 2048000);
    }

    private class InputMarker : Control
    {
        public static readonly StyledProperty<double> PreferredWidthProperty = AvaloniaProperty.Register<InputMarker, double>(nameof(PreferredWidth));
        public double PreferredWidth { get => GetValue(PreferredWidthProperty); set => SetValue(PreferredWidthProperty, value); }
        public double PreferredHeight { get; init; }
        public bool Filled { get; init; }
        static InputMarker() => AffectsMeasure<InputMarker>(PreferredWidthProperty);
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(PreferredWidth, availableSize.Width), Math.Min(PreferredHeight, availableSize.Height));
        public override void Render(DrawingContext context)
        {
            if (Filled) context.FillRectangle(Brushes.Green, new Rect(Bounds.Size));
            context.FillRectangle(Brushes.Magenta, new Rect(16, (Bounds.Height - 24) / 2, 24, 24));
        }
    }
    private class ResultsMarker : Control
    {
        public static readonly StyledProperty<double> PreferredHeightProperty = AvaloniaProperty.Register<ResultsMarker, double>(nameof(PreferredHeight));
        public double PreferredHeight { get => GetValue(PreferredHeightProperty); set => SetValue(PreferredHeightProperty, value); }
        static ResultsMarker() => AffectsMeasure<ResultsMarker>(PreferredHeightProperty);
        protected override Size MeasureOverride(Size availableSize) => new(availableSize.Width, Math.Min(PreferredHeight, availableSize.Height));
        public override void Render(DrawingContext context) => context.FillRectangle(Brushes.Blue, new Rect(Bounds.Size));
    }
}
