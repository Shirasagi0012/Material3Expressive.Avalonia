using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ButtonGroupPage : UserControl
{
    public ButtonGroupPage()
    {
        InitializeComponent();
    }

    private void ChooseFormat(object? sender, RoutedEventArgs e)
    {
        if (sender is ButtonGroupAction action)
            ExportFormat.Text = $"Export as {action.Label}";
    }

    private void ToggleAction(object? sender, IconCheckedChangeEventArgs e)
    {
        if (sender is ButtonGroupToggleAction action)
            action.IsChecked = e.Value;
    }
}
