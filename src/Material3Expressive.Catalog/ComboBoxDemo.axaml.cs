using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation;

namespace Material3Expressive.Catalog;

public partial class ComboBoxDemo : Window
{
    public ComboBoxDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        MonthPicker.ItemsSource = CultureInfo.CurrentCulture.DateTimeFormat.MonthNames
            .Where(name => name.Length != 0).ToArray();
    }

    private void MonthMenuOpened(object? sender, System.EventArgs e) =>
        MonthMenuStatus.Text = "Month menu open";

    private void MonthMenuClosed(object? sender, System.EventArgs e) =>
        MonthMenuStatus.Text = MonthPicker.SelectedItem is string month ? $"Selected month: {month}" : "Month menu closed";

    private void ToggleTheme(object? sender, RoutedEventArgs e) =>
        RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;

    private void ToggleItemSelection(object? sender, RoutedEventArgs e) => SelectionPreview.IsSelected = !SelectionPreview.IsSelected;

    private void ToggleDirection(object? sender, RoutedEventArgs e) =>
        FlowDirection = FlowDirection == FlowDirection.LeftToRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
