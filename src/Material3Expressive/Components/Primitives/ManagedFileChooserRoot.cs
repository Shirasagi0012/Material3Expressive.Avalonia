using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Material3Expressive.Components;

internal static class ManagedFileChooserRoot
{
    public static IMultiValueConverter HeaderMargin { get; } = new FuncMultiValueConverter<object?, Thickness>(values =>
        values.ToArray() is [double start, double end] ? new Thickness(start, 0, end, 4) : default);
}
