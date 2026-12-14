using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

internal static class ClockCapture
{
    internal static Measurement VisibleDigits(TimePicker picker) =>
        Measurement.Text("digits", string.Join(":", picker.GetVisualDescendants().OfType<TimeSelectorButton>()
            .Select(selector => selector.Content)), definition: "time-picker.selector.visible-digits");

    internal static Measurement[] PeriodMotion(MaterialSurface surface) =>
    [
        Measurement.Numeric("shadowElevation", surface.ShadowElevation, category: "motion", definition: "button.shadow-elevation"),
        AvaloniaMeasurements.ButtonStateLayer(surface)
    ];

    // Opt in only in cases that request a matching palette.
    internal static void SetColors(AvaloniaHost host, bool dark = false)
    {
        CaseDefaults.SetPrimaryContainerColors(host, dark);
        CaseDefaults.SetColorRoles(host, dark, Sys.Color.SurfaceContainerHighest, Sys.Color.SurfaceContainerLowest);
    }

    internal static void SetInputColors(AvaloniaHost host, bool dark)
    {
        SetColors(host, dark);
        CaseDefaults.SetColorRoles(host, dark, Sys.Color.Outline, Sys.Color.Error, Sys.Color.ErrorContainer, Sys.Color.OnErrorContainer);
    }
}
