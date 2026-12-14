using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

public sealed class ScrollFieldTokenSource : ITokenSource
{
    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value)
    {
        value = 52d;
        return ReferenceEquals(key, Comp.ScrollField.ItemHeight);
    }
    public event EventHandler? Changed { add { } remove { } }
}

// ScrollFieldDefaults copies DisabledAlpha onto the role. WithAlpha would multiply
// an application's translucent role, and explicit disabled colors must pass through.
internal sealed class ScrollFieldDisabledColorConverter : IMultiValueConverter
{
    public static readonly ScrollFieldDisabledColorConverter Instance = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values is not [Color role]) return AvaloniaProperty.UnsetValue;
        var color = Color.FromArgb(97, role.R, role.G, role.B);
        return targetType == typeof(IBrush) ? new ImmutableSolidColorBrush(color) : color;
    }
}
