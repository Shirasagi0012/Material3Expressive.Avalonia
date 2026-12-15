using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class SliderSamplesTests
{
    [AvaloniaFact]
    public void Saved_endpoints_are_local_and_restore_into_the_current_configuration()
    {
        var first = new SliderSamples();
        var second = new SliderSamples();
        var window = new Window { Content = new StackPanel { Children = { first, second } }, Width = 650, Height = 900 };
        try
        {
            window.Show();
            var slider = first.FindControl<RangeSlider>("RestorableRange")!;
            var restore = first.FindControl<Button>("RestoreRangeButton")!;
            Assert.False(restore.IsEnabled);
            var save = first.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Save range"));
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(restore.IsEnabled);
            Assert.False(second.FindControl<Button>("RestoreRangeButton")!.IsEnabled);
            slider.State = new RangeSliderState(40, 60, 4, 0, 100) { OnValueChangeFinished = () => { } };
            var current = slider.ActualState;
            restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.NotSame(current, slider.ActualState);
            Assert.Equal(new SliderRange(20, 80), slider.ActualState.Save());
            Assert.Equal(4, slider.ActualState.Steps);
            Assert.Same(current.OnValueChangeFinished, slider.ActualState.OnValueChangeFinished);
        }
        finally { window.Close(); }
    }
}
