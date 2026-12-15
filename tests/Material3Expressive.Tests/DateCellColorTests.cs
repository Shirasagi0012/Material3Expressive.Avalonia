using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateCellColorTests
{
    [AvaloniaFact]
    public void MonthMenuInheritsTheAmbientTintButNavigationLabelsAndArrowsKeepTheirOwnRole()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Foreground = Brushes.Teal };
        picker.Resources[MaterialTokens.Sys.Color.OnSurfaceVariant] = Colors.Orange;
        var window = DialogTests.Show(picker, 560);
        try
        {
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content is string && b.GetVisualDescendants().OfType<MaterialIcon>().Any());
            var caret = menu.GetVisualDescendants().OfType<MaterialIcon>().Single();
            var label = menu.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == (string)menu.Content!);
            Assert.Equal(Colors.Teal, ((ISolidColorBrush)caret.Foreground!).Color);
            picker.Foreground = Brushes.Green;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(Colors.Green, ((ISolidColorBrush)caret.Foreground!).Color);
            Assert.Equal(Colors.Orange, ((ISolidColorBrush)label.Foreground!).Color);
            var arrows = picker.GetVisualDescendants().OfType<TooltipBox>()
                .Where(t => t.Name != "PART_ModeTooltip").Select(t => t.GetVisualDescendants().OfType<MaterialIcon>().Single()).ToArray();
            Assert.Equal(2, arrows.Length);
            Assert.All(arrows, arrow => Assert.Equal(Colors.Orange, ((ISolidColorBrush)arrow.Foreground!).Color));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DayIndicationUsesAmbientColorOrTheCurrentContainersContentRole()
    {
        using var clock = new MotionTestClockScope();
        var day = new DateOnly(2024, 2, 10);
        var picker = new DatePicker { DisplayedMonth = day, Foreground = Brushes.Teal };
        picker.Resources[MaterialTokens.Sys.Color.OnPrimary] = Colors.Fuchsia;
        var window = DialogTests.Show(picker, 560);
        try
        {
            var cell = picker.GetVisualDescendants().OfType<DateCellButton>().Single(b => Equals(b.Tag, day));
            Assert.Equal(Colors.Teal, Indication(cell));
            picker.SelectedDate = day;
            Assert.Equal(Colors.Fuchsia, Indication(cell));
            picker.Resources[MaterialTokens.Sys.Color.OnPrimary] = Colors.Blue;
            Assert.Equal(Colors.Blue, Indication(cell));
            picker.Foreground = Brushes.Green;
            picker.SelectedDate = null;
            Assert.Equal(Colors.Green, Indication(cell));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SingleSelectionAnimatesAndRetargetsTheLabelButInitializesTheStartContainer()
    {
        using var clock = new MotionTestClockScope();
        var day = new DateOnly(2024, 2, 10);
        var picker = new DatePicker { DisplayedMonth = day, Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker, 560);
        try
        {
            Frames(40);
            var cell = picker.GetVisualDescendants().OfType<DateCellButton>().Single(b => Equals(b.Tag, day));
            var initial = Ink(cell);
            picker.SelectedDate = day;
            Assert.Equal(cell.ContainerColor, Fill(cell));
            Assert.NotEqual(initial, cell.LabelColor);
            Frames(4);
            Assert.NotEqual(initial, Ink(cell));
            Assert.NotEqual(cell.LabelColor, Ink(cell));
            picker.SelectedDate = day.AddDays(2);
            Assert.Equal((byte)0, Fill(cell).A);
            Frames(65);
            Assert.Equal(initial, Ink(cell));
        }
        finally { window.Close(); }
        void Frames(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
    }

    [AvaloniaFact]
    public void RangeInteriorUpdatesImmediatelyAndDisabledSelectedColorsCompositeIndependently()
    {
        using var clock = new MotionTestClockScope();
        var day = new DateOnly(2024, 2, 10);
        var picker = new DateRangePicker { DisplayedMonth = day, IsDateSelectable = d => d != day, Height = 600,
            Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker, 650);
        try
        {
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            var cells = picker.GetVisualDescendants().OfType<DateCellButton>().ToDictionary(b => (DateOnly)b.Tag!);
            picker.SelectedRange = new(day, day.AddDays(3));
            var disabled = cells[day];
            Assert.Equal(1, disabled.Opacity);
            Assert.Equal(97, Ink(disabled).A);
            Assert.Equal(97, Fill(disabled).A);
            Assert.Equal(cells[day.AddDays(1)].LabelColor, Ink(cells[day.AddDays(1)]));
            Assert.Equal(cells[day.AddDays(3)].ContainerColor, Fill(cells[day.AddDays(3)]));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChangingDisplayedYearAnimatesBothYearColorsInTheOpenGrid()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker, 560);
        try
        {
            Frames(40);
            var toggle = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
            ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(toggle)!).Invoke();
            Frames(40);
            var year = picker.GetVisualDescendants().OfType<DateCellButton>().Single(b => Equals(b.Tag, 2025));
            Assert.Equal(((ISolidColorBrush)picker.Foreground!).Color, Indication(year));
            var previous = Ink(year);
            picker.DisplayedMonth = new(2025, 2, 1);
            Frames(5);
            Assert.InRange(Fill(year).A, (byte)1, (byte)254);
            Assert.NotEqual(previous, Ink(year));
            Assert.NotEqual(year.LabelColor, Ink(year));
            Frames(60);
            Assert.Equal(year.ContainerColor, Fill(year));
            Assert.Equal(year.LabelColor, Ink(year));
            Assert.Equal((Color)picker.FindResource(MaterialTokens.Sys.Color.OnPrimary)!, Indication(year));
        }
        finally { window.Close(); }
        void Frames(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
    }

    private static Color Indication(Button cell) =>
        Assert.IsAssignableFrom<ISolidColorBrush>(cell.GetVisualDescendants().OfType<MaterialSurface>().Single().StateLayerBrush).Color;
    private static Color Ink(Button cell) => ((ISolidColorBrush)cell.Foreground!).Color;
    private static Color Fill(Button cell) => ((ISolidColorBrush)cell.Background!).Color;
}
