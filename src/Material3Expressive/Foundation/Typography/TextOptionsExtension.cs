using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace Material3Expressive.Foundation.Typography;

/// <summary>Constructs Avalonia's TextOptions value type in compiled XAML.</summary>
public sealed class TextOptionsExtension : MarkupExtension
{
    public TextRenderingMode TextRenderingMode { get; set; }
    public TextHintingMode TextHintingMode { get; set; }
    public BaselinePixelAlignment BaselinePixelAlignment { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) => new TextOptions
    {
        TextRenderingMode = TextRenderingMode,
        TextHintingMode = TextHintingMode,
        BaselinePixelAlignment = BaselinePixelAlignment,
    };
}
