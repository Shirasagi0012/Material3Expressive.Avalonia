using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

internal sealed class AdaptiveNavigationDemo : Window
{
    private readonly TextBlock _sizeClass = new() { FontSize = 20 };

    public AdaptiveNavigationDemo()
    {
        Title = "Adaptive navigation";
        Width = 740;
        Height = 560;
        Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12,
            Children = { _sizeClass, new TextBlock { Text = "Resize the window to cross a Material width or height breakpoint." } }
        };
        SizeChanged += (_, _) => UpdateSizeClass();
        Opened += (_, _) => UpdateSizeClass();
    }

    private void UpdateSizeClass()
    {
        var size = WindowSizeClass.Calculate(this);
        _sizeClass.Text = $"{size.WidthSizeClass} width · {size.HeightSizeClass} height";
    }
}
