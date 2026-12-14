using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialSymbols;
using Xunit;
using Split = Material3Expressive.Components.SplitButton;

namespace Material3Expressive.Tests;

public class CompactActionDensityTests
{
    [AvaloniaTheory]
    [InlineData("xsmall", 26, 24, 16)]
    [InlineData("", 30, 28, 18)]
    [InlineData("medium", 36, 36, 20)]
    [InlineData("large", 48, 48, 24)]
    [InlineData("xlarge", 64, 64, 32)]
    public void ActionSizesAndSymbolsFollowLocalDensity(string size, int buttonHeight, int iconHeight, int iconSize)
    {
        using var clock = new MotionTestClockScope();
        var button = new Button { Content = "Save" };
        var toggle = new ToggleButton { Content = "Pin" };
        MaterialButton.SetIcon(button, Symbol());
        MaterialButton.SetIcon(toggle, Symbol());
        var icon = new IconButton { Symbol = MaterialSymbolCodepoint.Add };
        var iconToggle = new IconToggleButton { Symbol = MaterialSymbolCodepoint.Add };
        Button[] actions = [button, toggle, icon, iconToggle];
        var scope = new StackPanel();
        foreach (var action in actions)
        {
            if (size.Length > 0) action.Classes.Add(size);
            scope.Children.Add(action);
        }
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 640);
        try
        {
            var standard = actions.Select(a => a.Bounds.Size).ToArray();
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            foreach (var action in actions)
            {
                var expectedHeight = action is IconButton ? iconHeight : Math.Max(28, buttonHeight);
                Assert.Equal(expectedHeight, action.Bounds.Height);
                Assert.Equal(action is IconButton ? iconHeight : buttonHeight, Part<MaterialSurface>(action).Bounds.Height);
                var symbol = Part<MaterialSymbol>(action);
                Assert.Equal(new Size(iconSize, iconSize), symbol.Bounds.Size);
                var center = symbol.TranslatePoint(new Point(symbol.Bounds.Width / 2, symbol.Bounds.Height / 2), action)!.Value;
                Assert.Equal(expectedHeight / 2d, center.Y);
                if (action is IconButton) Assert.Equal(iconHeight / 2d, center.X);
            }
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            Click(window, button);
            Click(window, toggle);
            Assert.Equal(1, clicks);
            Assert.True(toggle.IsChecked);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(standard, actions.Select(a => a.Bounds.Size).ToArray());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void IconTokensSizeStandaloneIconsAndPreserveNarrowAndWideSurfaces()
    {
        using var clock = new MotionTestClockScope();
        var image = new MaterialIcon();
        var path = new PathIcon();
        var narrow = new IconButton { WidthOption = IconButtonWidthOption.Narrow };
        var wide = new IconToggleButton { WidthOption = IconButtonWidthOption.Wide };
        wide.Classes.Add("square");
        wide.Classes.Add("morph");
        var scope = new StackPanel { Children = { image, path, narrow, wide } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            Assert.Equal(new Size(24, 24), image.Bounds.Size);
            Assert.Equal(new Size(24, 24), path.Bounds.Size);
            Assert.Equal(new CornerRadius(12), wide.CornerRadius);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(18, 18), image.Bounds.Size);
            Assert.Equal(new Size(18, 18), path.Bounds.Size);
            Assert.Equal(new Size(24, 28), Part<MaterialSurface>(narrow).Bounds.Size);
            Assert.Equal(new Size(28, 28), narrow.Bounds.Size);
            Assert.Equal(new Size(36, 28), wide.Bounds.Size);
            Assert.Equal(new CornerRadius(8), wide.CornerRadius);
            Assert.Equal(new CornerRadius(5), MaterialButton.GetPressedCornerRadius(wide));
            wide.CheckedChangeRequested += (_, args) => wide.IsChecked = args.Value;
            Click(window, wide);
            Assert.True(wide.IsChecked);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(new Size(24, 24), path.Bounds.Size);
            Assert.Equal(new Size(52, 48), wide.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitDimensionsIconSizeAndInteractiveMinimumSurviveDensitySwitches()
    {
        using var clock = new MotionTestClockScope();
        var button = new Button { Width = 134, Height = 54, Padding = new Thickness(7), Content = "Fixed" };
        var icon = new IconButton { Symbol = MaterialSymbolCodepoint.Add };
        var custom = Symbol();
        custom.Width = custom.Height = 21;
        var fab = new FloatingActionButton { Size = FloatingActionButtonSize.Small, Icon = custom };
        var chip = new FilterChip { Content = "Filter" };
        var scope = new StackPanel { Children = { button, icon, fab, chip } };
        MaterialInteractiveSize.SetMinimum(scope, 46);
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(134, 54), button.Bounds.Size);
            Assert.Equal(new Thickness(7), button.Padding);
            Assert.Equal(new Size(46, 46), icon.Bounds.Size);
            Assert.Equal(new Size(28, 28), Part<MaterialSurface>(icon).Bounds.Size);
            Assert.Equal(new Size(46, 46), fab.Bounds.Size);
            Assert.Equal(new Size(21, 21), custom.Bounds.Size);
            Assert.Equal(46, chip.Bounds.Height);
            MaterialInteractiveSize.SetMinimum(scope, 0);
            Flush(window);
            Assert.Equal(28, icon.Bounds.Height);
            Assert.Equal(32, fab.Bounds.Height);
            Assert.Equal(26, chip.Bounds.Height);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(40, icon.Bounds.Height);
            Assert.Equal(40, fab.Bounds.Height);
            Assert.Equal(32, chip.Bounds.Height);
            Assert.Equal(new Size(21, 21), custom.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChipsAndSegmentsResizeTheirIconsAndRowsTogether()
    {
        using var clock = new MotionTestClockScope();
        var leading = Symbol();
        var avatar = Symbol();
        var assist = new AssistChip { Content = "Save", LeadingIcon = leading };
        var input = new InputChip { Content = "Ada", Avatar = avatar };
        var item = new SegmentedButton { Content = "Day", IsSelected = true };
        var row = new SingleChoiceSegmentedButtonRow { Items = { item, new SegmentedButton { Content = "Week" } } };
        var scope = new StackPanel { Children = { assist, input, row } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            var standardWidth = row.Bounds.Width;
            Assert.Equal(48, row.Bounds.Height);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(28, assist.Bounds.Height);
            Assert.Equal(28, input.Bounds.Height);
            Assert.Equal(26, Part<MaterialSurface>(assist).Bounds.Height);
            Assert.Equal(new Size(16, 16), leading.Bounds.Size);
            Assert.Equal(new Size(20, 20), avatar.Bounds.Size);
            Assert.Equal(28, row.Bounds.Height);
            Assert.True(row.Bounds.Width < standardWidth);
            Assert.Equal(16, Part<SegmentedButtonIcon>(item).IconSize);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(48, row.Bounds.Height);
            Assert.Equal(standardWidth, row.Bounds.Width);
            Assert.Equal(48, assist.Bounds.Height);
            Assert.Equal(new Size(18, 18), leading.Bounds.Size);
            Assert.Equal(new Size(24, 24), avatar.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GroupAndSplitActionsKeepIndependentTargetsAtCompactSize()
    {
        using var clock = new MotionTestClockScope();
        var first = new ButtonGroupAction { Label = "Save" };
        var second = new ButtonGroupToggleAction
        {
            Label = "Add", Icon = MaterialSymbolCodepoint.Add,
            IconTemplate = new FuncDataTemplate<MaterialSymbolCodepoint>((symbol, _) => new MaterialSymbol { Symbol = symbol })
        };
        var group = new ButtonGroup { Items = { first, second } };
        var indicator = new ButtonGroupOverflowIndicator { MenuState = new(), HorizontalAlignment = HorizontalAlignment.Left };
        var primary = new Button { Content = "Run" };
        var secondary = new ToggleButton();
        MaterialButton.SetIcon(secondary, Symbol());
        var split = new Split { LeadingButton = primary, TrailingButton = secondary };
        var native = new Avalonia.Controls.SplitButton { Content = "New" };
        var scope = new StackPanel { Children = { group, indicator, split, native } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            primary.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonLeadingTheme")!;
            secondary.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonTrailingTheme")!;
            Flush(window);
            Assert.Equal(48, group.Bounds.Height);
            Assert.Equal(48, split.Bounds.Height);
            Assert.Equal(24, Part<Viewbox>(indicator).Bounds.Width);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(30, group.Bounds.Height);
            var firstRight = first.TranslatePoint(new Point(first.Bounds.Width, 0), group)!.Value.X;
            Assert.Equal(6, second.TranslatePoint(default, group)!.Value.X - firstRight);
            Assert.Equal(18, Part<MaterialSymbol>(second).Bounds.Width);
            Assert.Equal(28, indicator.Bounds.Height);
            Assert.Equal(new Size(18, 18), Part<Viewbox>(indicator).Bounds.Size);
            Assert.Equal(30, split.Bounds.Height);
            Assert.Equal(30, native.Bounds.Height);
            Assert.Equal(30, secondary.Bounds.Width);
            var primaryClicks = 0;
            primary.Click += (_, _) => primaryClicks++;
            Click(window, secondary);
            Assert.True(secondary.IsChecked);
            Assert.Equal(0, primaryClicks);
            Click(window, primary);
            Assert.Equal(1, primaryClicks);
            Assert.True(secondary.IsChecked);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FloatingActionButtonSize.Small, 32, 36, 18)]
    [InlineData(FloatingActionButtonSize.Default, 40, 40, 20)]
    [InlineData(FloatingActionButtonSize.Medium, 48, 48, 24)]
    [InlineData(FloatingActionButtonSize.Large, 56, 56, 28)]
    public void FloatingActionsAndMenuUpdateInPlace(FloatingActionButtonSize size, int side, int extendedHeight, int iconSize)
    {
        using var clock = new MotionTestClockScope();
        var symbol = Symbol();
        var fab = new FloatingActionButton { Size = size, Icon = symbol };
        var extended = new ExtendedFloatingActionButton { Size = size, Icon = Symbol(), Content = "Create" };
        var toggle = new ToggleFloatingActionButton { Icon = Symbol() };
        var item = new FloatingActionButtonMenuItem { Icon = Symbol(), Content = "Import" };
        var menu = new FloatingActionButtonMenu { Expanded = true, Button = toggle, Items = { item } };
        var scope = new StackPanel { Children = { fab, extended, menu } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 420);
        try
        {
            var standard = fab.Bounds.Size;
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(side, side), fab.Bounds.Size);
            Assert.Equal(new Size(iconSize, iconSize), symbol.Bounds.Size);
            Assert.Equal(extendedHeight, extended.Bounds.Height);
            Assert.Equal(40, toggle.Bounds.Height);
            Assert.Equal(36, item.Bounds.Height);
            Assert.Equal(18, MaterialSymbol.GetDefaultSize((Control)item.Icon!));
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(standard, fab.Bounds.Size);
            Assert.Equal(56, toggle.Bounds.Height);
            Assert.Equal(56, item.Bounds.Height);
        }
        finally { window.Close(); }
    }

    private static MaterialSymbol Symbol() => new() { Symbol = MaterialSymbolCodepoint.Add };
    private static T Part<T>(Control root) where T : Control => root.GetVisualDescendants().OfType<T>().Single();
    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Control control)
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
    }
}
