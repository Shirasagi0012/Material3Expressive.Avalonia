using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class MenuBarDemoTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AltActivatesTheFileMenuInTheDemo(bool contained)
    {
        var window = new MenuBarDemo();
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var toggle = window.FindControl<ToggleSwitch>("ContainedToggle")!;
            toggle.IsChecked = contained;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var bar = Assert.Single(window.GetLogicalDescendants().OfType<Menu>());
            Assert.Equal(contained ? new Thickness(4, 0) : default, bar.Padding);
            if (contained) Assert.Same(window.FindResource("MaterialContainedMenuBarTheme"), bar.Theme);
            var file = window.GetLogicalDescendants().OfType<MenuItem>().Single(i => Equals(i.Header, "_File"));
            window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
            window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(file, window.FocusManager!.GetFocusedElement());
        }
        finally { window.Close(); }
    }
}
