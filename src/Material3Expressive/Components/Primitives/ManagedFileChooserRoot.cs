using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using ComposeAnimation;

namespace Material3Expressive.Components;

internal sealed class ManagedFileChooserRoot : Border
{
    public static IMultiValueConverter HeaderMargin { get; } = new FuncMultiValueConverter<object?, Thickness>(values =>
        values.ToArray() is [double start, double end] ? new Thickness(start, 0, end, 4) : default);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is not Window window || !ReferenceEquals(window.Content, TemplatedParent))
            return;

        // Avalonia creates the chooser window itself unless the application supplies a content root.
        // Set up its frame clock before the Material controls in the template apply their themes.
        try
        {
            AnimationScope.GetRoot(window);
        }
        catch (InvalidOperationException)
        {
            AnimationScope.Initialize(window);
        }
    }
}
