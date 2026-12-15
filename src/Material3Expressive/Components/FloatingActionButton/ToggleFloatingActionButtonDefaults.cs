// FloatingActionButtonMenu.kt / ToggleFloatingActionButtonDefaults. Apache-2.0.
using Avalonia.Media;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

/// <summary>Progress mappings for explicitly configured Toggle FAB container and icon endpoints.</summary>
public static class ToggleFloatingActionButtonDefaults
{
    public static Func<float, double> ContainerSize(double initialSize, double finalSize) =>
        progress => MathUtils.Lerp((float)initialSize, (float)finalSize, progress) + 0f; // Dp.kt normalizes negative zero.

    public static Func<float, double> ContainerCornerRadius(double initialRadius, double finalRadius) =>
        ContainerSize(initialRadius, finalRadius);

    public static Func<float, double> IconSize(double initialSize, double finalSize) =>
        ContainerSize(initialSize, finalSize);

    public static Func<float, Color> ContainerColor(Color initialColor, Color finalColor) =>
        progress => MathUtils.Lerp(initialColor, finalColor, progress);

    public static Func<float, Color> IconColor(Color initialColor, Color finalColor) =>
        ContainerColor(initialColor, finalColor);
}
