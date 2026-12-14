using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class BadgeSamplesTests
{
    [AvaloniaFact]
    public void Badge_text_and_accessible_name_change_together()
    {
        var samples = new BadgeSamples();
        var badge = samples.FindControl<Badge>("DemoBadge")!;
        var change = samples.GetLogicalDescendants().OfType<Button>().Single(b => Equals("Change badge", b.Content));
        Assert.Equal("8 notifications", AutomationProperties.GetName(badge));
        foreach (var count in new[] { "999+", null, "8" })
        {
            change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(count, badge.Content);
            Assert.Equal(count is null ? "New notifications" : $"{count} notifications", AutomationProperties.GetName(badge));
        }
    }
}
