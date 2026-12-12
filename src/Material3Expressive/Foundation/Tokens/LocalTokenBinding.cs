using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Material3Expressive.Foundation.Tokens;

/// <summary>Local values on controls created in code. Template anchors and priorities belong to TokenExtension.</summary>
internal static class LocalTokenBinding
{
    internal static void BindToken(StyledElement target, AvaloniaProperty property, MaterialTokenKey key) =>
        Bind(target, property, new TokenBindingConverter(key, null, null), key);

    internal static void BindDimension(StyledElement target, AvaloniaProperty property, MaterialTokenKey<double> key) =>
        BindDimension(target, property, static sizes => sizes[0], key);

    internal static void BindDimension(StyledElement target, AvaloniaProperty property,
        Func<double[], object> project, params MaterialTokenKey<double>[] keys) =>
        Bind(target, property, new DimensionConverter(keys, project), keys);

    private static void Bind(StyledElement target, AvaloniaProperty property, IMultiValueConverter converter,
        params MaterialTokenKey[] keys)
    {
        // Only Self supplies a value. Resource notifications trigger a fresh lookup from the consumer
        // so an intermediate alias override can change even when the root resource is unchanged.
        var binding = new MultiBinding { Priority = BindingPriority.LocalValue, Converter = converter };
        binding.Bindings.Add(new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.Self) });
        foreach (var key in keys) binding.Bindings.Add(new DynamicResourceExtension(key));
        target.Bind(property, binding);
    }

    private sealed class DimensionConverter(MaterialTokenKey<double>[] keys, Func<double[], object> project) : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count == 0 || values[0] is not StyledElement target) return AvaloniaProperty.UnsetValue;
            var sizes = new double[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (!TokenResolver.TryResolve(target, keys[i], target.ActualThemeVariant, out var value)
                    || value is not double size) return AvaloniaProperty.UnsetValue;
                sizes[i] = size;
            }
            return project(sizes);
        }
    }
}
