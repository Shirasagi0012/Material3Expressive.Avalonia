// FloatingActionButtonMenu.kt / ToggleFloatingActionButtonDefaults. Apache-2.0.
using Avalonia.Media;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

/// <summary>Progress mappings for explicitly configured Toggle FAB container and icon endpoints.</summary>
public static class ToggleFloatingActionButtonDefaults
{
    private static readonly ColorConverter ColorConverter = new();

    public static Func<float, double> ContainerSize(double initialSize, double finalSize) =>
        progress => MathUtils.Lerp((float)initialSize, (float)finalSize, progress);

    public static Func<float, double> ContainerCornerRadius(double initialRadius, double finalRadius) =>
        ContainerSize(initialRadius, finalRadius);

    public static Func<float, double> IconSize(double initialSize, double finalSize) =>
        ContainerSize(initialSize, finalSize);

    public static Func<float, Color> ContainerColor(Color initialColor, Color finalColor) =>
        progress => LerpColor(initialColor, finalColor, progress);

    public static Func<float, Color> IconColor(Color initialColor, Color finalColor) =>
        ContainerColor(initialColor, finalColor);

    private static Color LerpColor(Color initial, Color final, float progress)
    {
        Span<double> a = stackalloc double[4]; Span<double> b = stackalloc double[4];
        ColorConverter.To(initial, a); ColorConverter.To(final, b);
        for (var i = 0; i < 4; i++) a[i] = MathUtils.Lerp((float)a[i], (float)b[i], Math.Clamp(progress, 0, 1));
        return ColorConverter.From(a);
    }
}
