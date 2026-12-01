using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal sealed class AutoCompleteSuggestionsViewport : Decorator
{
    public AutoCompleteSuggestionsViewport() => LayoutUpdated += UpdateAvailableSpace;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateAvailableSpace(null, EventArgs.Empty);
    }

    private void UpdateAvailableSpace(object? sender, EventArgs e)
    {
        if (TemplatedParent is not AutoCompleteBox anchor || TopLevel.GetTopLevel(anchor) is not { } window ||
            anchor.TranslatePoint(default, window) is not { } origin)
            return;

        // Measure the list before native popup placement decides whether it fits below or above.
        var windowBounds = new Rect(window.ClientSize).Deflate(window.InsetsManager?.SafeAreaPadding ?? default);
        var above = origin.Y - windowBounds.Top;
        var below = windowBounds.Bottom - origin.Y - anchor.Bounds.Height;
        MaxHeight = Math.Clamp(Math.Max(above, below), 0, windowBounds.Height);
        MaxWidth = windowBounds.Width;
    }
}
