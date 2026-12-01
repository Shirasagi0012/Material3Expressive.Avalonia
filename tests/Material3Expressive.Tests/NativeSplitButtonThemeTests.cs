using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeSplitButtonThemeTests
{
    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void PrimaryCommandAndMenuInputFollowFluent(bool fluent, bool rtl)
    {
        var before = new Button { Content = "Before" };
        var after = new Button { Content = "After" };
        var command = new RecordingCommand();
        var item = new MenuItem { Header = "Export CSV" };
        var menu = new MenuFlyout { Items = { item } };
        var split = new SplitButton
        {
            Content = "Export",
            Command = command,
            CommandParameter = "allowed",
            Flyout = menu,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        };
        var primaryClicks = 0;
        var menuClicks = 0;
        split.Click += (_, _) => primaryClicks++;
        item.Click += (_, _) => menuClicks++;
        var window = Show(new StackPanel { Children = { before, split, after } }, fluent);
        try
        {
            var (primary, secondary) = Parts(split);
            Assert.Null(split.Theme);
            Assert.Equal(rtl, Center(primary, window).X > Center(secondary, window).X);
            Assert.False(primary.Focusable);
            Assert.False(secondary.Focusable);
            Assert.False(KeyboardNavigation.GetIsTabStop(primary));
            Assert.False(KeyboardNavigation.GetIsTabStop(secondary));
            Assert.Same(command, primary.Command);
            Assert.Equal("allowed", primary.CommandParameter);

            Click(primary, window);
            Assert.Equal(new object?[] { "allowed" }, command.Arguments);
            Assert.Equal(1, primaryClicks);
            Assert.False(menu.IsOpen);

            Click(secondary, window);
            Assert.True(menu.IsOpen);
            Assert.Same(split, menu.Target);
            Assert.Contains(":flyout-open", split.Classes);
            Click(item, window);
            Assert.False(menu.IsOpen);
            Assert.DoesNotContain(":flyout-open", split.Classes);
            Assert.Equal(1, menuClicks);
            Assert.Equal(1, primaryClicks);
            Assert.Single(command.Arguments);

            Assert.True(before.Focus(NavigationMethod.Tab));
            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(split.IsFocused);
            Assert.Contains(":focus-visible", split.Classes);
            var layer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(split));
            Assert.Contains(layer.Children, child => AdornerLayer.GetAdornedElement(child) == split);
            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(after.IsFocused);
            Press(window, Key.Tab, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(split.IsFocused);

            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Assert.Contains(":pressed", split.Classes);
            Assert.Equal(1, primaryClicks);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Assert.DoesNotContain(":pressed", split.Classes);
            Press(window, Key.Enter, PhysicalKey.Enter);
            Assert.Equal(3, primaryClicks);
            Assert.Equal(new object?[] { "allowed", "allowed", "allowed" }, command.Arguments);

            Press(window, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Alt);
            Assert.True(menu.IsOpen);
            Assert.Equal(3, primaryClicks);
            var popupRoot = TopLevel.GetTopLevel(item)!;
            Press(popupRoot, Key.Down, PhysicalKey.ArrowDown);
            popupRoot.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Layout(window);
            Assert.False(menu.IsOpen);
            Assert.Equal(2, menuClicks);
            Assert.True(split.IsFocused);
            Assert.Equal(3, primaryClicks);

            // The 12.1.5 menu selects on key down. The overlay restores focus to SplitButton,
            // whose native Enter key-up handler then runs the primary action.
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Equal(4, primaryClicks);
            Assert.Equal(4, command.Arguments.Count);

            split.CommandParameter = "blocked";
            Layout(window);
            Assert.False(split.IsEffectivelyEnabled);
            Assert.False(primary.IsEffectivelyEnabled);
            Assert.False(secondary.IsEffectivelyEnabled);
            Click(primary, window);
            Click(secondary, window);
            Assert.False(menu.IsOpen);
            Assert.Equal(4, primaryClicks);
            Assert.Equal(4, command.Arguments.Count);

            command.AllowBlocked = true;
            command.NotifyCanExecuteChanged();
            Layout(window);
            Assert.True(split.IsEffectivelyEnabled);
            Click(primary, window);
            Assert.Equal(5, primaryClicks);
            Assert.Equal("blocked", command.Arguments[^1]);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MaterialSegmentsUseIndependentStateLayersAndReadableThemeColors()
    {
        var flyout = new Flyout { Content = "Options" };
        var split = new ToggleSplitButton { Content = "Pin", Flyout = flyout };
        var reference = new ToggleSplitButton { Content = "Other" };
        var window = Show(new StackPanel { Children = { split, reference } });
        try
        {
            var (primary, secondary) = Parts(split);
            var primaryLayer = Part<Border>(primary, "PART_StateLayer");
            var secondaryLayer = Part<Border>(secondary, "PART_StateLayer");
            var label = Assert.Single(Part<ContentPresenter>(primary, "PART_ContentPresenter")
                .GetVisualDescendants().OfType<TextBlock>());
            var chevron = Assert.IsType<MaterialSymbol>(secondary.Content);
            var position = Center(primary, window);
            window.MouseMove(position);
            Layout(window);
            Assert.InRange(primaryLayer.Opacity, 0.01, 0.99);
            Assert.Equal(0, secondaryLayer.Opacity);
            var hover = primaryLayer.Opacity;
            window.MouseDown(position, MouseButton.Left);
            Layout(window);
            Assert.True(primaryLayer.Opacity > hover);
            Assert.Equal(0, secondaryLayer.Opacity);
            window.MouseUp(position, MouseButton.Left);
            Layout(window);
            Assert.True(split.IsChecked);
            Assert.NotEqual(Brush(reference.Background), Brush(split.Background));

            split.Focus(NavigationMethod.Tab);
            window.MouseMove(new Point(window.Bounds.Width - 1, window.Bounds.Height - 1));
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Layout(window);
            Assert.True(primaryLayer.Opacity > hover);
            Assert.Equal(0, secondaryLayer.Opacity);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Assert.False(split.IsChecked);

            Click(secondary, window);
            Assert.True(flyout.IsOpen);
            Assert.True(secondaryLayer.Opacity > hover);
            Assert.Equal(primaryLayer.Opacity, secondaryLayer.Opacity);
            split.IsEnabled = false;
            Layout(window);
            Assert.Equal(0, primaryLayer.Opacity);
            Assert.Equal(0, secondaryLayer.Opacity);
            flyout.Hide();

            Color? previousDisabled = null;
            Color? previousChecked = null;
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                split.IsEnabled = true;
                split.IsChecked = true;
                Layout(window);
                var checkedColor = Brush(split.Foreground);
                Assert.Equal(byte.MaxValue, checkedColor.A);
                Assert.Equal(checkedColor, Brush(label.Foreground));
                Assert.Equal(checkedColor, Brush(chevron.GetValue(TextElement.ForegroundProperty)));
                Assert.NotEqual(Brush(split.Background), checkedColor);
                Assert.NotEqual(previousChecked, checkedColor);
                previousChecked = checkedColor;

                split.IsEnabled = false;
                Layout(window);
                var disabledColor = Brush(split.Foreground);
                Assert.InRange(disabledColor.A, (byte)1, (byte)254);
                Assert.Equal(disabledColor, Brush(label.Foreground));
                Assert.Equal(disabledColor, Brush(chevron.GetValue(TextElement.ForegroundProperty)));
                Assert.NotEqual(Brush(split.Background), disabledColor);
                Assert.NotEqual(previousDisabled, disabledColor);
                previousDisabled = disabledColor;
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LocalPropertiesAndThemeOverrideTheDefaultAndCanBeCleared()
    {
        var contentTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock { Text = $"Open {value}" });
        var split = new SplitButton
        {
            Content = "report",
            ContentTemplate = contentTemplate,
            Padding = new Thickness(9, 2, 5, 4),
            BorderBrush = Brushes.Orange,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8, 9, 10, 11),
            Foreground = Brushes.Blue,
        };
        var window = Show(split);
        try
        {
            var (primary, secondary) = Parts(split);
            Assert.Equal(split.Padding, primary.Padding);
            Assert.Equal(split.BorderThickness, secondary.BorderThickness);
            Assert.Same(split.BorderBrush, primary.BorderBrush);
            Assert.Equal(new CornerRadius(8, 4, 4, 11), primary.CornerRadius);
            Assert.Equal(new CornerRadius(4, 9, 10, 4), secondary.CornerRadius);
            var presenter = Part<ContentPresenter>(primary, "PART_ContentPresenter");
            Assert.Same(contentTemplate, presenter.ContentTemplate);
            var label = Assert.IsType<TextBlock>(presenter.Child);
            Assert.Equal("Open report", label.Text);
            Assert.Equal(Colors.Blue, Brush(label.Foreground));
            split.IsEnabled = false;
            Layout(window);
            Assert.Equal(Colors.Blue, Brush(label.Foreground));
            split.ClearValue(TemplatedControl.ForegroundProperty);
            Layout(window);
            Assert.NotEqual(Colors.Blue, Brush(label.Foreground));

            var custom = new ControlTheme(typeof(SplitButton));
            custom.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<SplitButton>((_, _) => new Border { Name = "LocalSplitTemplate" })));
            split.Theme = custom;
            Layout(window);
            Assert.NotNull(Part<Border>(split, "LocalSplitTemplate"));
            split.ClearValue(StyledElement.ThemeProperty);
            Layout(window);
            Assert.NotSame(primary, Parts(split).Primary);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OrdinaryFlyoutKeyboardDismissalAndToggleAutomationFollowFluent(bool fluent)
    {
        var body = new TextBlock { Text = "Flyout text" };
        var flyout = new Flyout { Content = body };
        var command = new RecordingCommand();
        var split = new ToggleSplitButton
        {
            Content = "Pin",
            Flyout = flyout,
            Command = command,
            CommandParameter = "allowed",
        };
        var checkedChanges = new List<bool>();
        var observedByClick = new List<bool>();
        var handleClick = false;
        split.IsCheckedChanged += (_, _) => checkedChanges.Add(split.IsChecked);
        split.Click += (_, e) =>
        {
            observedByClick.Add(split.IsChecked);
            e.Handled = handleClick;
        };
        var window = Show(split, fluent);
        try
        {
            var (primary, secondary) = Parts(split);
            Assert.False(window.TryFindResource(typeof(ToggleSplitButton), out _));
            Assert.True(split.Focus(NavigationMethod.Tab));
            var peer = Assert.IsType<ToggleSplitButtonAutomationPeer>(ControlAutomationPeer.CreatePeerForElement(split));
            Assert.Equal(AutomationControlType.SplitButton, peer.GetAutomationControlType());
            var toggle = Assert.IsAssignableFrom<IToggleProvider>(peer);
            var expand = Assert.IsAssignableFrom<IExpandCollapseProvider>(peer);
            var invoke = Assert.IsAssignableFrom<IInvokeProvider>(peer);
            Assert.Equal(ToggleState.Off, toggle.ToggleState);

            Click(primary, window);
            Assert.True(split.IsChecked);
            Assert.Contains(":checked", split.Classes);
            Assert.Equal(ToggleState.On, toggle.ToggleState);
            Assert.Equal(new object?[] { "allowed" }, command.Arguments);
            Assert.Equal(new[] { true }, checkedChanges);
            Assert.Equal(checkedChanges, observedByClick);

            handleClick = true;
            Click(primary, window);
            Assert.False(split.IsChecked);
            Assert.Single(command.Arguments);
            Assert.Equal(new[] { true, false }, checkedChanges);
            Assert.Equal(checkedChanges, observedByClick);
            handleClick = false;

            Assert.True(split.Focus(NavigationMethod.Tab));
            Press(window, Key.Space, PhysicalKey.Space);
            Assert.True(split.IsChecked);
            Assert.Equal(new[] { true, false, true }, checkedChanges);
            Assert.Equal(checkedChanges, observedByClick);
            Assert.Equal(new object?[] { "allowed", "allowed" }, command.Arguments);

            Press(window, Key.F4, PhysicalKey.F4);
            Assert.True(flyout.IsOpen);
            Assert.True(body.IsEffectivelyVisible);
            Assert.Equal(ExpandCollapseState.Expanded, expand.ExpandCollapseState);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(flyout.IsOpen);
            Assert.True(split.IsFocused);
            Assert.True(split.IsChecked);

            Click(secondary, window);
            Assert.True(flyout.IsOpen);
            Assert.Equal(new[] { true, false, true }, checkedChanges);
            Assert.Equal(checkedChanges, observedByClick);
            Assert.Equal(2, command.Arguments.Count);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(flyout.IsOpen);
            Assert.True(split.IsFocused);
            Assert.Equal(ExpandCollapseState.Collapsed, expand.ExpandCollapseState);
            expand.Expand();
            Assert.True(flyout.IsOpen);
            expand.Collapse();
            Assert.False(flyout.IsOpen);
            invoke.Invoke();
            Assert.False(split.IsChecked);
            toggle.Toggle();
            Assert.True(split.IsChecked);
            Assert.Equal(new object?[] { "allowed", "allowed", "allowed", "allowed" }, command.Arguments);
        }
        finally
        {
            window.Close();
        }
    }

    private static (Button Primary, Button Secondary) Parts(SplitButton owner) =>
        (Part<Button>(owner, "PART_PrimaryButton"), Part<Button>(owner, "PART_SecondaryButton"));

    private static T Part<T>(TemplatedControl owner, string name) where T : Control =>
        Assert.Single(owner.GetVisualDescendants().OfType<T>(),
            control => control.TemplatedParent == owner && control.Name == name);

    private static Color Brush(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Point Center(Control control, TopLevel root) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)!.Value;

    private static void Click(Control control, Window window)
    {
        var root = TopLevel.GetTopLevel(control)!;
        var position = Center(control, root);
        root.MouseMove(position);
        root.MouseDown(position, MouseButton.Left);
        root.MouseUp(position, MouseButton.Left);
        Layout(window);
    }

    private static void Press(TopLevel root, Key key, PhysicalKey physicalKey,
        RawInputModifiers modifiers = RawInputModifiers.None)
    {
        root.KeyPress(key, modifiers, physicalKey, null);
        root.KeyRelease(key, modifiers, physicalKey, null);
        Layout(root);
    }

    private static void Layout(TopLevel root)
    {
        Dispatcher.UIThread.RunJobs();
        root.UpdateLayout();
    }

    private static Window Show(Control content, bool fluent = false)
    {
        var window = new MotionTestWindow { Width = 480, Height = 320, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(fluent ? new FluentTheme() : new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private sealed class RecordingCommand : ICommand
    {
        public List<object?> Arguments { get; } = [];
        public bool AllowBlocked { get; set; }

        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => AllowBlocked || Equals(parameter, "allowed");
        public void Execute(object? parameter) => Arguments.Add(parameter);
        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
