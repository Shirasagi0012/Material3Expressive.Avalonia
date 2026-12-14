namespace Material3Expressive.Parity;

[ParitySuite("search-bar-gap")]
public sealed class SearchBarGapCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var expanded in new[] { false, true })
        foreach (var dark in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var noScrim in new[] { false, true })
            yield return new($"static.{(expanded ? "expanded" : "collapsed")}.{(dark ? "dark" : "light")}.{(rtl ? "rtl" : "ltr")}.{(noScrim ? "no-scrim" : "scrim")}",
                "separate input and dropdown surfaces", new(expanded, dark, rtl, Gap: true, NoScrim: noScrim));
        yield return new("dynamic.popup-focus", "Search overlay keyboard routing",
            new(Action: "popup-focus", Rtl: true, Gap: true, ConsumeOutside: false));
        yield return new("static.tall", "half-window height maximum", new(ContentHeight: 700, Gap: true));
        yield return new("static.small-window", "minimum height constrained by window", new(HostWidth: 240, HostHeight: 240, ContentHeight: 700, Gap: true));
        yield return new("static.input-size", "intrinsic input size and dropdown width", new(InputWidth: 280, InputHeight: 72, Gap: true));
        yield return new("static.custom", "custom gap, corners and scrim", new(Custom: true, Gap: true));
        yield return new("static.no-anchor", "popup without an anchor", new(Anchor: false, Gap: true));
        yield return new("static.elevation", "tonal elevation does not tint inner backgrounds", new(TonalElevation: 3, ShadowElevation: 3, Gap: true));
        foreach (var motion in new[] { "default", "tween", "overshoot", "content" })
            yield return new($"dynamic.motion-{motion}", "independent progress, slide and content alpha", new(Expanded: false, Action: "open-close", Motion: motion, Gap: true));
        foreach (var action in new[] { "open-close", "reverse", "escape", "outside" })
            yield return new($"dynamic.gap-default.{action}", "gap state factory motion and content fade", new(Expanded: action is "escape" or "outside", Action: action, Motion: "gap-default", Gap: true));
        foreach (var action in new[] { "reverse", "snap", "anchor", "content", "escape", "outside" })
            yield return new($"dynamic.{action}", "progress thresholds and popup lifecycle", new(Expanded: action is "anchor" or "escape" or "outside", Action: action, Gap: true));
        yield return new("dynamic.outside-no-scrim", "no-scrim dismissal happens on press", new(Action: "outside", Gap: true, NoScrim: true));
        yield return new("dynamic.remove-anchor", "remaining popup retains the gap state animation", new(Expanded: false, Action: "remove-anchor", Motion: "gap-default", Gap: true));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}

[ParitySuite("search-popup-clipping")]
public sealed class SearchPopupClippingCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var variant in new[] { "docked", "gap-transparent", "gap-scrim" })
        foreach (var rtl in new[] { false, true })
        {
            yield return new($"insets.{variant}.{(rtl ? "rtl" : "ltr")}",
                "Safe area and platform constraint during composition",
                new(Gap: variant != "docked", NoScrim: variant == "gap-transparent", Rtl: rtl,
                    HostWidth: 640, InputWidth: 610, Action: "system-bars", ClippingEnabled: true,
                    PlatformWidth: true, AnchorTop: 400));
            foreach (var clipped in new[] { false, true })
                yield return new($"{variant}.{(rtl ? "rtl" : "ltr")}.{(clipped ? "enabled" : "disabled")}",
                    "Toggle window-edge placement with the search anchor near the bottom",
                    new(Gap: variant != "docked", NoScrim: variant == "gap-transparent", Rtl: rtl,
                        Action: "toggle-clipping", ClippingEnabled: clipped, AnchorTop: 490));
        }
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}

[ParitySuite("search-popup-width")]
public sealed class SearchPopupWidthCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var variant in new[] { "docked", "gap-transparent", "gap-scrim" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{variant}.{(rtl ? "rtl" : "ltr")}", "Change the platform constraint while open",
                new(Gap: variant != "docked", NoScrim: variant == "gap-transparent", Rtl: rtl,
                    Action: "toggle-width", PlatformWidth: true));
        foreach (var shortest in new[] { 280, 479, 480, 599, 600 })
            yield return new($"short-side-{shortest}", "Constrain by the shorter client dimension",
                new(HostWidth: 680, HostHeight: shortest, InputWidth: 640, PlatformWidth: true));
        foreach (var dismiss in new[] { false, true })
            yield return new($"scrim.outside.dismiss-{dismiss.ToString().ToLowerInvariant()}",
                "Press outside the narrowed scrim layer", new(Gap: true, Action: "outside",
                    PlatformWidth: true, DismissOnPointerOutside: dismiss));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}

[ParitySuite("search-popup-pointer")]
public sealed class SearchPopupPointerCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var variant in new[] { "docked", "gap-transparent", "narrow-scrim", "full-scrim" })
        foreach (var consume in new[] { false, true })
        foreach (var dismiss in new[] { false, true })
            yield return new($"{variant}.{(consume ? "consume" : "pass")}.{(dismiss ? "dismiss" : "keep")}",
                "Observe real button presses, releases and clicks beneath the docked popup",
                new(Gap: variant != "docked", NoScrim: variant == "gap-transparent", PlatformWidth: variant == "narrow-scrim",
                    Action: "outside-consumption", ConsumeOutside: consume, DismissOnPointerOutside: dismiss));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}

[ParitySuite("search-popup-wheel")]
public sealed class SearchPopupWheelCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var variant in new[] { "docked", "gap-transparent", "narrow-scrim", "full-scrim" })
            yield return new(variant, "Scroll over the background before and after enabling consumption",
                new(Gap: variant != "docked", NoScrim: variant == "gap-transparent", PlatformWidth: variant == "narrow-scrim",
                    Action: "outside-wheel", ConsumeOutside: false));
    }
    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}
