using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.XamlIl.Runtime;
using Avalonia.Media;

namespace Material3Expressive.Foundation.Typography;

/// <summary>Creates a live derived style. A field accepts a literal or a binding.</summary>
public sealed class TextStyleExtension : MarkupExtension
{
    public object? BasedOn { get; set; }
    public object? FontFamily { get; set; }
    public object? FontSize { get; set; }
    public object? FontWeight { get; set; }
    public object? FontStyle { get; set; }
    public object? FontStretch { get; set; }
    public object? LetterSpacing { get; set; }
    public object? LineHeight { get; set; }
    public object? LineHeightStyle { get; set; }
    public object? TextAlignment { get; set; }
    public object? Foreground { get; set; }
    public object? Shadow { get; set; }
    public object? TextOptions { get; set; }
    public object? TextDecorations { get; set; }
    public object? FontFeatures { get; set; }

    public override BindingBase ProvideValue(IServiceProvider serviceProvider)
    {
        var baseUri = (serviceProvider.GetService(typeof(IUriContext)) as IUriContext)?.BaseUri;
        var converter = new MergeConverter();
        var binding = new MultiBinding
        {
            Converter = converter,
            Priority = serviceProvider.GetService(typeof(IAvaloniaXamlIlControlTemplateProvider)) is null
                ? BindingPriority.LocalValue : BindingPriority.Template,
        };

        // Keep each conversion next to its input. Only specified fields participate
        // in this instance's MultiBinding, in the same order as their updates.
        Bind(BasedOn ?? TextStyle.Empty);
        Add(FontFamily, (s, v) => s with { FontFamily = v is FontFamily family ? family : Avalonia.Media.FontFamily.Parse((string)v, baseUri) });
        Add(FontSize, (s, v) => s with { FontSize = Read<double>(v) });
        Add(FontWeight, (s, v) => s with { FontWeight = Read<FontWeight>(v) });
        Add(FontStyle, (s, v) => s with { FontStyle = Read<FontStyle>(v) });
        Add(FontStretch, (s, v) => s with { FontStretch = Read<FontStretch>(v) });
        Add(LetterSpacing, (s, v) => s with { LetterSpacing = Read<double>(v) });
        Add(LineHeight, (s, v) => s with { LineHeight = Read<double>(v) });
        Add(LineHeightStyle, (s, v) => s with { LineHeightStyle = Read<LineHeightStyle>(v) });
        Add(TextAlignment, (s, v) => s with { TextAlignment = Read<TextAlignment>(v) });
        Add(Foreground, (s, v) => s with
        {
            Foreground = v switch
            {
                IBrush brush => brush,
                Color color => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(color),
                string text => Brush.Parse(text),
                _ => throw new InvalidOperationException($"Cannot convert {v} to a foreground brush."),
            },
        });
        Add(Shadow, (s, v) => s with { Shadow = Read<TextShadow>(v) });
        Add(TextOptions, (s, v) => s with { TextOptions = Read<TextOptions>(v) });
        Add(TextDecorations, (s, v) => s with
        {
            TextDecorations = v is string text ? TextDecorationCollection.Parse(text) : Read<TextDecorationCollection>(v),
        });
        Add(FontFeatures, (s, v) => s with
        {
            FontFeatures = v switch
            {
                FontFeatureCollection features => features,
                string text => ParseFeatures(text),
                _ => throw new InvalidOperationException($"Cannot convert {v} to font features."),
            },
        });
        return binding;

        void Bind(object value) =>
            binding.Bindings.Add(value is BindingBase child ? child : new Binding { Source = value });

        void Add(object? value, Func<TextStyle, object, TextStyle> update)
        {
            if (value is null) return;
            Bind(value);
            converter.Updates.Add(update);
        }
    }

    private sealed class MergeConverter : IMultiValueConverter
    {
        internal List<Func<TextStyle, object, TextStyle>> Updates { get; } = [];

        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count == 0 || values[0] is not TextStyle result)
                return AvaloniaProperty.UnsetValue;
            for (var i = 1; i < values.Count; i++)
            {
                if (values[i] is { } value && value != AvaloniaProperty.UnsetValue)
                    result = Updates[i - 1](result, value);
            }
            return result;
        }
    }

    private static FontFeatureCollection ParseFeatures(string text)
    {
        var features = new FontFeatureCollection();
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            features.Add(FontFeature.Parse(part));
        return features;
    }

    private static T Read<T>(object value) => value is T typed ? typed
        : typeof(T) == typeof(double) ? (T)(object)System.Convert.ToDouble(value, CultureInfo.InvariantCulture)
        : (T)(TypeDescriptor.GetConverter(typeof(T)).ConvertFrom(null, CultureInfo.InvariantCulture, value)
            ?? throw new InvalidOperationException($"Cannot convert {value} to {typeof(T).Name}."));
}
