using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// The outer Border owns MinTextLineHeight. BasicTextField sizes and clips
// the single-line viewport to the displayed line before centering it in that slot.
internal sealed class TextFieldViewport : ScrollViewer
{
    private bool SingleLine => TextFieldLineLimits.FitsSingleLine(TemplatedParent);

    static TextFieldViewport()
    {
        // Avalonia TextBox.MeasureOverride writes both limits on every measure,
        // using a synthetic line. Let actual glyph metrics supply the same limit.
        MinHeightProperty.OverrideMetadata<TextFieldViewport>(new StyledPropertyMetadata<double>(0,
            coerce: (owner, value) => ((TextFieldViewport)owner).SingleLine ? 0 : value));
        MaxHeightProperty.OverrideMetadata<TextFieldViewport>(new StyledPropertyMetadata<double>(double.PositiveInfinity,
            coerce: (owner, value) => ((TextFieldViewport)owner).SingleLine ? double.PositiveInfinity : value));
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    internal void LineLimitsChanged()
    {
        CoerceValue(MinHeightProperty);
        CoerceValue(MaxHeightProperty);
        (Content as TextPresenter)?.InvalidateMeasure();
        InvalidateMeasure();
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        if (SingleLine && DesiredSize.Height < finalRect.Height &&
            Content is TextPresenter { VerticalAlignment: not VerticalAlignment.Stretch } presenter)
        {
            var top = presenter.VerticalAlignment switch
            {
                VerticalAlignment.Top => 0,
                VerticalAlignment.Bottom => finalRect.Height - DesiredSize.Height,
                _ => MathUtils.CenterOffset(finalRect.Height, DesiredSize.Height, LayoutHelper.GetLayoutScale(this)),
            };
            finalRect = finalRect.WithY(finalRect.Y + top).WithHeight(DesiredSize.Height);
        }
        base.ArrangeCore(finalRect);
    }
}
