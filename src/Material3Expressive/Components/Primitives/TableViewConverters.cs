using Avalonia;
using Avalonia.Data.Converters;

namespace Material3Expressive.Components;

internal static class TableViewConverters
{
    // Extend the 12 DIP handle through the header inset and center it on the column boundary.
    public static IMultiValueConverter ResizerMargin { get; } = new FuncMultiValueConverter<object?, Thickness>(values =>
        values.ToArray() is [Thickness padding] ? new Thickness(0, -padding.Top, -6, -padding.Bottom) : default);
}
