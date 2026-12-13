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
    [InlineData(false, Key.LeftAlt, PhysicalKey.AltLeft, RawInputModifiers.Alt)]
    [InlineData(true, Key.LeftAlt, PhysicalKey.AltLeft, RawInputModifiers.Alt)]
    [InlineData(true, Key.F10, PhysicalKey.F10, RawInputModifiers.None)]
    public void KeyboardActivatesTheFileMenuInTheDemo(bool contained, Key key, PhysicalKey physical, RawInputModifiers modifiers)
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
            window.KeyPress(key, modifiers, physical, null);
            window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(file, window.FocusManager!.GetFocusedElement());
        }
        finally { window.Close(); }
    }
}
