// WindowSizeClass.kt and WindowSizeClass.skiko.kt at the pinned baseline. Apache-2.0.
using System.Collections.Frozen;
using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Components;

public enum WindowWidthSizeClass { Compact, Medium, Expanded, Large, ExtraLarge }
public enum WindowHeightSizeClass { Compact, Medium, Expanded }

/// <summary>Material window breakpoints for a client area measured in device-independent pixels.</summary>
public readonly record struct WindowSizeClass(WindowWidthSizeClass WidthSizeClass, WindowHeightSizeClass HeightSizeClass)
{
    private static readonly (WindowWidthSizeClass Value, float Minimum)[] Widths =
        [(WindowWidthSizeClass.ExtraLarge, 1600), (WindowWidthSizeClass.Large, 1200),
         (WindowWidthSizeClass.Expanded, 840), (WindowWidthSizeClass.Medium, 600), (WindowWidthSizeClass.Compact, 0)];
    private static readonly (WindowHeightSizeClass Value, float Minimum)[] Heights =
        [(WindowHeightSizeClass.Expanded, 900), (WindowHeightSizeClass.Medium, 480), (WindowHeightSizeClass.Compact, 0)];

    private static readonly FrozenSet<WindowWidthSizeClass> DefaultWidths =
        new[] { WindowWidthSizeClass.Compact, WindowWidthSizeClass.Medium, WindowWidthSizeClass.Expanded }.ToFrozenSet();
    internal static readonly FrozenSet<WindowWidthSizeClass> AdaptiveWidths = Enum.GetValues<WindowWidthSizeClass>().ToFrozenSet();

    /// <summary>Classifies the window's current client area using the three default classes on each axis.</summary>
    public static WindowSizeClass Calculate(TopLevel window) => CalculateFromSize(window.ClientSize);

    /// <summary>Chooses the largest eligible breakpoint on each axis, falling back to the smallest
    /// supported class when the window is smaller than all supported breakpoints.</summary>
    public static WindowSizeClass CalculateFromSize(Size size,
        IReadOnlySet<WindowWidthSizeClass>? supportedWidthSizeClasses = null,
        IReadOnlySet<WindowHeightSizeClass>? supportedHeightSizeClasses = null)
    {
        return new(Select((float)size.Width, Widths, supportedWidthSizeClasses ?? DefaultWidths, nameof(supportedWidthSizeClasses)),
            Select((float)size.Height, Heights, supportedHeightSizeClasses, nameof(supportedHeightSizeClasses)));
    }

    private static T Select<T>(float extent, (T Value, float Minimum)[] classes, IReadOnlySet<T>? supported, string parameter)
        where T : struct, Enum
    {
        if (!(extent >= 0)) throw new ArgumentOutOfRangeException(nameof(extent));
        T? smallest = null;
        foreach (var (value, minimum) in classes)
        {
            if (supported is not null && !supported.Contains(value)) continue;
            if (extent >= minimum) return value;
            smallest = value;
        }
        return smallest ?? throw new ArgumentException("At least one known size class is required.", parameter);
    }
}
