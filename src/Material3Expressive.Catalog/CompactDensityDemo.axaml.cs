using Avalonia.Controls;
using Avalonia.Interactivity;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Tokens;

namespace Material3Expressive.Catalog;

public partial class CompactDensityDemo : Window
{
    public CompactDensityDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
    }

    private void ChangeTextScale(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { IsChecked: true })
            Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
        else
            Resources.Remove(MaterialTokens.Sys.TypeScale.FontScale);
    }

    private void OpenDialog(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AlertDialog dialog })
            dialog.IsOpen = true;
    }

    private void CloseDialog(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AlertDialog dialog })
            dialog.IsOpen = false;
    }

    private void DismissDialog(object? sender, DismissRequestedEventArgs e)
    {
        if (sender is AlertDialog dialog)
            dialog.IsOpen = false;
    }
}
