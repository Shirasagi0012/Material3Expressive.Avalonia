using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class ButtonGroupTests
{
    [AvaloniaFact]
    public void StandaloneOverflowIndicatorTogglesCurrentStateAndRoutesStyleToTheButton()
    {
        using var clock = new MotionTestClockScope();
        var first = new ButtonGroupMenuState();
        var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
        var indicator = new ButtonGroupOverflowIndicator
        {
            MenuState = first, InteractionSource = source, Description = "Actions",
            ContainerColor = Colors.Blue, ContentColor = Colors.Yellow,
            DisabledContainerColor = Colors.Gray, DisabledContentColor = Colors.Red,
            Shape = new Material3Expressive.Foundation.Rendering.CutCornerShape()
        };
        var window = DialogTests.Show(new Canvas { Children = { indicator } });
        try
        {
            Flush(window);
            var button = Assert.Single(indicator.GetVisualDescendants().OfType<IconButton>());
            var tooltip = Assert.Single(indicator.GetVisualDescendants().OfType<TooltipBox>());
            Assert.Equal("Actions", Avalonia.Automation.AutomationProperties.GetName(button));
            Assert.Equal("Actions", Assert.IsType<PlainTooltip>(tooltip.Tooltip).Content);
            Assert.Same(source, button.InteractionSource);
            Assert.Same(indicator.Shape, MaterialButton.GetShape(button));
            Assert.Equal(Colors.Blue, Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color);
            Assert.Equal(Colors.Yellow, Assert.IsAssignableFrom<ISolidColorBrush>(button.Foreground).Color);
            Click(window, button);
            Assert.True(first.IsShowing);
            var second = new ButtonGroupMenuState(initialIsShowing: true);
            indicator.MenuState = second;
            Click(window, button);
            Assert.False(second.IsShowing);
            Assert.True(first.IsShowing);
            indicator.IsEnabled = false;
            Click(window, button);
            Assert.False(second.IsShowing);
            Assert.True(tooltip.IsEffectivelyEnabled);
            Assert.False(button.IsEffectivelyEnabled);
            Assert.Equal(Colors.Gray, Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color);
            Assert.Equal(Colors.Red, Assert.IsAssignableFrom<ISolidColorBrush>(button.Foreground).Color);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("zh-CN", "更多选项")]
    [InlineData("zh-TW", "更多選項")]
    [InlineData("zh-Hant-TW", "更多選項")]
    [InlineData("zh-Hans-CN", "更多选项")]
    [InlineData("he-IL", "אפשרויות נוספות")]
    [InlineData("id-ID", "Opsi lainnya")]
    [InlineData("en-US", "More options")]
    public void OverflowDescriptionUsesTheDesktopTranslationAndCanBeRestored(string culture, string expected)
    {
        var original = System.Globalization.CultureInfo.CurrentUICulture;
        using var clock = new MotionTestClockScope();
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
            var indicator = new ButtonGroupOverflowIndicator();
            var window = DialogTests.Show(indicator);
            try
            {
                Flush(window);
                var button = Assert.Single(indicator.GetVisualDescendants().OfType<IconButton>());
                Assert.Equal(expected, Avalonia.Automation.AutomationProperties.GetName(button));
                indicator.Description = "Other actions";
                Assert.Equal("Other actions", Avalonia.Automation.AutomationProperties.GetName(button));
                indicator.ClearValue(ButtonGroupOverflowIndicator.DescriptionProperty);
                Assert.Equal(expected, Avalonia.Automation.AutomationProperties.GetName(button));
                Click(window, button);
                Assert.Null(indicator.MenuState);
            }
            finally { window.Close(); }
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = original; }
    }

    [AvaloniaFact]
    public void EmptyGroupRecomputesItsMinimumHeightWithoutChangingAvailableHeight()
    {
        using var clock = new MotionTestClockScope();
        var group = new ButtonGroup();
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window);
            Assert.Equal(0, group.Layout!.Row.Bounds.Height);
            group.MinHeight = 64; Flush(window);
            Assert.Equal(64, group.Layout.Row.Bounds.Height);
            group.MinHeight = 16; Flush(window);
            Assert.Equal(16, group.Layout.Row.Bounds.Height);
            group.MinHeight = 0; Flush(window);
            Assert.Equal(0, group.Layout.Row.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GroupMinimumReachesDirectContentAndInnerAlignmentRemainsLocal()
    {
        using var clock = new MotionTestClockScope();
        var group = new ButtonGroup { MaxWidth = 600 };
        var action = new ButtonGroupAction { Label = "Edit" };
        var stretch = new Marker(24, 18);
        var direct = new Marker(24, 18) { VerticalAlignment = VerticalAlignment.Center, Height = 18 };
        var centered = new Marker(24, 18) { VerticalAlignment = VerticalAlignment.Center, Height = 18 };
        var nested = new ConstraintBox { Width = 24, Height = 18 };
        var aware = new ConstraintBox { Width = 24, PropagateMinConstraints = true, Children = { nested } };
        var native = new MinimumProbe { Width = 24, Height = 18 };
        group.Items.Add(action);
        foreach (var control in new Control[] { stretch, direct, new Grid { Children = { centered } }, aware, native })
            group.Items.Add(new ButtonGroupCustomItem { Content = control });
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window);
            var button = action.ActionButton!;
            var layout = button.GetVisualDescendants().OfType<ButtonLayout>().Single();
            var painted = layout.Child!;
            var natural = painted.Bounds.Height;
            group.MinHeight = 64;
            Flush(window);
            Assert.Equal((64d, 64d, 64d), (stretch.Bounds.Height, painted.Bounds.Height, nested.Bounds.Height));
            // The fixed Core measures the custom root itself at the row's minimum.
            // A wrapping Grid owns the alignment of its inner leaf.
            Assert.Equal((64d, 0d, 18d), (direct.Bounds.Height, direct.Bounds.Y, direct.Height));
            Assert.Equal((18d, 23d), (centered.Bounds.Height, centered.Bounds.Y));
            Assert.Equal(18, nested.Height);
            Assert.Equal(64, native.Bounds.Height);
            Assert.Equal(64d, native.Minimum);
            Assert.Null(Lookahead.GetSnapshot(aware));
            group.MinHeight = 0;
            Flush(window);
            Assert.Equal((18d, natural, 18d), (stretch.Bounds.Height, painted.Bounds.Height, nested.Bounds.Height));
            Assert.Equal(18d, direct.Bounds.Height);
            Assert.False(direct.IsSet(Control.MinHeightProperty));
            Assert.Equal(18, native.Bounds.Height);
            Assert.Null(native.Minimum);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReleasingWeightRestoresIntrinsicWidthAndObservesLiveChildChanges()
    {
        using var clock = new MotionTestClockScope();
        var group = new ButtonGroup { MaxWidth = 160 };
        var child = new Border { Width = 32, Height = 24 };
        var item = new ButtonGroupCustomItem { Weight = 1, Content = child };
        group.Items.Add(item);
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window);
            Assert.Equal(160, child.Bounds.Width);
            child.Width = 53;
            item.Weight = double.NaN;
            Flush(window);
            Assert.Equal(53, group.Bounds.Width);
            Assert.Equal(53, child.Bounds.Width);
            child.Width = 21;
            Flush(window);
            Assert.Equal(21, group.Bounds.Width);
            Assert.Equal(21, child.Bounds.Width);
            child.Width = 74;
            Flush(window);
            Assert.Equal(74, group.Bounds.Width);
            Assert.Equal(74, child.Bounds.Width);
            item.Weight = 1;
            group.MaxWidth = 12;
            Flush(window);
            Assert.Equal(12, child.Bounds.Width);
            item.Content = null;
            Flush(window);
            Assert.False(child.IsSet(Control.MinWidthProperty));
            Assert.False(child.IsSet(Control.MaxWidthProperty));
            Assert.Equal(74, child.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GroupMinimumOnlyReachesDirectButtonTemplatesAndClearsWithTheGroup()
    {
        using var clock = new MotionTestClockScope();
        var direct = new Button { Content = "Edit", VerticalAlignment = VerticalAlignment.Center };
        var nested = new Button { Content = "Save", VerticalAlignment = VerticalAlignment.Center };
        var group = new ButtonGroup { MaxWidth = 600 };
        group.Items.Add(new ButtonGroupCustomItem { Content = direct });
        group.Items.Add(new ButtonGroupCustomItem { Content = new Border { Child = nested } });
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window);
            var natural = Height(direct);
            Assert.Equal(natural, Height(nested));
            Assert.True(natural < 64);

            group.MinHeight = 64;
            Flush(window);
            Assert.Equal(64, Height(direct));
            Assert.Equal(natural, Height(nested));

            group.MinHeight = 0;
            Flush(window);
            Assert.Equal(natural, Height(direct));
            Assert.Equal(natural, Height(nested));
        }
        finally { window.Close(); }

        static double Height(Button button) => button.GetVisualDescendants().OfType<ButtonLayout>().Single().Child!.Bounds.Height;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingMinimumWidthRecomputesArrangementWithoutChangingMaximum(bool weighted)
    {
        using var clock = new MotionTestClockScope();
        var group = Blocks(400);
        group.HorizontalArrangement = MaterialHorizontalArrangement.End;
        if (weighted)
        {
            group.MaxWidth = double.PositiveInfinity;
            foreach (var item in group.Items.Cast<ButtonGroupItem>()) item.Weight = 1;
        }
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window);
            var first = (ButtonGroupItem)group.Items[0]!;
            group.MinWidth = 300;
            Flush(window);
            Assert.Equal(300, group.Layout!.Row.Bounds.Width);
            Assert.Equal(weighted ? 0 : 172, first.TranslatePoint(default, group.Layout.Row)!.Value.X);
            group.MinWidth = 0;
            Flush(window);
            Assert.Equal(weighted ? 0 : 128, group.Layout.Row.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("First\nSecond")]
    [InlineData("First\r\nSecond")]
    [InlineData("First\u2028Second")]
    public void BuiltInLabelsLimitHardBreaksWithoutChangingSourceOrMenuText(string text)
    {
        using var clock = new MotionTestClockScope();
        ButtonGroupAction[] actions = [new() { Label = text }, new ButtonGroupToggleAction { Label = text }];
        var group = new ButtonGroup();
        foreach (var action in actions)
            group.Items.Add(action);
        var window = DialogTests.Show(group);
        try
        {
            Flush(window);
            foreach (var action in actions)
            {
                var label = Assert.Single(action.ActionButton!.GetVisualDescendants().OfType<TextBlock>());
                Assert.Equal(text, label.Text);
                Assert.Single(label.TextLayout.TextLines);
                Assert.Equal(1, label.MaxLines);
                Assert.False(label.ClipToBounds);
                Assert.Equal(TextTrimming.None, label.TextTrimming);
                action.Label = "Updated\nStill hidden";
                Flush(window);
                Assert.Equal(action.Label, label.Text);
                Assert.Single(label.TextLayout.TextLines);
            }

            group.MaxWidth = 20;
            Flush(window);
            Assert.Equal(actions.Select(action => action.Label),
                group.Layout!.Menu.Items.OfType<DropdownMenuItem>().Select(item => item.Content));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HiddenLinesDoNotIncreaseIntrinsicWidthOrOverflowEarlier()
    {
        using var clock = new MotionTestClockScope();
        var multiline = new ButtonGroupAction { Label = "First\nA much longer hidden second line" };
        var singleLine = new ButtonGroupAction { Label = "First" };
        var group = new ButtonGroup { Items = { multiline, singleLine } };
        var window = DialogTests.Show(group);
        try
        {
            Flush(window);
            Assert.Equal(singleLine.Bounds.Size, multiline.Bounds.Size);
            var width = group.Bounds.Width;
            group.MaxWidth = width; Flush(window);
            Assert.Equal(2, group.Layout!.VisibleCount);
            multiline.Label = "First\nAnother still longer hidden line that must not affect intrinsic width";
            Flush(window);
            Assert.Equal(width, group.Bounds.Width);
            Assert.Equal(2, group.Layout.VisibleCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompressedActionAndToggleLabelsRemainOnOneLine()
    {
        using var clock = new MotionTestClockScope();
        ButtonGroupAction[] actions =
        [
            new() { Label = "Another action", CompressionLimit = 80 },
            new() { Label = "Press this action" },
            new ButtonGroupToggleAction { Label = "More actions", CompressionLimit = 80 }
        ];
        var group = new ButtonGroup { ExpandedRatio = 1 };
        foreach (var action in actions)
            group.Items.Add(action);
        var window = DialogTests.Show(group);
        try
        {
            Flush(window);
            var originalWidths = actions.Select(action => action.Bounds.Width).ToArray();
            var pressedButton = actions[1].ActionButton!;
            var center = pressedButton.TranslatePoint(
                new Point(pressedButton.Bounds.Width / 2, pressedButton.Bounds.Height / 2), window)!.Value;
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            Advance(clock, window, 40);

            Assert.True(actions[0].Bounds.Width < originalWidths[0]);
            Assert.True(actions[2].Bounds.Width < originalWidths[2]);
            foreach (var action in actions)
            {
                var label = Assert.Single(action.ActionButton!.GetVisualDescendants().OfType<TextBlock>());
                Assert.Single(label.TextLayout.TextLines);
            }
            window.MouseUp(center, MouseButton.Left);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CommandExecutesOnceAndCanExecuteUpdatesBothPresentations()
    {
        using var clock = new MotionTestClockScope();
        var executions = 0;
        var enabled = true;
        var command = new RelayCommand(() => executions++, () => enabled);
        var action = new ButtonGroupAction { Label = "Run", Command = command };
        var group = new ButtonGroup { Items = { action } };
        var window = DialogTests.Show(group);
        Flush(window);
        Click(window, action.ActionButton!);
        Assert.Equal(1, executions);

        enabled = false;
        command.NotifyCanExecuteChanged();
        Flush(window);
        Assert.False(action.ActionButton!.IsEffectivelyEnabled);
        Click(window, action.ActionButton);
        Assert.Equal(1, executions);

        group.MaxWidth = 20;
        Flush(window);
        group.MenuState.Show();
        Advance(clock, window, 20);
        var menuItem = Assert.Single(group.Layout!.Menu.Items.OfType<DropdownMenuItem>());
        Assert.False(menuItem.IsEffectivelyEnabled);
        enabled = true;
        command.NotifyCanExecuteChanged();
        Flush(window);
        Assert.True(menuItem.IsEffectivelyEnabled);
        Click(window, menuItem);
        Assert.Equal(2, executions);
        Assert.False(group.MenuState.IsShowing);
        window.Close();
    }

    [AvaloniaFact]
    public void DefaultIndicatorOpensTheMenuAndRetemplateReleasesTheOldPopup()
    {
        using var clock = new MotionTestClockScope();
        var group = new ButtonGroup
        {
            MaxWidth = 160,
            Items =
            {
                new ButtonGroupAction { Label = "Alpha" },
                new ButtonGroupAction { Label = "Beta" },
                new ButtonGroupAction { Label = "Gamma" }
            }
        };
        var window = DialogTests.Show(group);
        Flush(window);
        var indicator = Assert.Single(group.GetVisualDescendants().OfType<ButtonGroupOverflowButton>());
        Click(window, indicator);
        Advance(clock, window, 20);
        Assert.True(group.MenuState.IsShowing);
        Assert.True(group.Layout!.Menu.IsPresented);

        var oldMenu = group.Layout.Menu;
        var template = group.Template;
        group.Template = null;
        Flush(window);
        Assert.False(oldMenu.IsPresented);
        group.Template = template;
        Advance(clock, window, 20);
        Assert.True(group.Layout!.Menu.IsPresented);
        window.Content = null;
        Advance(clock, window, 2);
        Assert.False(group.Layout.Menu.IsPresented);
        Assert.Equal(0, window.MotionRoot.Diagnostics.ActiveChildCount);
        window.Close();
    }

    [AvaloniaFact]
    public void DetachWhileRepressIsJoiningTheReturnDoesNotRestartInAnEndedScope()
    {
        using var clock = new MotionTestClockScope();
        var button = new Button { Content = "Press" };
        var group = new ButtonGroup
        {
            Items =
            {
                new ButtonGroupCustomItem { Content = button, PressSource = button },
                new ButtonGroupCustomItem { Content = new Button { Content = "Neighbour" } }
            }
        };
        var window = DialogTests.Show(group);
        Flush(window);
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        window.MouseDown(center, MouseButton.Left);
        Advance(clock, window, 15);
        window.MouseUp(center, MouseButton.Left);
        Advance(clock, window, 2);
        window.MouseDown(center, MouseButton.Left);
        window.Content = null;
        Advance(clock, window, 2);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
        Assert.Equal(0, window.MotionRoot.Diagnostics.ActiveChildCount);
        window.Close();
    }

    [AvaloniaFact]
    public void MixedWeightsDistributeRemainingWidthAndRoundingRemainder()
    {
        using var clock = new MotionTestClockScope();
        var group = Blocks(241);
        ((ButtonGroupItem)group.Items[0]!).Weight = 1;
        ((ButtonGroupItem)group.Items[2]!).Weight = 3;
        var window = DialogTests.Show(group);
        Flush(window);
        Assert.Equal(new[] { 40d, 56d, 121d }, group.Items.Cast<ButtonGroupItem>().Select(item => item.Bounds.Width));
        window.Close();
    }

    [AvaloniaFact]
    public void EmptyGroupHasNoIndicatorOrMenuEntries()
    {
        using var clock = new MotionTestClockScope();
        var group = new ButtonGroup();
        var window = DialogTests.Show(group);
        Flush(window);
        Assert.Equal(default, group.Layout!.Row.Bounds.Size);
        Assert.Empty(group.Layout.Menu.Items);
        window.Close();
    }

    [AvaloniaFact]
    public void ChangingPressSourceRetainsProgressAndDisconnectsTheOldInput()
    {
        using var clock = new MotionTestClockScope();
        var first = new Button { Content = "First" };
        var second = new Button { Content = "Second" };
        var item = new ButtonGroupCustomItem { Content = first, PressSource = first };
        var group = new ButtonGroup { Items = { item, new ButtonGroupCustomItem { Content = second } } };
        var window = DialogTests.Show(group);
        Flush(window);
        var center = first.TranslatePoint(new Point(first.Bounds.Width / 2, first.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        window.MouseDown(center, MouseButton.Left);
        Advance(clock, window, 5);
        var progress = item.PressProgress;
        Assert.True(progress > 0);

        item.PressSource = second;
        Assert.Equal(progress, item.PressProgress);
        window.MouseUp(center, MouseButton.Left);
        Advance(clock, window, 5);
        Assert.Equal(progress, item.PressProgress);
        Click(window, second);
        Advance(clock, window, 80);
        Assert.Equal(0, item.PressProgress);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(180, 3)]
    [InlineData(140, 2)]
    [InlineData(100, 1)]
    [InlineData(20, 0)]
    public void OverflowRetainsTheFittingPrefix(int constraint, int visibleCount)
    {
        using var clock = new MotionTestClockScope();
        var group = Blocks(constraint);
        var window = DialogTests.Show(group);
        Flush(window);

        Assert.Equal(visibleCount, group.Layout!.VisibleCount);
        Assert.Equal(3 - visibleCount, group.Layout.Menu.Items.Count);
        Assert.All(group.Items.Cast<ButtonGroupItem>(), item => Assert.True(item.IsVisible));
        window.Close();
    }

    [AvaloniaFact]
    public void TokenBindingRespectsStyleLocalValueAndClearValue()
    {
        using var clock = new MotionTestClockScope();
        var group = Blocks(400);
        var window = DialogTests.Show(group);
        Flush(window);
        Assert.Equal(12, group.HorizontalArrangement.Spacing);
        Assert.Equal(.15, group.ExpandedRatio);

        group.Resources[Comp.ButtonGroup.HorizontalArrangement] = MaterialHorizontalArrangement.SpacedBy(20);
        Flush(window);
        Assert.Equal(20, group.HorizontalArrangement.Spacing);
        group.Styles.Add(new Style(selector => selector.OfType<ButtonGroup>())
        {
            Setters = { new Setter(ButtonGroup.HorizontalArrangementProperty, MaterialHorizontalArrangement.SpacedBy(6)) }
        });
        Flush(window);
        Assert.Equal(6, group.HorizontalArrangement.Spacing);
        group.HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(3);
        Flush(window);
        Assert.Equal(3, group.HorizontalArrangement.Spacing);
        group.ClearValue(ButtonGroup.HorizontalArrangementProperty);
        Flush(window);
        Assert.Equal(6, group.HorizontalArrangement.Spacing);
        group.Styles.Clear();
        Flush(window);
        Assert.Equal(20, group.HorizontalArrangement.Spacing);
        window.Close();
    }

    [AvaloniaFact]
    public void ToggleRequestsStateWithoutChangingItAndMenuDismissesAfterCallback()
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ButtonGroupToggleAction { Label = "Pinned", IsChecked = true };
        var group = new ButtonGroup { Items = { toggle } };
        var window = DialogTests.Show(group);
        Flush(window);
        var requested = new List<bool>();
        toggle.CheckedChangeRequested += (_, args) => requested.Add(args.Value);
        Click(window, toggle.ActionButton!);
        Assert.Equal([false], requested);
        Assert.True(toggle.IsChecked);

        var menuItem = (DropdownMenuItem)toggle.CreateMenuContent(group.MenuState);
        group.MenuState.Show();
        toggle.CheckedChangeRequested += (_, _) => Assert.True(group.MenuState.IsShowing);
        menuItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal([false, false], requested);
        Assert.False(group.MenuState.IsShowing);
        window.Close();
    }

    [AvaloniaFact]
    public void ConnectedThemeConsumesTokensAndKeepsUserShape()
    {
        using var clock = new MotionTestClockScope();
        var button = new ToggleButton { Content = "Leading" };
        var window = DialogTests.Show(button);
        button.Theme = (ControlTheme)button.FindResource("MaterialConnectedLeadingToggleButtonTheme")!;
        Flush(window);
        Assert.Equal(new CornerRadius(1000, 8, 8, 1000), button.CornerRadius);
        Assert.Equal(new CornerRadius(1000, 4, 4, 1000), MaterialButton.GetPressedCornerRadius(button));
        button.Resources[Comp.ConnectedButtonGroup.InnerCornerRadius] = new CornerRadius(10);
        Flush(window);
        Assert.Equal(new CornerRadius(1000, 10, 10, 1000), button.CornerRadius);
        button.CornerRadius = new CornerRadius(2);
        button.IsChecked = true;
        Flush(window);
        Assert.Equal(new CornerRadius(2), button.CornerRadius);
        window.Close();
    }

    [AvaloniaFact]
    public void ShortPressExpandsBeforeReturningAndDetachReleasesAnimation()
    {
        using var clock = new MotionTestClockScope();
        var buttons = Enumerable.Range(0, 3).Select(_ => new Button { Content = new Marker(48, 16) }).ToArray();
        var items = buttons.Select(button => new ButtonGroupCustomItem { Content = button, PressSource = button }).ToArray();
        var group = new ButtonGroup { ExpandedRatio = .5 };
        foreach (var item in items)
            group.Items.Add(item);
        var window = DialogTests.Show(group);
        Flush(window);
        var initialWidth = items[1].Bounds.Width;
        Click(window, buttons[1]);
        for (var frame = 0; frame <= 8; frame++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
        }

        Assert.True(items[1].Bounds.Width > initialWidth);
        for (var frame = 0; frame < 80; frame++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
        }

        Assert.Equal(initialWidth, items[1].Bounds.Width);
        Assert.Equal(0, items[1].PressProgress);
        window.Content = null;
        Flush(window);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0, window.MotionRoot.Diagnostics.ActiveChildCount);
        window.Close();
    }

    [AvaloniaFact]
    public void IconTemplateCreatesIndependentInstancesAndResizePreservesIntrinsicWidth()
    {
        using var clock = new MotionTestClockScope();
        var action = new ButtonGroupAction
        {
            Label = "Second",
            Icon = "edit",
            IconTemplate = new FuncDataTemplate<string>((_, _) => new Marker(20, 20))
        };
        var group = new ButtonGroup { MaxWidth = 400, Items = { new ButtonGroupAction { Label = "First" }, action } };
        var window = DialogTests.Show(group);
        Flush(window);
        Assert.Equal(2, group.Layout!.VisibleCount);
        var barIcon = Assert.Single(action.ActionButton!.GetVisualDescendants().OfType<Marker>());
        group.MaxWidth = 80;
        Flush(window);
        group.MenuState.Show();
        Advance(clock, window, 40);
        Assert.Contains(group.Layout.Menu.Items.OfType<DropdownMenuItem>(), item => Equals(item.LeadingIcon, "edit"));
        Assert.True(MaterialButton.GetIconTemplate(action.ActionButton!) is not null,
            $"Icon={MaterialButton.GetIcon(action.ActionButton!)}; template={MaterialButton.GetIconTemplate(action.ActionButton!)}; action template={action.IconTemplate}");
        var iconMenuItem = group.Layout.Menu.Items.OfType<DropdownMenuItem>().Single(item => Equals(item.LeadingIcon, "edit"));
        var menuIcon = Assert.Single(iconMenuItem.GetVisualDescendants().OfType<Marker>());
        Assert.NotSame(barIcon, menuIcon);
        group.MenuState.Dismiss();
        Advance(clock, window, 40);
        group.MaxWidth = 400;
        Flush(window);
        Assert.Equal(2, group.Layout.VisibleCount);
        Assert.Equal("edit", MaterialButton.GetIcon(action.ActionButton!));
        Assert.Throws<ArgumentException>(() => action.Icon = new Marker(20, 20));
        window.Close();
    }

    [AvaloniaFact]
    public void ArrangementSpacingControlsOverflowAndPhysicalOrderInRtl()
    {
        using var clock = new MotionTestClockScope();
        var group = Blocks(140);
        group.HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(-6);
        var window = DialogTests.Show(new Canvas { Children = { group } });
        try
        {
            Flush(window); Assert.Equal(3, group.Layout!.VisibleCount); Assert.Equal(116, group.Layout.Row.Bounds.Width);
            group.HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(12); Flush(window);
            Assert.Equal(2, group.Layout.VisibleCount); Assert.Single(group.Layout.Menu.Items);
            group.MaxWidth = 400; group.MinWidth = 240; group.FlowDirection = FlowDirection.RightToLeft;
            group.HorizontalArrangement = MaterialHorizontalArrangement.Absolute.Left; Flush(window);
            var first = (ButtonGroupItem)group.Items[0]!;
            var physicalFirst = first.TranslatePoint(new Point(first.Bounds.Width, 0), window)!.Value.X;
            var rowRight = group.Layout.Row.TranslatePoint(new Point(group.Layout.Row.Bounds.Width, 0), window)!.Value.X;
            Assert.Equal(rowRight, physicalFirst);
            group.HorizontalArrangement = MaterialHorizontalArrangement.Start; Flush(window);
            Assert.True(first.TranslatePoint(new Point(first.Bounds.Width, 0), window)!.Value.X > physicalFirst);
            group.HorizontalArrangement = new InsetArrangement(); Flush(window);
            Assert.Equal(3, group.Layout.VisibleCount); Assert.Equal(240, group.Layout.Row.Bounds.Width);
        }
        finally { window.Close(); }
    }

    private sealed record InsetArrangement : MaterialHorizontalArrangement
    {
        public override double Spacing => 7;
        public override void Arrange(double density, int totalSize, ReadOnlySpan<int> sizes, FlowDirection direction, Span<int> positions)
        {
            var inset = (int)Math.Round(10 * density);
            SpacedBy(Spacing).Arrange(density, totalSize - inset * 2, sizes, direction, positions);
            for (var i = 0; i < positions.Length; i++) positions[i] += inset;
        }
    }

    private static ButtonGroup Blocks(double maxWidth)
    {
        var group = new ButtonGroup
        {
            MaxWidth = maxWidth,
            OverflowIndicatorTemplate = new FuncDataTemplate<ButtonGroupMenuState>((_, _) => new Marker(32, 40))
        };
        foreach (var width in new[] { 40, 56, 32 })
            group.Items.Add(new ButtonGroupCustomItem { Content = new Marker(width, 24), MenuContent = new DropdownMenuItem { Content = "Overflow" } });
        return group;
    }

    private static void Click(Window window, Control control)
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Flush(window);
    }

    private static void Advance(MotionTestClockScope clock, Window window, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
        }
    }

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class MinimumProbe : Control, IConstrainedLayout
    {
        public double? Minimum { get; private set; }

        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            Minimum = constraints.MinHeight;
            return constraints.MinSize;
        }

        protected override Size MeasureCore(Size availableSize)
        {
            Minimum = null;
            return ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
                ? desired : base.MeasureCore(availableSize);
        }

        protected override void ArrangeCore(Rect finalRect)
        {
            if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
            {
                Bounds = bounds;
            }
            else
            {
                base.ArrangeCore(finalRect);
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ConstrainedMeasure.Forget(this);
            base.OnDetachedFromVisualTree(e);
        }
    }

    private sealed class Marker(double width, double height) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new Size(width, height).Constrain(availableSize);
        public override void Render(DrawingContext context) => context.FillRectangle(Brushes.Blue, new Rect(Bounds.Size));
    }
}

