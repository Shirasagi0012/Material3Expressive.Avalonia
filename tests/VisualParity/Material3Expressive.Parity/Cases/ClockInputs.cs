using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

// Opt-in for the standard light clock. Keep default-platform cases independent.
internal static class ClockInputs
{
    internal static void SetColors(AvaloniaHost host)
    {
        CaseDefaults.SetPrimaryContainerColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.SurfaceContainerLowest);
    }
}
