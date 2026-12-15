using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Material3Expressive.Catalog;

public partial class BadgeSamples : StackPanel
{
    public BadgeSamples() => InitializeComponent();

    private void OnChangeBadge(object? sender, RoutedEventArgs e)
    {
        DemoBadge.Content = DemoBadge.Content switch { null => "8", "8" => "999+", _ => null };
        Avalonia.Automation.AutomationProperties.SetName(DemoBadge,
            DemoBadge.Content is { } count ? $"{count} notifications" : "New notifications");
    }
}
