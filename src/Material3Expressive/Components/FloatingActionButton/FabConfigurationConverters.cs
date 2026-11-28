using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Material3Expressive.Components;

// Selecting values inside the theme setter keeps public inputs at theme priority,
// unlike a conditional style setter which would override ordinary application styles.
internal sealed class FabSizeDefaultConverter : IMultiValueConverter
{
    public static FabSizeDefaultConverter Instance { get; } = new();
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count == 5 && values[0] is FloatingActionButtonSize size
            ? values[size switch { FloatingActionButtonSize.Small => 2, FloatingActionButtonSize.Medium => 3, FloatingActionButtonSize.Large => 4, _ => 1 }]
            : AvaloniaProperty.UnsetValue;
}

internal sealed class FabProgressFunctionConverter(bool color = false, bool radius = false) : IMultiValueConverter
{
    public static FabProgressFunctionConverter Scalar { get; } = new();
    public static FabProgressFunctionConverter Color { get; } = new(color: true);
    public static FabProgressFunctionConverter CornerRadius { get; } = new(radius: true);

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (color && values is [Color initialColor, Color finalColor])
            return ToggleFloatingActionButtonDefaults.ContainerColor(initialColor, finalColor);
        if (!color && values is [double initial, double final])
        {
            // FloatingActionButtonMenu.kt derives the closed corner from half its size.
            return radius ? ToggleFloatingActionButtonDefaults.ContainerCornerRadius(initial, (float)final / 2)
                : ToggleFloatingActionButtonDefaults.ContainerSize(initial, final);
        }
        return AvaloniaProperty.UnsetValue;
    }
}
