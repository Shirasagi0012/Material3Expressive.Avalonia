using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class GroupBoxDemoTests
{
    [AvaloniaFact]
    public void KeyedExamplesKeepTheNativeHeaderAndEnablementBindings()
    {
        var window = Assert.IsType<GroupBoxDemo>(DemoWindows.CreateMainWindow(["--group-boxes"]));
        try
        {
            window.Show();
            window.UpdateLayout();
            var groups = window.GetLogicalDescendants().OfType<GroupBox>().ToArray();
            var filled = Assert.Single(groups, group => group.Theme == window.FindResource("MaterialFilledGroupBoxTheme"));
            var elevated = Assert.Single(groups, group => group.Theme == window.FindResource("MaterialElevatedGroupBoxTheme"));
            Assert.Null(filled.Header);
            Assert.NotNull(elevated.HeaderTemplate);
            window.FindControl<ToggleSwitch>("EnabledToggle")!.IsChecked = false;
            window.UpdateLayout();
            Assert.False(filled.IsEffectivelyEnabled);
            Assert.True(elevated.IsEffectivelyEnabled);
        }
        finally { window.Close(); }
    }
}
