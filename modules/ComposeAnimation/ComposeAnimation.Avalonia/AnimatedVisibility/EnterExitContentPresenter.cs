using Avalonia;
using Avalonia.Controls.Presenters;

namespace ComposeAnimation;

/// <summary>ContentPresenter with synchronous template and styling preparation.</summary>
internal sealed class EnterExitContentPresenter : ContentPresenter
{
    internal void PrepareContent()
    {
        ApplyTemplate();
        Child?.ApplyStyling();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        PrepareContent();
        return base.MeasureOverride(availableSize);
    }
}
