namespace Material3Expressive.Parity;

// The same upstream item contract is exercised through both Avalonia entry points.
// Keep the native suite intact; a separate identity prevents reusing its actual evidence.
[ParitySuite("dropdown-menu-item")]
public sealed class DropdownMenuItemCases
{
    public static IEnumerable<CaseData<MenuConfig>> StaticConfigurations()
    {
        foreach (var existing in MenuCases.StaticConfigurations()) yield return existing;
        foreach (var path in new[] { "cut", "mixed", "generic" })
        foreach (var rtl in new[] { false, true })
        foreach (var selected in new[] { false, true })
            yield return new($"static.path.{path}.{rtl}.{selected}".ToLowerInvariant(), "Menu item path", new(Rtl: rtl, Selected: selected, Path: path));
    }
    public static IEnumerable<CaseData<MenuConfig>> DynamicConfigurations()
    {
        foreach (var existing in MenuCases.DynamicConfigurations()) yield return existing;
        foreach (var path in new[] { "cut", "mixed", "generic" })
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "selection", "reverse", "press", "hover" })
            yield return new($"dynamic.path.{path}.{rtl}.{action}".ToLowerInvariant(), "Menu shape and interaction", new(Rtl: rtl, Path: path, Action: action));
        foreach (var exiting in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        {
            var action = exiting ? "icon-exit" : "icon-enter";
            var id = $"dynamic.{action}.{(rtl ? "rtl" : "ltr")}";
            yield return new(id, id, new(Selected: exiting, Rtl: rtl, Icon: false, Action: action, SelectedIcon: true));
        }
    }
    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public Task Static(CaptureWriter writer) => MenuCases.Capture(writer, false, independent: true);
    [ParityScenario("dynamic", Data = nameof(DynamicConfigurations))]
    public Task Dynamic(CaptureWriter writer) => MenuCases.Capture(writer, true, independent: true);
}
