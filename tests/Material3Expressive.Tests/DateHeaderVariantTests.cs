using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateHeaderVariantTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeaderSlotsCanBeRemovedAndRestoredWithoutReplacingTheCalendar(bool range)
    {
        using var clock = new MotionTestClockScope();
        Control picker = range ? new DateRangePicker { Height = 560 } : new DatePicker();
        picker.SetValue(DatePicker.CultureProperty, CultureInfo.GetCultureInfo("en-US"));
        picker.SetValue(DatePicker.DisplayedMonthProperty, new DateOnly(2024, 2, 1));
        var window = DialogTests.Show(picker, 600);
        try
        {
            Frames();
            var header = picker.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "PART_Header");
            var calendar = picker.GetVisualDescendants().OfType<DateMonthPanel>().First();
            var mode = header.GetVisualDescendants().OfType<IconButton>().Single();
            var anchor = Assert.IsType<TooltipBox>(mode.Parent);
            var tip = Assert.IsType<PlainTooltip>(anchor.Tooltip);
            var glyph = Assert.IsType<MaterialIcon>(mode.Content);
            var edit = glyph.Source;
            Assert.NotNull(edit);
            Assert.Equal("Switch to text input mode", tip.Content);
            picker.SetValue(DatePicker.ShowHeadlineProperty, false);
            picker.SetValue(DatePicker.ShowModeToggleProperty, false);
            window.UpdateLayout();
            Assert.Equal(range ? 68 : 120, header.Bounds.Height);
            picker.Resources[range ? MaterialTokens.Comp.DatePickerModal.RangeSelectionHeaderContainerHeight
                : MaterialTokens.Comp.DatePickerModal.HeaderContainerHeight] = 160d;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(range ? 100 : 160, header.Bounds.Height);
            picker.SetValue(DatePicker.ShowTitleProperty, false);
            window.UpdateLayout();
            Assert.Equal(0, header.Bounds.Height);
            Assert.False(header.GetVisualDescendants().OfType<Separator>().Single().IsVisible);
            Assert.Contains(calendar, picker.GetVisualDescendants().OfType<DateMonthPanel>());
            picker.SetValue(DatePicker.ShowModeToggleProperty, true);
            window.UpdateLayout();
            Assert.True(anchor.IsVisible);
            Assert.InRange(header.Bounds.Height, 60, 62);
            ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(mode)!).Invoke();
            Frames();
            Assert.Equal(DatePickerDisplayMode.Input, picker.GetValue(DatePicker.DisplayModeProperty));
            Assert.NotSame(edit, glyph.Source);
            Assert.NotNull(glyph.Source);
            Assert.Equal(AutomationProperties.GetName(mode), tip.Content);
            Assert.NotEqual("Switch to text input mode", tip.Content);
        }
        finally { window.Close(); }
        void Frames() { for (var i = 0; i < 48; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
    }
}
