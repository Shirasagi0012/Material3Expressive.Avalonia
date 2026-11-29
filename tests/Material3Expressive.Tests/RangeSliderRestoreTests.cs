using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class RangeSliderRestoreTests
{
    [Fact]
    public void RestoresEndpointValuesAgainstNewBoundsWithoutSetterSnappingOrCallbacks()
    {
        var original = new RangeSliderState(1.25f, 8.75f, 3, 0, 10);
        var saved = JsonSerializer.Deserialize<SliderRange>(JsonSerializer.Serialize(original.Save()));
        var finished = 0;
        var restored = RangeSliderState.Restore(saved, steps: 4, minimum: 2, maximum: 9,
            onValueChangeFinished: () => finished++);
        Assert.Equal(new SliderRange(2, 8.75f), restored.Save());
        Assert.Equal(4, restored.Steps);
        Assert.Equal(0, finished);
        Assert.Null(restored.OnValueChange);
        restored.ActiveRangeEnd = 7;
        Assert.Equal(7.6f, restored.ActiveRangeEnd, 4);
        Assert.Equal(new SliderRange(1.25f, 8.75f), original.Save());
    }

    [AvaloniaFact]
    public void ReplacingMountedStateUsesRestoredValuesAndNewCompletionCallback()
    {
        var oldFinished = 0;
        var original = new RangeSliderState(.25f, .75f, steps: 3) { OnValueChangeFinished = () => oldFinished++ };
        var control = new RangeSlider { Width = 240, State = original };
        var window = DialogTests.Show(control);
        try
        {
            var saved = original.Save();
            original.ActiveRangeStart = .5f;
            var newFinished = 0;
            control.State = RangeSliderState.Restore(saved, steps: 3, onValueChangeFinished: () => newFinished++);
            window.UpdateLayout();
            var thumb = control.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "PART_StartThumb");
            Assert.True(thumb.Focus());
            window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Equal(new SliderRange(.5f, .75f), control.ActualState.Save());
            Assert.Equal(1, newFinished);
            Assert.Equal(0, oldFinished);
        }
        finally { window.Close(); }
    }
}
