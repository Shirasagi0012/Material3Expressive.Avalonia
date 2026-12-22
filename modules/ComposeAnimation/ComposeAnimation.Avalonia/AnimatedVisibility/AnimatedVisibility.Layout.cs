using Avalonia;

namespace ComposeAnimation;

public partial class AnimatedVisibility
{
    private void PreparePresentation()
    {
        if (!IsContentPresent) return;

        ApplyTemplate();
        _contentPresenter?.PrepareContent();
    }

    protected override Size MeasureCore(Size availableSize)
    {
        try
        {
            PreparePresentation();
            return IsContentPresent ? base.MeasureCore(availableSize) : default;
        }
        catch (Exception error)
        {
            _failed = true;
            SynchronizePresentation(true);
            AnimationScope.ReportError(this, error);
            throw;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!IsContentPresent || _enterExitLayout is not { } layout) return default;

        layout.Measure(availableSize);
        Scope?.MarkInitialLayoutReady();
        return layout.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (IsContentPresent && _enterExitLayout is { } layout)
            layout.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
