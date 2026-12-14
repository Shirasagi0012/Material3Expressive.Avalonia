using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public sealed class NavigationRailDensityTests
{
    [AvaloniaFact]
    public void RegularRailUsesLocalDensityAndKeepsExplicitPanels()
    {
        using var clock = new MotionTestClockScope();
        var rail = new NavigationRail { Header = Header(), WindowInsets = new Thickness(0, 12, 0, 8) };
        var rows = Enumerable.Range(0, 3).Select(_ => new NavigationRailItem { Icon = Icon() }).ToArray();
        foreach (var row in rows) rail.Items.Add(row);
        var sibling = new NavigationRail { Header = Header(), Items = { new NavigationRailItem { Icon = Icon() } } };
        var scope = new Grid { Children = { rail } };
        var resources = AddDensityScope(scope);
        var window = Show(new StackPanel { Orientation = Orientation.Horizontal, Children = { scope, sibling } });
        try
        {
            Assert.Equal(new[] { 72d, 132d, 192d }, Tops(rows, rail));
            Assert.Equal(60, Top((Control)sibling.Items[0]!, sibling));
            Assert.All(rows, row => Assert.Equal(new Size(80, 56), row.Bounds.Size));
            var compact = new CompactDensityTokenSource();
            resources.Children.Add(compact);
            Layout(window, clock);
            Assert.Equal(new[] { 62d, 100d, 138d }, Tops(rows, rail));
            Assert.All(rows, row => Assert.Equal(new Size(52, 36), row.Bounds.Size));
            Assert.Equal(60, Top((Control)sibling.Items[0]!, sibling));
            AssertHitsAndGaps(window, rows);

            rail.Resources[Comp.NavigationRail.HeaderItemSpacing] = 11d;
            rail.Resources[Comp.NavigationRail.ItemSpacing] = 7d;
            Layout(window, clock);
            Assert.Equal(new[] { 65d, 108d, 151d }, Tops(rows, rail));
            rail.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 9 });
            Layout(window, clock);
            Assert.Equal(new[] { 65d, 110d, 155d }, Tops(rows, rail));
            Assert.All(rows, row => Assert.Equal(new Size(52, 36), row.Bounds.Size));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WideTopArrangementPreservesCustomIconsAndInsets(bool expanded)
    {
        using var clock = new MotionTestClockScope();
        var rail = new WideNavigationRail
        {
            State = new WideNavigationRailState(expanded ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed),
            Header = Header(), WindowInsets = new Thickness(0, 12, 0, 8),
        };
        var rows = Populate(rail);
        var resources = AddDensityScope(rail);
        var window = Show(rail);
        try
        {
            var itemSizes = Sizes(rows);
            var standardStride = expanded ? 56 : 68;
            // The explicit 24 DIP icons exceed the preset's 18 DIP default.
            var compactStride = expanded ? 38 : 48;
            Assert.Equal(new[] { 136d, 136d + standardStride, 136d + standardStride * 2 }, Tops(rows, rail));
            var compact = new CompactDensityTokenSource();
            resources.Children.Add(compact);
            Layout(window, clock);
            Assert.Equal(new[] { 68d, 68d + compactStride, 68d + compactStride * 2 }, Tops(rows, rail));
            Assert.All(rows, row => Assert.Equal(expanded ? 38 : 46, row.Bounds.Height));
            Assert.Equal(new Thickness(0, 8, 0, 0), rail.ContentPadding);
            Assert.Equal(new Thickness(0, 12, 0, 8), rail.WindowInsets);
            AssertHitsAndGaps(window, rows);

            rail.ContentPadding = new Thickness(0, 22, 0, 9);
            rail.Resources[Comp.WideNavigationRail.HeaderSpace] = 18d;
            Layout(window, clock);
            Assert.Equal(92, Top(rows[0], rail));
            resources.Children.Remove(compact);
            Layout(window, clock);
            Assert.Equal(92, Top(rows[0], rail));
            Assert.Equal(new Thickness(0, 22, 0, 9), rail.ContentPadding);
            Assert.Equal(itemSizes, Sizes(rows));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 29d)]
    [InlineData(true, 58d)]
    public void WideCenterAndBottomKeepTheirAnchors(bool bottom, double firstItemShift)
    {
        using var clock = new MotionTestClockScope();
        var rail = new WideNavigationRail
        {
            Header = Header(), Arrangement = bottom ? NavigationRailArrangement.Bottom : NavigationRailArrangement.Center,
            ContentPadding = new Thickness(0, 22, 0, 9), WindowInsets = new Thickness(0, 12, 0, 8),
        };
        var rows = Populate(rail);
        var resources = AddDensityScope(rail);
        var window = Show(rail);
        try
        {
            var first = Top(rows[0], rail);
            var last = Top(rows[^1], rail);
            Assert.All(rows, row => Assert.Equal(64, row.Bounds.Height));
            resources.Children.Add(new CompactDensityTokenSource());
            Layout(window, clock);
            Assert.Equal(first + firstItemShift, Top(rows[0], rail));
            Assert.Equal(last + firstItemShift - 40, Top(rows[^1], rail));
            Assert.All(rows, row => Assert.Equal(46, row.Bounds.Height));
            AssertHitsAndGaps(window, rows);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModalWideRailResolvesDensityInItsRetainedAndOverlayContent(bool hideCollapsed)
    {
        using var clock = new MotionTestClockScope();
        var rail = new ModalWideNavigationRail
        {
            HideOnCollapse = hideCollapsed, Header = Header(), ExpandedHeader = Header(),
            WindowInsets = new Thickness(0, 12, 0, 8),
        };
        var rows = Populate(rail);
        var scope = new Grid { Children = { rail } };
        var resources = AddDensityScope(scope);
        var window = Show(scope);
        try
        {
            var compact = new CompactDensityTokenSource();
            if (!hideCollapsed)
            {
                Assert.Equal(new[] { 136d, 204d, 272d }, Tops(rows, window));
                resources.Children.Add(compact);
                Layout(window, clock);
                Assert.Equal(new[] { 68d, 116d, 164d }, Tops(rows, window));
                Assert.All(rows, row => Assert.Equal(46, row.Bounds.Height));
                AssertHitsAndGaps(window, rows);
                resources.Children.Remove(compact);
                Layout(window, clock);
            }

            _ = rail.State.ExpandAsync();
            Layout(window, clock);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(new[] { 136d, 192d, 248d }, Tops(rows, window));
            Assert.All(rows, row => Assert.Equal(56, row.Bounds.Height));
            resources.Children.Add(compact);
            Layout(window, clock);
            Assert.Equal(new[] { 68d, 106d, 144d }, Tops(rows, window));
            Assert.All(rows, row => Assert.Equal(38, row.Bounds.Height));
            AssertHitsAndGaps(window, rows);

            _ = rail.State.CollapseAsync();
            Layout(window, clock);
            Assert.False(rail.IsModalVisible);
            _ = rail.State.ExpandAsync();
            Layout(window, clock);
            Assert.Equal(new[] { 68d, 106d, 144d }, Tops(rows, window));
            Assert.All(rows, row => Assert.Equal(38, row.Bounds.Height));
        }
        finally { window.Close(); }
    }

    private static Border Header() => new() { Width = 48, Height = 40 };
    private static Border Icon() => new() { Width = 24, Height = 24 };

    private static WideNavigationRailItem[] Populate(WideNavigationRail rail)
    {
        var rows = Enumerable.Range(0, 3).Select(_ => new WideNavigationRailItem
        {
            Icon = Icon(), Label = new Border { Width = 32, Height = 16 },
        }).ToArray();
        foreach (var row in rows) rail.Items.Add(row);
        return rows;
    }

    private static double Top(Control row, Visual relativeTo) => row.TranslatePoint(default, relativeTo)!.Value.Y;
    private static double[] Tops(IEnumerable<Control> rows, Visual relativeTo) => rows.Select(row => Top(row, relativeTo)).ToArray();
    private static Size[] Sizes(IEnumerable<Control> rows) => rows.Select(row => row.Bounds.Size).ToArray();

    private static MaterialResource AddDensityScope(Control owner)
    {
        var scope = new MaterialResource();
        owner.Resources.MergedDictionaries.Add(scope);
        return scope;
    }

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow { Width = 520, Height = 420 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { content } };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static void Layout(Window window, MotionTestClockScope clock)
    {
        for (var i = 0; i < 80; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
        using var frame = window.CaptureRenderedFrame();
    }

    private static void AssertHitsAndGaps(Window window, IReadOnlyList<Button> rows)
    {
        var clicks = new List<Button>();
        foreach (var row in rows) row.Click += RecordClick;
        try
        {
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var x = row.Bounds.Width / 2;
                Click(row.TranslatePoint(new Point(x, 1), window)!.Value);
                Click(row.TranslatePoint(new Point(x, row.Bounds.Height - 1), window)!.Value);
                if (i + 1 < rows.Count)
                {
                    var gap = Top(rows[i + 1], window) - Top(row, window) - row.Bounds.Height;
                    Assert.True(gap >= 0);
                    if (gap > 0)
                        Click(row.TranslatePoint(new Point(x, row.Bounds.Height + gap / 2), window)!.Value);
                }
                Assert.Equal(new[] { row, row }, clicks);
                clicks.Clear();
            }
        }
        finally { foreach (var row in rows) row.Click -= RecordClick; }

        void RecordClick(object? sender, RoutedEventArgs args) => clicks.Add((Button)sender!);

        void Click(Point point)
        {
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
    }
}
