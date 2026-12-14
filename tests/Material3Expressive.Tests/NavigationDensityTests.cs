using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialSymbols;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public sealed class NavigationDensityTests
{
    [AvaloniaTheory]
    [InlineData(TabContentLayout.Stacked, 54)]
    [InlineData(TabContentLayout.Leading, 34)]
    public void TabLabelsAndDefaultSymbolsFitAtLargerFontScale(TabContentLayout layout, int minimum)
    {
        using var clock = new MotionTestClockScope();
        var icon = new MaterialSymbol { Symbol = MaterialSymbolCodepoint.Home };
        var text = new TextBlock { Text = "Home" };
        var tab = new Tab { Content = text, Icon = icon, ContentLayout = layout, IsSelected = true };
        var row = new TabRow { Items = { tab } };
        AddScope(row).Children.Add(new CompactDensityTokenSource());
        var window = DialogTests.Show(row);
        Assert.Equal(minimum, tab.Bounds.Height);
        Assert.Equal(new Size(18, 18), icon.Bounds.Size);
        row.Resources[Sys.TypeScale.FontScale] = 1.25d;
        window.UpdateLayout();
        Assert.True(text.FontSize > 13);
        Assert.Equal(new Size(18, 18), icon.Bounds.Size);
        var iconTop = icon.TranslatePoint(default, tab)!.Value.Y;
        var textTop = text.TranslatePoint(default, tab)!.Value.Y;
        Assert.InRange(iconTop, 0, tab.Bounds.Height - icon.Bounds.Height);
        Assert.InRange(textTop, 0, tab.Bounds.Height - text.Bounds.Height);
        if (layout == TabContentLayout.Stacked)
            Assert.True(iconTop + icon.Bounds.Height <= textTop, $"Icon bottom {iconTop + icon.Bounds.Height}, text top {textTop}");
        else Assert.Equal(minimum, tab.Bounds.Height);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BarsAndDrawerRespondToLocalDensityAndRetainOversizedContent(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var tall = new NavigationBarItem { Icon = Icon(), Label = "Reports", IsSelected = true };
        var shortItem = new ShortNavigationBarItem { Icon = Icon(), Label = "Reports", IsSelected = true };
        var drawerItem = new NavigationDrawerItem { Icon = Icon(), Content = "Reports", IsSelected = true };
        var drawer = new PermanentDrawerSheet { Content = drawerItem, Height = 120 };
        var area = new StackPanel
        {
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Children = { new NavigationBar { Items = { tall } }, new ShortNavigationBar { Items = { shortItem } }, drawer }
        };
        var density = AddScope(area);
        var window = DialogTests.Show(area, height: 500);
        var compact = new CompactDensityTokenSource();
        Assert.Equal(80, tall.Bounds.Height);
        Assert.Equal(64, shortItem.Bounds.Height);
        Assert.Equal(56, drawerItem.Bounds.Height);
        density.Children.Add(compact);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Equal(48, tall.Bounds.Height);
        Assert.Equal(44, shortItem.Bounds.Height);
        Assert.Equal(248, drawer.ContainerWidth);
        // The sheet stretches across the parent even as its intrinsic width changes.
        Assert.Equal(36, drawerItem.DesiredSize.Height);
        Assert.Equal(36, drawerItem.Bounds.Height);
        Assert.True(tall.IsSelected && shortItem.IsSelected && drawerItem.IsSelected);
        foreach (var item in new Button[] { tall, shortItem })
        {
            var indicator = item.GetVisualDescendants().OfType<MaterialSurface>().Single(x => x.Name == "PART_IndicatorRipple");
            Assert.Equal(22, indicator.Bounds.Height);
            Assert.InRange(indicator.TranslatePoint(default, item)!.Value.Y, 0, item.Bounds.Height - 22);
        }
        area.Resources[Sys.TypeScale.FontScale] = 1.25d;
        window.UpdateLayout();
        Assert.True(shortItem.Bounds.Height >= 44);
        shortItem.Label = new Border { Width = 80, Height = 48 };
        drawerItem.Content = new Border { Width = 100, Height = 60 };
        tall.MinHeight = 66;
        window.UpdateLayout();
        Assert.Equal(76, shortItem.Bounds.Height);
        Assert.Equal(60, drawerItem.Bounds.Height);
        Assert.Equal(66, tall.Bounds.Height);
        density.Children.Remove(compact);
        window.UpdateLayout();
        Assert.Equal(360, drawer.ContainerWidth);
        Assert.Equal(66, tall.MinHeight);
    }

    [AvaloniaFact]
    public void DrawerDestinationCanResizeWithoutChangingTheSheetWidth()
    {
        using var clock = new MotionTestClockScope();
        var item = new NavigationDrawerItem { Content = "Reports", IsSelected = true };
        var sheet = new PermanentDrawerSheet { Content = item };
        var window = DialogTests.Show(sheet);
        var sheetSize = sheet.Bounds.Size;
        Assert.Equal(56, item.Bounds.Height);
        foreach (var height in new[] { 36d, 68d, 32d })
        {
            sheet.Resources[Comp.NavigationDrawer.ActiveIndicatorHeight] = height;
            window.UpdateLayout();
            Assert.Equal(sheetSize, sheet.Bounds.Size);
            Assert.Equal(360, sheet.ContainerWidth);
            Assert.Equal(height, item.Bounds.Height);
            Assert.True(item.IsSelected);
        }
        sheet.Resources.Remove(Comp.NavigationDrawer.ActiveIndicatorHeight);
        window.UpdateLayout();
        Assert.Equal(56, item.Bounds.Height);
    }

    [AvaloniaFact]
    public void SuiteUpdatesTheExistingBarAndBodyConsumptionTogether()
    {
        using var clock = new MotionTestClockScope();
        var body = new MaterialWindowInsetsPadding { Insets = new Thickness(0, 0, 0, 100) };
        var item = new NavigationSuiteItem { Icon = Icon(), Label = "Edit", IsSelected = true };
        var page = new NavigationSuiteScaffold
        {
            NavigationSuiteType = NavigationSuiteType.NavigationBar, NavigationItems = { item }, Content = body
        };
        var density = AddScope(page);
        var window = DialogTests.Show(page);
        var button = Assert.IsType<ShortNavigationBarItem>(item.Child);
        var bar = button.FindAncestorOfType<ShortNavigationBar>()!;
        Assert.Equal(80, bar.Bounds.Height);
        Assert.Equal(8, button.Bounds.Y);
        Assert.Equal(20, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Bottom);

        density.Children.Add(new CompactDensityTokenSource());
        window.UpdateLayout();
        Assert.Same(button, item.Child);
        Assert.Equal(48, bar.Bounds.Height);
        Assert.Equal(2, button.Bounds.Y);
        Assert.Equal(52, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Bottom);
        page.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarCompact;
        window.UpdateLayout();
        Assert.Equal(44, item.Bounds.Height);
        Assert.Equal(56, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Bottom);
        page.Resources[Comp.ShortNavigationBar.ContainerHeight] = 60d;
        window.UpdateLayout();
        Assert.Equal(60, item.Bounds.Height);
        Assert.Equal(40, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Bottom);

        density.Children.Clear();
        window.UpdateLayout();
        Assert.Equal(36, body.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Bottom);
        Assert.True(item.IsSelected);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrollableTabsRetainSelectionAndRelayoutTheIndicator(bool native)
    {
        using var clock = new MotionTestClockScope();
        ItemsControl row = native ? new TabControl() : new TabRow { SelectedIndex = 1 };
        row.FlowDirection = FlowDirection.RightToLeft;
        row.Width = 220;
        TabRowAppearance.SetIsScrollable(row, true);
        for (var index = 0; index < 5; index++)
        {
            var label = new Border { Width = 32, Height = 16 };
            row.Items.Add(native ? new TabItem { Header = label } : new Tab { Content = label, IsSelected = index == 1 });
        }
        if (row is TabControl nativeRow) nativeRow.SelectedIndex = 1;
        var stripItem = new TabStripItem { Content = "Recent" };
        var strip = new TabStrip { Items = { stripItem } };
        var area = new StackPanel { Children = { row, strip } };
        var density = AddScope(area);
        var window = DialogTests.Show(area);
        var header = (Control)row.Items[1]!;
        Assert.Equal(48, header.Bounds.Height);
        Assert.Equal(48, stripItem.Bounds.Height);
        Advance();
        var viewport = row.GetVisualDescendants().OfType<TabRowChrome>().Single().Scroller;
        var offset = viewport.Offset;
        density.Children.Add(new CompactDensityTokenSource());
        Advance();
        Assert.Equal(34, header.Bounds.Height);
        Assert.Equal(34, stripItem.Bounds.Height);
        Assert.Equal(new Thickness(10, 0), stripItem.Padding);
        var positions = TabRowAppearance.GetTabPositions(row);
        Assert.Equal(12, positions[0].Left);
        Assert.Equal(58, positions[1].Width);
        var content = row.GetVisualDescendants().OfType<TabRowContent>().Single();
        Assert.Equal(positions[1].ContentWidth, content.IndicatorWidth);
        Assert.Equal(positions[1].Left, content.IndicatorOffset);
        Assert.Equal(1, row is TabControl control ? control.SelectedIndex : ((TabRow)row).SelectedIndex);
        // The same selected index does not trigger a second automatic centering.
        Assert.Equal(offset, viewport.Offset);
        if (row is TabControl tabs) tabs.SelectedIndex = 3;
        else
        {
            ((Tab)header).IsSelected = false;
            ((Tab)row.Items[3]!).IsSelected = true;
            ((TabRow)row).SelectedIndex = 3;
        }
        Advance();
        var selected = (Control)row.Items[3]!;
        Assert.Equal(positions[3].Left, content.IndicatorOffset);
        Assert.InRange(selected.TranslatePoint(default, row)!.Value.X, 0, row.Bounds.Width - selected.Bounds.Width);

        TabRowAppearance.SetMinTabWidth(row, 78);
        stripItem.Padding = new Thickness(16, 0);
        window.UpdateLayout();
        Assert.Equal(78, TabRowAppearance.GetTabPositions(row)[1].Width);
        Assert.Equal(new Thickness(16, 0), stripItem.Padding);

        void Advance()
        {
            for (var frame = 0; frame < 60; frame++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                window.UpdateLayout();
            }
        }
    }

    private static Border Icon() => new() { Width = 18, Height = 18 };
    private static MaterialResource AddScope(Control owner)
    {
        var source = new MaterialResource();
        owner.Resources.MergedDictionaries.Add(source);
        return source;
    }
}
