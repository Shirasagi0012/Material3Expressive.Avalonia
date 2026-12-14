// Portions translated from AndroidX TextFieldImpl.kt / OutlinedTextField.kt.
// Copyright The Android Open Source Project. Apache-2.0. Baseline: docs/upstream-baseline.json.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;
using TextStyle = Material3Expressive.Foundation.Typography.TextStyle;

namespace Material3Expressive.Components;

// Compose Alignment.CenterVertically rounds half pixels upward. Avalonia's ordinary
// presenter uses midpoint-to-even, observable while the label's minimum line height animates.
internal sealed class TextFieldLabelPresenter : MaterialLabelPresenter
{
    internal static bool IsEndpointProperty(AvaloniaProperty property) =>
        property != TextElement.ForegroundProperty && property != MaterialText.ProjectedLineHeightProperty &&
        MaterialText.Projects(property);

    internal static void ApplyStyle(ContentPresenter label, ContentPresenter expanded, ContentPresenter floating,
        float progress, Color color)
    {
        var brush = new SolidColorBrush(color);
        var style = InterpolateStyle(expanded, floating, progress) ?? MaterialText.GetStyle(label) ?? TextStyle.Empty;
        // Even while invalid metrics hold the previous typography, update the content scope's
        // color: child TextBlocks consume its Foreground projection above native inheritance.
        MaterialText.SetStyle(label, style with { Foreground = brush });
        label.Foreground = brush;
    }

    // Each endpoint is projected independently by MaterialText, with native Avalonia inheritance
    // and precedence. Read only these unanimated inputs; native overrides on Label remain above
    // its interpolated MaterialText.Style and clearing them exposes the current progress immediately.
    internal static TextStyle? InterpolateStyle(ContentPresenter expanded, ContentPresenter floating, float progress)
    {
        var p = Math.Clamp(progress, 0f, 1f);
        var expandedLineHeight = expanded.GetValue(TextBlock.LineHeightProperty);
        var floatingLineHeight = floating.GetValue(TextBlock.LineHeightProperty);
        // NaN is Avalonia's explicit automatic line height; it cannot be numerically interpolated.
        // Preserve endpoints with the same discrete boundary as Compose lerpTextUnitInheritable.
        // Infinity is invalid configuration, not automatic line height: keep the previous output
        // until the inputs recover rather than projecting a non-finite length into text layout.
        if (double.IsInfinity(expandedLineHeight) || double.IsInfinity(floatingLineHeight))
            return null;
        var lineHeight = double.IsNaN(expandedLineHeight) || double.IsNaN(floatingLineHeight)
            ? p < .5f ? expandedLineHeight : floatingLineHeight
            : MathUtils.Lerp(expandedLineHeight, floatingLineHeight, p);
        var endpoint = p < .5f ? expanded : floating;
        return new TextStyle
        {
            FontSize = MathUtils.Lerp(expanded.FontSize, floating.FontSize, p),
            LineHeight = lineHeight,
            LetterSpacing = MathUtils.Lerp(expanded.GetValue(TextElement.LetterSpacingProperty), floating.GetValue(TextElement.LetterSpacingProperty), p),
            FontWeight = (FontWeight)Math.Clamp(
                MathUtils.LerpRoundToInt((int)expanded.FontWeight, (int)floating.FontWeight, p), 1, 1000),
            LineHeightStyle = MaterialText.GetLineHeightStyle(endpoint),
            // TextStyle.nonAndroid.kt retains the starting PlatformParagraphStyle during lerp.
            TextOptions = MaterialText.GetTextOptions(expanded),
            Shadow = TextShadow.Lerp(MaterialText.GetShadow(expanded), MaterialText.GetShadow(floating), p),
            TextDecorations = endpoint.GetValue(Inline.TextDecorationsProperty),
            FontFeatures = endpoint.GetValue(TextElement.FontFeaturesProperty),
            FontFamily = endpoint.FontFamily,
            FontStyle = endpoint.FontStyle,
            // Avalonia's additional font-stretch field uses the same discrete endpoint boundary.
            FontStretch = endpoint.FontStretch,
            TextAlignment = endpoint.GetValue(TextBlock.TextAlignmentProperty),
        };
    }

    // TextFieldImpl.minimizedLabelHalfHeight uses the small role's line height, with its
    // dedicated type-scale fallback for an unspecified/automatic height. This geometry value
    // must not flow back into the typography endpoints. Missing/invalid fallback reserves no
    // extra space until configuration recovers; it is not a substitute font metric.
    internal static double GetMinimizedLineHeight(ContentPresenter floating, double? defaultHeight)
    {
        var height = floating.GetValue(TextBlock.LineHeightProperty);
        if (double.IsFinite(height) && height >= 0) return height;
        if (double.IsNaN(height) && defaultHeight is { } fallback && double.IsFinite(fallback) && fallback >= 0)
            return fallback;
        return 0;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        if (Child is { } child && VerticalContentAlignment == VerticalAlignment.Center)
        {
            var scale = LayoutHelper.GetLayoutScale(this);
            var y = Padding.Top + MathUtils.RoundToInt((finalSize.Height - Padding.Top - Padding.Bottom - child.Bounds.Height) * scale / 2) / scale;
            child.Arrange(new Rect(child.Bounds.X, y, child.Bounds.Width, child.Bounds.Height));
        }
        return result;
    }
}
