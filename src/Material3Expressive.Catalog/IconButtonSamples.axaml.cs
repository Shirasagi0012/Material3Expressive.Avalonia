using Avalonia.Controls;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class IconButtonSamples : StackPanel
{
    public IconButtonSamples() => InitializeComponent();

    private void OnIconCheckedChange(object? sender, IconCheckedChangeEventArgs e) => ((IconToggleButton)sender!).IsChecked = e.Value;
}
