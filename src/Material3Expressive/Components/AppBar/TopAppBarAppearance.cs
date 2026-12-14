// AppBar.kt: TwoRowsTopAppBar and TopAppBarColors. Apache License 2.0.
using Avalonia.Media;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// Both the UI layout and the scrolling compositor read these rules. Keep the
// functions free of controls and of any animation or dispatcher state.
internal static class TopAppBarAppearance
{
    private static readonly CubicBezierEasing TopTitleAlphaEasing = new(.8f, 0, .8f, .15f);

    internal static (float Collapsed, float Expanded) TitleOpacities(bool twoRows, float fraction) =>
        (twoRows ? LayerOpacity((float)TopTitleAlphaEasing.Ease(fraction)) : 1, LayerOpacity(1 - fraction));

    // Avalonia 12.1.5 culls a visual at <= .003, even where a Skia
    // SaveLayer still contributes one alpha byte to the BGRA8 surface.
    // Only project that interval to its actual byte. Leave the curve intact.
    private static float LayerOpacity(float alpha) =>
        alpha is > 0 and <= .003f ? MathF.Round(alpha * 255, MidpointRounding.AwayFromZero) / 255 : alpha;

    internal static Color ContainerColor(bool twoRows, float fraction, float overlap, Color normal, Color scrolled) =>
        twoRows ? MathUtils.Lerp(normal, scrolled, (float)ComposeEasings.FastOutLinearIn.Ease(fraction))
        : overlap > .01f ? scrolled : normal;
}
