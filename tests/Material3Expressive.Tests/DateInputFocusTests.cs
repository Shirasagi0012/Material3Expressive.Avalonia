using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Input.TextInput;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateInputFocusTests
{
    [AvaloniaTheory]
    [InlineData("en-US", "Date, MM/DD/YYYY")]
    [InlineData("de-DE", "Datum, DD.MM.YYYY")]
    public void AutomationNameKeepsTheRegionalPatternAndAllowsAnExplicitOverride(string culture, string name)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            Culture = CultureInfo.GetCultureInfo(culture), DisplayMode = DatePickerDisplayMode.Input,
            AutoFocusInput = false, SelectedDate = new(2024, 2, 29)
        };
        var window = DialogTests.Show(picker);
        try
        {
            var input = picker.GetVisualDescendants().OfType<TextBox>().Single();
            var peer = ControlAutomationPeer.CreatePeerForElement(input)!;
            Assert.Equal(name, peer.GetName());
            AutomationProperties.SetName(input, "Custom label");
            input.Text = "123";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Custom label", peer.GetName());
            input.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal(name, peer.GetName());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void InitialFocusUsesUnscaledTimeAndExplicitFocusWorksWithoutAutomaticEntry(bool range, bool automatic)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        Control picker = range ? new DateRangePicker { Height = 400 } : new DatePicker();
        picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Input);
        picker.SetValue(DatePicker.AutoFocusInputProperty, automatic);
        bool Request() => picker is DatePicker single ? single.TryFocusInput() : ((DateRangePicker)picker).TryFocusInput();
        Assert.False(Request());
        var before = new Button { Content = "Before" };
        var window = new AnimationTestWindow(frames, time) { Width = 480, Height = 500 };
        var root = new StackPanel { Children = { before, picker } };
        window.Styles.Add(new MaterialTheme());
        window.Content = root;
        window.AnimationRoot.DurationScale = 0;
        try
        {
            window.Show();
            for (var i = 0; i < 3; i++) { Flush(); frames.AdvanceBy(TimeSpan.FromMilliseconds(16)); }
            Flush(); before.Focus();
            var inputs = picker.GetVisualDescendants().OfType<TextBox>().ToArray();
            Assert.Equal(range ? 2 : 1, inputs.Length);
            Assert.All(inputs, field =>
            {
                var options = TextInputOptions.FromStyledElement(field);
                Assert.Equal(TextInputContentType.Digits, options.ContentType);
                Assert.Equal(TextInputReturnKeyType.Done, options.ReturnKeyType);
                Assert.False(options.ShowSuggestions);
            });
            time.AdvanceBy(TimeSpan.FromMilliseconds(299)); Flush();
            Assert.True(before.IsFocused);
            time.AdvanceBy(TimeSpan.FromMilliseconds(1)); Flush();
            Assert.Equal(automatic, inputs[0].IsFocused);
            Assert.True(Request());
            Assert.True(inputs[0].IsFocused);
            picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Picker); Flush();
            Assert.False(Request());
        }
        finally { window.Close(); }
        void Flush() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutgoingEditorCannotTakeFocusAfterASwitchToCalendar(bool range)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        Control picker = range ? new DateRangePicker { Height = 440 } : new DatePicker();
        picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Input);
        var before = new Button { Content = "Before" };
        var window = new AnimationTestWindow(frames, time) { Width = 480, Height = 540 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new StackPanel { Children = { before, picker } };
        try
        {
            window.Show();
            frames.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            before.Focus();
            var editor = picker.GetVisualDescendants().OfType<TextBox>().First();
            time.AdvanceBy(TimeSpan.FromMilliseconds(275));
            picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Picker);
            Dispatcher.UIThread.RunJobs();
            Assert.True(editor.IsAttachedToVisualTree());
            time.AdvanceBy(TimeSpan.FromMilliseconds(25));
            Dispatcher.UIThread.RunJobs();
            Assert.False(editor.IsFocused);
            Assert.True(before.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DetachingAnInputCancelsItsDelayAndReattachingStartsAFreshOne()
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        var picker = new DatePicker { DisplayMode = DatePickerDisplayMode.Input };
        var before = new Button { Content = "Before" };
        var root = new StackPanel { Children = { before, picker } };
        var window = new AnimationTestWindow(frames, time) { Width = 480, Height = 500 };
        window.Styles.Add(new MaterialTheme());
        window.Content = root;
        window.AnimationRoot.DurationScale = 0;
        try
        {
            window.Show();
            for (var i = 0; i < 3; i++) { Flush(); frames.AdvanceBy(TimeSpan.FromMilliseconds(16)); }
            Flush(); before.Focus();
            time.AdvanceBy(TimeSpan.FromMilliseconds(100)); Flush();
            root.Children.Remove(picker); Flush();
            time.AdvanceBy(TimeSpan.FromMilliseconds(80)); root.Children.Add(picker); Flush();
            time.AdvanceBy(TimeSpan.FromMilliseconds(120)); Flush(); Assert.True(before.IsFocused);
            time.AdvanceBy(TimeSpan.FromMilliseconds(180)); Flush();
            Assert.True(picker.GetVisualDescendants().OfType<TextBox>().Single().IsFocused);
        }
        finally { window.Close(); }
        void Flush() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    }
}
