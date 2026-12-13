using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;

namespace Material3Expressive.Foundation;

/// <summary>Passes the templated owner's bounds to its content, excluding hit-target padding.</summary>
internal sealed class ConstrainedContentPresenter : ContentPresenter
{
    protected override Type StyleKeyOverride => typeof(ContentPresenter);

    static ConstrainedContentPresenter() =>
        AffectsMeasure<ConstrainedContentPresenter>(HorizontalContentAlignmentProperty, VerticalContentAlignmentProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var min = LayoutHelper.ApplyLayoutConstraints(this, default);
        if (HorizontalContentAlignment != HorizontalAlignment.Stretch) min = min.WithWidth(0);
        if (VerticalContentAlignment != VerticalAlignment.Stretch) min = min.WithHeight(0);
        ChildConstraints.Apply(Child, availableSize, min, Padding);
        return base.MeasureOverride(availableSize);
    }
}
