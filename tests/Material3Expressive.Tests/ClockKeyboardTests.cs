using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Sys = Material3Expressive.Tokens.MaterialTokens.Sys;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Tests;

public class ClockKeyboardTests
{
    [AvaloniaFact]
    public void DialGroupFollowsCommittedLabelsAndReportsOnlyItsCurrentSelector()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = true, SelectedTime = new(3, 55), Layout = TimePickerLayout.Vertical };
        var previous = CultureInfo.CurrentUICulture;
        Window? window = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            window = DialogTests.Show(picker);
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var peer = ControlAutomationPeer.CreatePeerForElement(dial);
            Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
            var group = Assert.IsAssignableFrom<ISelectionProvider>(peer);
            Assert.False(group.CanSelectMultiple);
            var hour = ControlAutomationPeer.CreatePeerForElement(dial.Labels[3]);
            Assert.Equal("选择小时", peer.GetName());
            Assert.Equal(24, peer.GetChildren().Count);
            Assert.Same(group, hour.GetProvider<ISelectionItemProvider>()!.SelectionContainer);
            Assert.Same(hour, Assert.Single(group.GetSelection()));
            picker.Selection = TimeSelection.Minute;
            Flush(window);
            Assert.Equal("选择小时", peer.GetName());
            Assert.Contains(hour, peer.GetChildren());
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal("选择分钟", peer.GetName());
            Assert.Equal(12, peer.GetChildren().Count);
            Assert.DoesNotContain(hour, peer.GetChildren());
            Assert.Null(hour.GetProvider<ISelectionItemProvider>()!.SelectionContainer);
            var minute = ControlAutomationPeer.CreatePeerForElement(dial.Labels[11]);
            Assert.Same(group, minute.GetProvider<ISelectionItemProvider>()!.SelectionContainer);
            for (var i = 0; i < 60; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Same(minute, Assert.Single(group.GetSelection()));
            AutomationProperties.SetName(dial, "Custom dial");
            picker.Selection = TimeSelection.Hour;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal("Custom dial", peer.GetName());
            Assert.Equal(24, peer.GetChildren().Count);
            // Is24Hour rebuilds the dial together with the period controls.
            picker.Is24Hour = false;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Empty(peer.GetChildren());
            Assert.Empty(group.GetSelection());
            var next = Assert.Single(picker.GetVisualDescendants().OfType<ClockFace>());
            Assert.NotSame(dial, next);
            var current = ControlAutomationPeer.CreatePeerForElement(next);
            Assert.Equal("选择小时", current.GetName());
            Assert.Equal(12, current.GetChildren().Count);
            Assert.All(current.GetChildren(), item =>
                Assert.Same(current, item.GetProvider<ISelectionItemProvider>()!.SelectionContainer));
        }
        finally { window?.Close(); CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaTheory]
    [InlineData("ar-EG", true, "١٢", "٥٥")]
    [InlineData("fa-IR", false, "۱۲", "۵۵")]
    public void LocalizedDialTicksExposeTheCorrectHourOrMinuteToAutomation(
        string locale, bool clock24, string twelve, string fiftyFive)
    {
        using var clock = new MotionTestClockScope();
        var culture = CultureInfo.GetCultureInfo(locale);
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        Window? window = null;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
            var picker = new TimePicker { Is24Hour = clock24, SelectedTime = new(12, 55), Layout = TimePickerLayout.Vertical };
            window = DialogTests.Show(picker);
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var hour = dial.Labels[clock24 ? 12 : 0];
            Assert.Equal(twelve, hour.Content);
            Assert.Equal(DateTimeStrings.Get(clock24 ? "TimePicker24HourSuffix" : "TimePickerHourSuffix", culture, 12),
                ControlAutomationPeer.CreatePeerForElement(hour)!.GetName());
            picker.Selection = TimeSelection.Minute; Flush(window);
            Assert.Same(hour, dial.Labels[clock24 ? 12 : 0]);
            Assert.Equal(twelve, hour.Content);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            var minute = dial.Labels[11];
            Assert.Equal(fiftyFive, minute.Content);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSuffix", culture, 55),
                ControlAutomationPeer.CreatePeerForElement(minute)!.GetName());
        }
        finally
        {
            window?.Close();
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void ArrowKeysLoopBothRingsWithoutChangingTime_AndKeyUpCommits(bool clock24, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = clock24, SelectedTime = new(11, 55),
            Layout = TimePickerLayout.Vertical, FlowDirection = rtl ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight };
        var window = DialogTests.Show(picker);
        var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
        var labels = dial.Labels.ToArray();
        Assert.All(labels, b => Assert.False(b.Focusable));
        dial.Activate(); Flush(window);
        Assert.True(labels[11].IsFocused);
        Press(Key.Right); Assert.True(labels[clock24 ? 12 : 0].IsFocused);
        Assert.Equal(new TimeOnly(11, 55), picker.SelectedTime);
        Press(Key.Enter); Assert.Equal(new TimeOnly(11, 55), picker.SelectedTime);
        window.KeyRelease(Key.Enter, Avalonia.Input.RawInputModifiers.None, PhysicalKey.None, null); Flush(window);
        Assert.Equal(new TimeOnly(clock24 ? 12 : 0, 55), picker.SelectedTime);
        Assert.Equal(TimeSelection.Hour, picker.Selection);
        for (int i = 0; i < 12; i++) Press(Key.Down);
        Assert.True(labels[0].IsFocused);
        Press(Key.Up); Assert.True(labels[^1].IsFocused);
        window.Close();
        void Press(Key key) { window.KeyPress(key, Avalonia.Input.RawInputModifiers.None, PhysicalKey.None, null); Flush(window); }
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void SelectorsActivateTheSelectedTick_AndTabEscapesTheDial(bool clock24)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = clock24, SelectedTime = new(23, 58), Layout = TimePickerLayout.Vertical };
        var after = new Button { Content = "After" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, after } });
        var hour = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_HourSelector");
        var minute = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_MinuteSelector");
        hour.Focus(NavigationMethod.Tab); ClickKey();
        var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
        Assert.True(dial.Labels.Single(b => Equals(b.Content, clock24 ? "23" : "11")).IsFocused);
        Tab(false); Assert.True(minute.IsFocused);
        ClickKey();
        Assert.Equal(TimeSelection.Minute, picker.Selection);
        Assert.True(dial.Labels.Single(b => Equals(b.Content, "0")).IsFocused);
        Tab(true); Assert.True(minute.IsFocused);
        ClickKey(); Tab(false);
        if (clock24) Assert.True(after.IsFocused);
        else Assert.True(picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, DateTimeStrings.Get("TimePickerAM"))).IsFocused);
        window.Close();
        void ClickKey()
        {
            var selector = window.FocusManager!.GetFocusedElement();
            window.KeyPress(Key.Enter, 0, PhysicalKey.None, null);
            window.KeyRelease(Key.Enter, 0, PhysicalKey.None, null);
            Flush(window);
            Assert.Same(selector, window.FocusManager.GetFocusedElement());
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
        }
        void Tab(bool shift) { window.KeyPress(Key.Tab, shift ? Avalonia.Input.RawInputModifiers.Shift : 0, PhysicalKey.None, null); Flush(window); }
    }

    [AvaloniaTheory]
    [InlineData(TimePickerVariant.Standard)]
    [InlineData(TimePickerVariant.Vibrant)]
    public void SelectorFocusUsesSurfaceContentColorAndOnlyVibrantSelectionHasABorder(TimePickerVariant variant)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Variant = variant, Is24Hour = true, SelectedTime = new(11, 55) };
        picker.Resources[Sys.Color.OnPrimaryContainer] = Colors.Lime;
        picker.Resources[Sys.Color.OnSurface] = Colors.Tomato;
        picker.Resources[Sys.Color.SurfaceContainerLowest] = Colors.AliceBlue;
        picker.Resources[Sys.Color.SurfaceContainerHighest] = Colors.Bisque;
        var window = DialogTests.Show(picker);
        try
        {
            var selectors = picker.GetVisualDescendants().OfType<TimeSelectorButton>().ToArray();
            var hour = selectors.Single(b => b.Name == "PART_HourSelector");
            var minute = selectors.Single(b => b.Name == "PART_MinuteSelector");
            Assert.True(hour.Focus(NavigationMethod.Tab));
            Flush(window);
            var vibrant = variant == TimePickerVariant.Vibrant;
            Assert.Equal(new Thickness(vibrant ? 2 : 0), hour.BorderThickness);
            Assert.Equal(vibrant ? Colors.Tomato : Colors.Lime, Ink(hour));
            Assert.True(minute.Focus(NavigationMethod.Tab));
            Flush(window);
            Assert.Equal(default, minute.BorderThickness);
            Assert.Equal(Colors.Tomato, Ink(minute));
            picker.Resources[Sys.Color.OnSurface] = Colors.Gold;
            Flush(window);
            Assert.Equal(Colors.Gold, Ink(minute));
            picker.Selection = TimeSelection.Minute;
            Assert.True(minute.IsSelected);
            Assert.Equal(Colors.Gold, Ink(minute)); // The visual state follows the dial commit.
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal(new Thickness(vibrant ? 2 : 0), minute.BorderThickness);
            Assert.Equal(vibrant ? Colors.Gold : Colors.Lime, Ink(minute));
            Assert.Equal(default, hour.BorderThickness);
        }
        finally { window.Close(); }

        static Color Ink(Button selector) => Assert.IsAssignableFrom<ISolidColorBrush>(
            selector.GetVisualDescendants().OfType<MaterialSurface>().Single().StateLayerBrush).Color;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PendingSelectorActivationDoesNotStealFocusFromAnotherControl(bool moveAfterFrame)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = true, SelectedTime = new(11, 55), Layout = TimePickerLayout.Vertical };
        var after = new Button { Content = "After" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, after } });
        try
        {
            var minute = picker.GetVisualDescendants().OfType<TimeSelectorButton>().Single(b => b.Name == "PART_MinuteSelector");
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var labels = dial.Labels.ToArray();
            Assert.True(minute.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Enter, 0, PhysicalKey.None, null);
            window.KeyRelease(Key.Enter, 0, PhysicalKey.None, null);
            Flush(window);
            Assert.Equal(TimeSelection.Minute, picker.Selection);
            Assert.Equal(labels, dial.GetVisualDescendants().OfType<Button>());
            if (moveAfterFrame)
            {
                MotionTestClockScope.CurrentFrameSource!.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Normal);
                Assert.Equal(12, dial.Labels.Count);
                Assert.True(minute.IsFocused);
            }
            Assert.True(after.Focus(NavigationMethod.Tab));
            if (!moveAfterFrame) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.True(after.IsFocused);
            Assert.All(dial.Labels, label => Assert.False(label.Focusable));
            picker.SelectedTime = new(13, 5);
            Flush(window);
            Assert.True(after.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TouchSelectorDoesNotTakeDialFocus_AndLaterKeyboardActivationUsesCurrentValue()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = true, SelectedTime = new(11, 55), Layout = TimePickerLayout.Vertical };
        var window = DialogTests.Show(picker);
        var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
        dial.Activate();
        var minute = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_MinuteSelector");
        // Button.OnPointerReleased checks the renderer's hit-test scene, even when events are
        // raised directly. Layout alone leaves this dependent on the wall-clock render timer.
        // Complete actual rendering before injecting touch; no motion frame is advanced.
        using (window.CaptureRenderedFrame()) { }
        Assert.NotEmpty(minute.GetVisualsAt(new Point(24, 24)));
        var point = minute.TranslatePoint(new Avalonia.Point(24, 24), window)!.Value;
        using var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        minute.RaiseEvent(new PointerPressedEventArgs(minute, pointer, window, point, 0,
            new PointerPointProperties(Avalonia.Input.RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        minute.RaiseEvent(new PointerReleasedEventArgs(minute, pointer, window, point, 1,
            new PointerPointProperties(0, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
        Flush(window);
        Assert.Equal(TimeSelection.Minute, picker.Selection);
        Assert.All(dial.Labels, b => Assert.False(b.IsFocused));
        minute.Focus(NavigationMethod.Tab);
        window.KeyPress(Key.Enter, 0, PhysicalKey.None, null); window.KeyRelease(Key.Enter, 0, PhysicalKey.None, null); Flush(window);
        Assert.True(minute.IsFocused);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Flush(window);
        Assert.True(dial.Labels.Single(b => Equals(b.Content, "55")).IsFocused);
        picker.SelectedTime = new(11, 10); Flush(window);
        Assert.True(dial.Labels.Single(b => Equals(b.Content, "10")).IsFocused);
        window.Close();
    }

    static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
}
