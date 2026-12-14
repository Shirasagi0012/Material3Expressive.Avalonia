using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class CommandBarOverflowDensityTests
{
    [AvaloniaTheory]
    [InlineData("MaterialCommandBarStackedTheme", 60, 38)]
    [InlineData("MaterialCommandBarInlineTheme", 48, 32)]
    [InlineData("MaterialCommandBarIconTheme", 48, 32)]
    public void OpenOverflowAndPrimaryCommandsReflowTogether(string theme, int standardHeight, int compactHeight)
    {
        using var clock = new MotionTestClockScope();
        var primary = new CommandBarButton { Label = "Primary", Icon = Icon() };
        var rows = Enumerable.Range(0, 12).Select(index => index == 1
            ? (Button)new CommandBarToggleButton { Label = "Toggle", Icon = Icon() }
            : new CommandBarButton { Label = $"Command {index}", Icon = Icon() }).ToArray();
        rows[^1].Classes.Add("tall");
        ((CommandBarButton)rows[^2]).Icon = new Border { Width = 20, Height = 36 };
        var bar = new CommandBar
        {
            Padding = new Thickness(5, 0),
            PrimaryCommands = [primary],
            SecondaryCommands = [.. rows.Cast<ICommandBarElement>()],
        };
        var resources = new MaterialResource();
        bar.Resources.MergedDictionaries.Add(resources);
        // A local indicator size must not disable focus preservation on density changes.
        bar.Resources[Comp.CommandBar.ActiveIndicatorHeight] = 20d;
        var scope = new StackPanel { Margin = new Thickness(24), Children = { bar } };
        scope.Styles.Add(new Style(selector => selector.OfType<CommandBarButton>().Class("tall"))
        {
            Setters = { new Setter(Layoutable.MinHeightProperty, 68d) },
        });
        var window = DialogTests.Show(scope, height: 640);
        try
        {
            bar.Theme = (ControlTheme)window.FindResource(theme)!;
            Settle();
            var more = Part<CommandBarButton>(bar, "PART_OverflowButton");
            var popup = Part<Popup>(bar, "PART_OverflowPopup");
            popup.MaxHeight = 268;
            more.Focus(NavigationMethod.Tab);
            Press(Key.Enter);
            Assert.True(bar.IsOpen);
            Assert.True(rows[0].IsFocused);
            Assert.Equal(standardHeight, primary.Bounds.Height);
            AssertRows(popup, 48, 44, 5);
            Assert.Equal(68, rows[^1].Bounds.Height);

            bar.Resources[Comp.Menu.VerticalItemHeight] = 45d;
            bar.Resources[Comp.Menu.MinimumInteractiveSize] = 49d;
            bar.Resources[Comp.Menu.VerticalItemPadding] = new Thickness(12, 13);
            rows[0].Resources[Comp.CommandBar.ItemMinHeight] = 52d;
            Settle();
            Assert.Equal(52, rows[0].Bounds.Height);
            Assert.Equal(46, Ripple(rows[0]).Bounds.Height);
            Assert.Equal(49, Part<CommandBarItemLayout>(rows[0], "CommandLayout").MenuMinimumInteractiveHeight);

            resources.Children.Add(new CompactDensityTokenSource());
            Settle();
            Assert.True(rows[0].IsFocused);
            Assert.Equal(49, rows[0].Bounds.Height);
            Assert.Equal(46, Ripple(rows[0]).Bounds.Height);
            Assert.Equal(49, Part<CommandBarItemLayout>(rows[0], "CommandLayout").MenuMinimumInteractiveHeight);
            bar.Resources.Remove(Comp.Menu.VerticalItemHeight);
            bar.Resources.Remove(Comp.Menu.VerticalItemPadding);
            bar.Resources.Remove(Comp.Menu.MinimumInteractiveSize);
            Settle();
            AssertRows(popup, 28, 28, 9);
            Assert.Equal(compactHeight, primary.Bounds.Height);
            Assert.Equal(compactHeight, bar.Bounds.Height);
            Assert.Equal(new Size(32, 32), more.Bounds.Size);
            Assert.Equal(new Thickness(5, 0), bar.Padding);
            Assert.Equal(44, rows[^2].Bounds.Height);
            Assert.Equal(68, rows[^1].Bounds.Height);

            var invocation = -1;
            rows[0].Click += (_, _) => invocation = 0;
            rows[1].Click += (_, _) => invocation = 1;
            Press(Key.Down);
            Assert.True(rows[1].IsFocused);
            resources.Children.Clear();
            Settle();
            Assert.Equal(standardHeight, bar.Bounds.Height);
            Assert.True(rows[1].IsFocused);
            resources.Children.Add(new CompactDensityTokenSource());
            Settle();
            Assert.Equal(compactHeight, bar.Bounds.Height);
            Assert.True(rows[1].IsFocused);
            Press(Key.Enter);
            Assert.Equal(1, invocation);
            Assert.True(((CommandBarToggleButton)rows[1]).IsChecked);
            if (!bar.IsOpen) Press(Key.Enter);
            rows[0].Focus(NavigationMethod.Directional);
            Press(Key.Escape);
            Assert.False(bar.IsOpen);
            Assert.True(more.IsFocused);

            foreach (var (offset, expected) in new[] { (-1d, 0), (1d, 1) })
            {
                if (!bar.IsOpen) Press(Key.Enter);
                var point = rows[1].TranslatePoint(new Point(24, offset), window)!.Value;
                window.MouseMove(point);
                Settle();
                Assert.True(rows[expected].IsPointerOver);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Settle();
                Assert.Equal(expected, invocation);
            }

            rows[0].MinHeight = 46;
            if (!bar.IsOpen) bar.IsOpen = true;
            Settle();
            Assert.Equal(46, rows[0].Bounds.Height);
            Assert.Equal(28, Ripple(rows[0]).Bounds.Height);
            // A deliberate focus move in the same turn must win over restoring
            // the row that was focused before the density change.
            Assert.True(rows[1].Focus(NavigationMethod.Directional));
            resources.Children.Clear();
            window.UpdateLayout();
            Assert.Equal(standardHeight, bar.Bounds.Height);
            Assert.True(rows[2].Focus(NavigationMethod.Directional));
            Settle();
            Assert.True(rows[2].IsFocused);

            // A new popup has its own initial focus, even if it opens in the same turn.
            var reclaimed = false;
            rows[2].GotFocus += (_, _) => reclaimed = true;
            resources.Children.Add(new CompactDensityTokenSource());
            window.UpdateLayout();
            Assert.Equal(compactHeight, bar.Bounds.Height);
            bar.IsOpen = false;
            bar.IsOpen = true;
            Settle();
            Assert.False(reclaimed);
            Assert.True(rows[0].IsFocused);

            Assert.True(rows[1].Focus(NavigationMethod.Pointer));
            var detached = false;
            rows[1].DetachedFromVisualTree += (_, _) => detached = true;
            resources.Children.Clear();
            Settle();
            Assert.Equal(standardHeight, bar.Bounds.Height);
            Assert.True(detached);
            Assert.False(rows[1].IsFocused);

            resources.Children.Add(new CompactDensityTokenSource());
            scope.Styles.Add(new Style(selector => selector.OfType<CommandBarButton>())
            {
                Setters = { new Setter(Layoutable.MinHeightProperty, 62d) },
            });
            Settle();
            Assert.Equal(62, rows[2].Bounds.Height);
        }
        finally { window.Close(); }

        void AssertRows(Popup popup, double height, double visualHeight, int fullyVisible)
        {
            var scroll = Assert.Single(popup.Child!.GetVisualDescendants().OfType<ScrollViewer>());
            var viewport = scroll.Presenter!;
            Assert.Equal(264, scroll.Viewport.Height);
            Assert.Equal(height, rows[0].Bounds.Height);
            Assert.Equal(height, rows[1].Bounds.Height);
            Assert.Equal(visualHeight, Ripple(rows[0]).Bounds.Height);
            Assert.Equal(visualHeight, Ripple(rows[1]).Bounds.Height);
            Assert.Equal(fullyVisible, rows.Count(row => row.TranslatePoint(default, viewport) is { } origin &&
                origin.Y >= -.001 && origin.Y + row.Bounds.Height <= viewport.Bounds.Height + .001));
        }

        void Press(Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Settle();
        }

        void Settle()
        {
            for (var i = 0; i < 32; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void DynamicallyOverflowedCommandsRestoreThePrimaryHeightWhenSpaceReturns()
    {
        using var clock = new MotionTestClockScope();
        var commands = Enumerable.Range(0, 3).Select(index => new CommandBarButton { Label = $"Command {index}", Icon = Icon() }).ToArray();
        var moved = commands[^1];
        var bar = new CommandBar
        {
            Width = 220,
            PrimaryCommands = [.. commands],
            SecondaryCommands = [new CommandBarButton { Label = "Secondary" }],
        };
        var resources = new MaterialResource();
        resources.Children.Add(new CompactDensityTokenSource());
        bar.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(new StackPanel { Margin = new Thickness(24), Children = { bar } }, height: 640);
        try
        {
            bar.Theme = (ControlTheme)window.FindResource("MaterialCommandBarIconTheme")!;
            Settle();
            Assert.Contains(moved, bar.VisiblePrimaryCommands);
            Assert.Equal(32, moved.Bounds.Height);
            bar.Width = 108;
            Settle();
            Assert.Contains(moved, bar.OverflowItems);
            bar.IsOpen = true;
            Settle();
            Assert.Equal(28, moved.Bounds.Height);
            Assert.Equal(28, Ripple(moved).Bounds.Height);
            bar.IsOpen = false;
            bar.Width = 220;
            Settle();
            Assert.Contains(moved, bar.VisiblePrimaryCommands);
            Assert.Equal(32, moved.Bounds.Height);
        }
        finally { window.Close(); }

        void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Border Icon() => new() { Width = 20, Height = 20 };
    private static MaterialSurface Ripple(Control row) => Part<MaterialSurface>(row, "PART_IndicatorRipple");
    private static T Part<T>(Control root, string name) where T : Control =>
        Assert.Single(root.GetVisualDescendants().OfType<T>(), control => control.Name == name);
}
