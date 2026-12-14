using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

internal static class ClockCapture
{
    internal static Measurement VisibleDigits(TimePicker picker) =>
        Measurement.Text("digits", string.Join(":", picker.GetVisualDescendants().OfType<TimeSelectorButton>()
            .Select(selector => selector.Content)), definition: "time-picker.selector.visible-digits");

    // Opt-in for the standard light clock. Keep default-platform cases independent.
    internal static void SetColors(AvaloniaHost host)
    {
        CaseDefaults.SetPrimaryContainerColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.SurfaceContainerLowest);
    }
}
