using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class ButtonSamplesTests
{
    [AvaloniaFact]
    public void Segment_choices_and_reusable_icons_stay_independent()
    {
        var samples = new SegmentedButtonSamples();
        var window = new Window { Content = samples, Width = 720, Height = 540 };
        try
        {
            window.Show();
            var single = samples.Children.OfType<SingleChoiceSegmentedButtonRow>().ToArray();
            var first = single[0].Items.Cast<SegmentedButton>().ToArray();
            first[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Same(first[1], Assert.Single(first, button => button.IsSelected));
            Assert.Equal("Grid", Assert.Single(single[1].Items.Cast<SegmentedButton>(), button => button.IsSelected).Content);
            var multi = samples.Children.OfType<MultiChoiceSegmentedButtonRow>().Single().Items.Cast<SegmentedButton>().ToArray();
            multi[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(multi[0].IsSelected);
            Assert.True(multi[1].IsSelected);
            var check = samples.FindControl<CheckBox>("StandaloneIconSelection")!;
            var icons = samples.Children.OfType<StackPanel>().Single().GetLogicalDescendants()
                .OfType<SegmentedButtonIcon>().ToArray();
            Assert.Equal(3, icons.Length);
            Assert.All(icons, icon => Assert.True(icon.IsActive));
            check.IsChecked = false;
            Assert.All(icons, icon => Assert.False(icon.IsActive));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Keyboard_toggles_only_the_icon_that_requested_the_change()
    {
        var samples = new IconButtonSamples();
        var window = new Window { Content = samples, Width = 860, Height = 720 };
        try
        {
            window.Show();
            var buttons = samples.GetLogicalDescendants().OfType<IconToggleButton>().ToArray();
            var favorite = buttons.Single(b => AutomationProperties.GetName(b) == "Vibrant outlined favorite");
            var other = buttons.Single(b => AutomationProperties.GetName(b) == "Square morph favorite");
            Assert.True(favorite.Focus());
            foreach (var value in new[] { true, false })
            {
                window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                Assert.Equal(value, favorite.IsChecked);
                Assert.False(other.IsChecked);
            }
        }
        finally { window.Close(); }
    }
}
