using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class PopupMenuDensityTests
{
    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void CompactRetainsExplicitSizesAndReflowsSupportingText(FlowDirection direction)
    {
        using var clock = new MotionTestClockScope();
        var heading = new DropdownMenuGroupLabel { Content = "Edit" };
        var icon = new Border { Width = 22, Height = 30 };
        var row = new MenuItem { Header = "Open", Icon = icon, Items = { new MenuItem { Header = "Child" } } };
        var baseline = new DropdownMenuItem { Content = "Copy", Padding = new Thickness(10, 8), MinHeight = 42 };
        var scope = new StackPanel { FlowDirection = direction, Children = { heading, row, baseline } };
        var resources = new MaterialResource();
        resources.Children.Add(new CompactDensityTokenSource());
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            Settle(window, clock);
            Assert.Equal(new Size(96, 24), heading.Bounds.Size);
            Assert.Equal(new Thickness(8, 0, 4, 0), heading.Padding);
            Assert.Equal(new Thickness(10, 8), baseline.Padding);
            Assert.Equal(42, baseline.Bounds.Height);
            Assert.Equal(new Size(22, 30), icon.Bounds.Size);
            Assert.Equal(38, row.Bounds.Height);
            var arrow = row.GetVisualDescendants().OfType<Viewbox>().Single(v => v.Name == "PART_Chevron");
            Assert.Equal(new Size(18, 18), arrow.Bounds.Size);
            double CenterX(Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, 0), window)!.Value.X;
            Assert.Equal(direction == FlowDirection.LeftToRight, CenterX(icon) < CenterX(arrow));
            MenuAppearance.SetSupportingText(row, "Details");
            Settle(window, clock);
            Assert.True(row.Bounds.Height > 38);
            Assert.Equal(new Thickness(2, 1), row.Margin);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("material")]
    [InlineData("context")]
    [InlineData("baseline")]
    public void NativePopupMeasuresRowsAndKeepsAdjacentTargetsSeparate(string kind)
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Open" };
        var rows = Enumerable.Range(0, 12).Select(index => new MenuItem { Header = $"Option {index}" }).ToArray();
        var flyout = kind == "material" ? new MaterialMenuFlyout() : new MenuFlyout();
        var context = new ContextMenu { MaxHeight = 268, Placement = PlacementMode.Bottom };
        if (kind == "context")
        {
            anchor.ContextMenu = context;
            foreach (var row in rows) context.Items.Add(row);
        }
        else
        {
            anchor.Flyout = flyout;
            flyout.Popup.ShouldUseOverlayLayer = true;
            flyout.Popup.MaxHeight = kind == "baseline" ? 280 : 268;
            foreach (var row in rows) flyout.Items.Add(row);
        }

        var scope = new StackPanel { Margin = new Thickness(24), Children = { anchor } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 640);
        try
        {
            if (kind == "baseline")
                flyout.FlyoutPresenterTheme = (ControlTheme)window.FindResource("MaterialBaselineMenuTheme")!;
            Open();
            var presenter = kind == "context" ? (Control)context : flyout.Popup.Child!;
            var surfaceHeight = kind == "baseline" ? 48 : 44;
            AssertRows(presenter, rows, 48, surfaceHeight, 5, 264);
            if (kind != "baseline")
            {
                anchor.Resources[Comp.Menu.MinimumInteractiveSize] = 54d;
                Settle(window, clock);
                AssertRows(presenter, rows, 54, 44, 4, 264);
            }

            resources.Children.Add(new CompactDensityTokenSource());
            Settle(window, clock);
            if (kind != "baseline")
            {
                AssertRows(presenter, rows, 54, 28, 4, 264);
                anchor.Resources.Remove(Comp.Menu.MinimumInteractiveSize);
                Settle(window, clock);
            }
            AssertRows(presenter, rows, 28, 28, 9, kind == "baseline" ? 276 : 264);

            var action = -1;
            for (var index = 1; index <= 2; index++)
            {
                var captured = index;
                rows[index].Click += (_, _) => action = captured;
            }
            foreach (var (offset, expected) in new[] { (-1d, 1), (1d, 2) })
            {
                Open();
                var point = rows[2].TranslatePoint(new Point(24, offset), window)!.Value;
                window.MouseMove(point);
                Settle(window, clock);
                Assert.True(rows[expected].IsPointerOver);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Settle(window, clock);
                Assert.Equal(expected, action);
            }

            window.MouseMove(new Point(400, 500));
            Open();
            rows[0].Focus(NavigationMethod.Directional);
            Press(window, clock, Key.Down);
            Assert.True(rows[1].IsFocused);
            Press(window, clock, Key.Enter);
            Assert.Equal(1, action);
            Open();
            rows[0].Focus(NavigationMethod.Directional);
            Press(window, clock, Key.Escape);
            Assert.False(kind == "context" ? context.IsOpen : flyout.Popup.IsOpen);
        }
        finally { window.Close(); }

        void Open()
        {
            if (kind == "context") context.Open(anchor);
            else flyout.ShowAt(anchor);
            Settle(window, clock);
        }
    }

    [AvaloniaFact]
    public void CompactReflowsStandaloneItemsPopupsAndMenuBarSubmenus()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Open" };
        var standaloneNative = new MenuItem { Header = "Inline native" };
        var standalone = new CheckableDropdownMenuItem { Content = "Inline expressive" };
        var leaf = new MenuItem { Header = "Leaf" };
        var branch = new MenuItem { Header = "Branch", Items = { leaf } };
        var top = new MenuItem { Header = "File", Items = { branch } };
        var menuBar = new Menu { Items = { top } };
        var simple = new DropdownMenuItem { Content = "Simple", LeadingIcon = new Border { Width = 20, Height = 20 } };
        var checkable = new CheckableDropdownMenuItem { Content = "Check" };
        var selectable = new SelectableDropdownMenuItem
        {
            Content = new TextBlock { FontSize = 30, Text = "A long option that wraps", TextWrapping = TextWrapping.Wrap },
            SupportingText = "Supporting details",
        };
        var baseline = new DropdownMenuItem { Content = "Baseline" };
        var dropdown = new DropdownMenu
        {
            PlacementTarget = anchor, Width = 220, FlowDirection = FlowDirection.RightToLeft,
            Items = { simple, new DropdownMenuGroup { Items = { checkable, selectable } }, baseline },
        };
        var scope = new StackPanel
        {
            Margin = new Thickness(24),
            Children = { menuBar, anchor, standaloneNative, standalone, dropdown },
        };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 640);
        try
        {
            simple.Theme = (ControlTheme)window.FindResource("MaterialExpressiveDropdownMenuItemTheme")!;
            var barChrome = Chrome(top);
            Assert.Equal(48, barChrome.MinimumContainerWidth);
            Assert.Equal(48, top.Bounds.Height);
            dropdown.IsOpen = true;
            Settle(window, clock);
            Assert.Equal(48, simple.Bounds.Height);
            Assert.Equal(48, checkable.Bounds.Height);
            Assert.Equal(48, baseline.Bounds.Height);
            var supportingHeight = selectable.Bounds.Height;
            Assert.True(supportingHeight > 48);
            resources.Children.Add(new CompactDensityTokenSource());
            Settle(window, clock);
            Assert.Equal(28, simple.Bounds.Height);
            Assert.Equal(28, checkable.Bounds.Height);
            Assert.Equal(6, simple.LeadingSpacing);
            Assert.Equal(new Thickness(8, 4), simple.Padding);
            Assert.True(selectable.Bounds.Height > 28 && selectable.Bounds.Height < supportingHeight);
            Assert.Equal(FlowDirection.RightToLeft, selectable.FlowDirection);
            Assert.Equal(28, baseline.Bounds.Height);
            Assert.Equal(28, standalone.Bounds.Height);
            Assert.Equal(28, standaloneNative.Bounds.Height);
            Assert.Equal(28, barChrome.MinimumContainerWidth);
            Assert.Equal(28, barChrome.MinimumInteractiveHeight);
            Assert.Equal(28, barChrome.MinimumContainerHeight);
            Assert.Equal(28, top.Bounds.Height);
            Assert.Equal(28, menuBar.Bounds.Height);

            dropdown.IsOpen = false;
            Settle(window, clock);
            top.IsSubMenuOpen = true;
            Settle(window, clock);
            Assert.Equal(28, branch.Bounds.Height);
            branch.IsSubMenuOpen = true;
            Settle(window, clock);
            Assert.Contains(leaf.GetVisualAncestors(), ancestor => ancestor is OverlayPopupHost or PopupRoot);
            Assert.Equal(28, leaf.Bounds.Height);
            resources.Children.Clear();
            Settle(window, clock);
            Assert.Equal(48, leaf.Bounds.Height);
            Assert.Equal(48, branch.Bounds.Height);
            Assert.Equal(48, top.Bounds.Height);
            Assert.Equal(48, standalone.Bounds.Height);
        }
        finally { window.Close(); }
    }

    private static MenuItemChrome Chrome(Control control) => Part<MenuItemChrome>(control);

    private static void AssertRows(Control presenter, MenuItem[] rows, double rowHeight, double surfaceHeight, int complete, double viewportHeight)
    {
        var scroll = Part<ScrollViewer>(presenter);
        var viewport = scroll.Presenter!;
        Assert.Equal(viewportHeight, scroll.Viewport.Height);
        Assert.Equal(rowHeight, rows[0].Bounds.Height);
        Assert.Equal(surfaceHeight, Part<MaterialSurface>(rows[0]).Bounds.Height);
        Assert.Equal(complete, rows.Count(row => row.TranslatePoint(default, viewport) is { } origin &&
            origin.Y >= -.001 && origin.Y + row.Bounds.Height <= viewport.Bounds.Height + .001));
    }

    private static T Part<T>(Control root) where T : Control => Assert.Single(root.GetVisualDescendants().OfType<T>());

    private static void Press(Window window, MotionTestClockScope clock, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Settle(window, clock);
    }

    private static void Settle(Window window, MotionTestClockScope clock)
    {
        for (var i = 0; i < 48; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Dispatcher.UIThread.RunJobs();
    }
}
