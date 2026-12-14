using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SmoothScroll.Avalonia.Controls;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeTreeViewItemThemeTests
{
    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void CompactNodesKeepChevronAndLeafAlignmentAndLocalOverrides(FlowDirection direction)
    {
        var leaf = new TreeViewItem { Header = "Item", MinHeight = 36, Padding = new Thickness(1), FontSize = 17 };
        var parent = new TreeViewItem { Header = "Folder", Items = { leaf }, IsExpanded = true };
        var tree = new TreeView { Width = 140, FlowDirection = direction, Items = { parent } };
        var density = new MaterialResource();
        tree.Resources.MergedDictionaries.Add(density);
        var window = Show(tree);
        try
        {
            var row = Part<Border>(parent, "PART_LayoutRoot");
            var text = Assert.IsType<TextBlock>(Header(parent).Child);
            var originalSize = text.FontSize;
            Assert.Equal(40, row.Bounds.Height);
            Assert.Equal(36, Header(parent).Bounds.X);
            density.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(26, row.Bounds.Height);
            Assert.Equal(26, Header(parent).Bounds.X);
            Assert.Equal(27, Header(leaf).Bounds.X);
            Assert.Equal(13, text.FontSize);
            Assert.Equal(36, leaf.Bounds.Height);
            Assert.Equal(new Thickness(1), leaf.Padding);
            Assert.Equal(17, Assert.IsType<TextBlock>(Header(leaf).Child).FontSize);
            Click(window, Center(Header(leaf), window));
            Assert.Same(leaf, tree.SelectedItem);
            tree.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
            Layout(window);
            Assert.Equal(16.25, text.FontSize, 2);
            Assert.True(row.Bounds.Height >= text.Bounds.Height + 4);
            tree.Resources.Remove(MaterialTokens.Sys.TypeScale.FontScale);
            density.Children.Clear();
            Layout(window);
            Assert.Equal(40, row.Bounds.Height);
            Assert.Equal(originalSize, text.FontSize);
            Assert.Same(leaf, tree.SelectedItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DeclaredNodes_PresentHeadersAndKeepTheNativeItemsPanel()
    {
        var child = new TreeViewItem
        {
            Header = "Invoice.pdf",
            HeaderTemplate = new FuncDataTemplate<string>((file, _) => new TextBlock { Text = file, Width = 480 }),
        };
        var folder = new TreeViewItem { Header = "Receipts", IsExpanded = true, Items = { child } };
        var tree = new TreeView { Items = { folder } };
        var window = Show(tree);
        try
        {
            var scroll = Assert.Single(tree.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.IsType<ScrollViewerPresenter>(scroll.Presenter);
            Assert.Same(folder, tree.ContainerFromIndex(0));
            Assert.Equal("Receipts", Header(folder).Content);
            Assert.IsType<StackPanel>(folder.ItemsPanelRoot);
            Assert.Same(child, folder.ContainerFromIndex(0));
            Assert.Equal("Invoice.pdf", Header(child).Content);
            Assert.Equal("Invoice.pdf", Assert.IsType<TextBlock>(Header(child).Child).Text);
            Assert.True(Header(child).Bounds.Height > 0);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width);
            var before = Center(Header(child), window);
            scroll.Offset = new Vector(40, 0);
            Layout(window);
            Assert.Equal(40, scroll.Offset.X);
            Assert.Equal(-40, Center(Header(child), window).X - before.X, 3);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NativeInput_ExpandsWithoutSelectingAndNavigatesTheVisibleTree()
    {
        var leaf = new TreeViewItem { Header = "Invoice.pdf" };
        var folder = new TreeViewItem { Header = "Receipts", Items = { leaf } };
        var sibling = new TreeViewItem { Header = "Reports", IsSelected = true };
        var tree = new TreeView { Items = { folder, sibling } };
        var window = Show(tree);
        try
        {
            var chevron = Part<ToggleButton>(folder, "PART_ExpandCollapseChevron");
            Assert.False(chevron.Focusable);
            Assert.False(folder.IsExpanded);
            var chevronPoint = Center(chevron, window);
            for (var i = 0; i < 2; i++)
            {
                Click(window, chevronPoint);
                Assert.True(folder.IsExpanded);
                Assert.True(chevron.IsChecked);
                Assert.True(Header(leaf).IsEffectivelyVisible);
                Assert.False(Part<ToggleButton>(leaf, "PART_ExpandCollapseChevron").IsVisible);
                Assert.Equal(Header(folder).Bounds.X, Header(leaf).Bounds.X);
                Assert.Same(sibling, tree.SelectedItem);

                Click(window, chevronPoint);
                Assert.False(folder.IsExpanded);
                Assert.False(chevron.IsChecked);
                Assert.False(Header(leaf).IsEffectivelyVisible);
                Assert.Same(sibling, tree.SelectedItem);
            }

            Click(window, Center(Header(folder), window));
            Assert.Same(folder, tree.SelectedItem);
            Assert.True(folder.IsKeyboardFocusWithin);
            Press(window, Key.Right, PhysicalKey.ArrowRight);
            Assert.True(folder.IsExpanded);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.Same(leaf, tree.SelectedItem);
            Assert.True(leaf.IsFocused);
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Assert.Same(folder, tree.SelectedItem);
            Assert.True(folder.IsFocused);
            Assert.True(folder.IsExpanded);
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Assert.False(folder.IsExpanded);

            var headerPoint = Header(folder).TranslatePoint(new Point(8, 12), window)!.Value;
            window.MouseDown(headerPoint, MouseButton.Left);
            window.MouseUp(headerPoint, MouseButton.Left);
            window.MouseDown(headerPoint, MouseButton.Left);
            window.MouseUp(headerPoint, MouseButton.Left);
            Layout(window);
            Assert.True(folder.IsExpanded);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void GeneratedNodes_UseTreeDataTemplateAndIndentFromTheLeadingEdge(FlowDirection direction)
    {
        var data = new Node("Project", new Node("Design", new Node("Mockups")));
        var tree = new TreeView
        {
            ItemsSource = new[] { data },
            ItemTemplate = new FuncTreeDataTemplate<Node>(
                (node, _) => new TextBlock { Text = node!.Name }, node => node!.Children),
            FlowDirection = direction,
        };
        var window = Show(tree);
        try
        {
            var root = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
            root.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel());
            Click(window, Center(Part<ToggleButton>(root, "PART_ExpandCollapseChevron"), window));
            Assert.IsType<WrapPanel>(root.ItemsPanelRoot);
            var branch = Assert.IsType<TreeViewItem>(root.ContainerFromIndex(0));
            Click(window, Center(Part<ToggleButton>(branch, "PART_ExpandCollapseChevron"), window));
            var leaf = Assert.IsType<TreeViewItem>(branch.ContainerFromIndex(0));

            Assert.Equal(new[] { 0, 1, 2 }, new[] { root.Level, branch.Level, leaf.Level });
            Assert.Equal("Project", Assert.IsType<TextBlock>(Header(root).Child).Text);
            Assert.Equal("Design", Assert.IsType<TextBlock>(Header(branch).Child).Text);
            Assert.Equal("Mockups", Assert.IsType<TextBlock>(Header(leaf).Child).Text);
            var offset = direction == FlowDirection.LeftToRight ? 16 : -16;
            Assert.Equal(offset, LeadingEdge(branch) - LeadingEdge(root), 3);
            Assert.Equal(offset, LeadingEdge(leaf) - LeadingEdge(branch), 3);
            Click(window, Center(Header(leaf), window));
            Assert.Same(data.Children[0].Children[0], tree.SelectedItem);

            Assert.True(branch.Focus(NavigationMethod.Tab));
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Assert.False(branch.IsExpanded);
            Press(window, Key.Right, PhysicalKey.ArrowRight);
            Assert.True(branch.IsExpanded);

            double LeadingEdge(TreeViewItem item)
            {
                var header = Part<Grid>(item, "PART_Header");
                return header.TranslatePoint(default, window)!.Value.X;
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RowStates_StayWithTheHeaderAndDimDisabledContentOncePerRow()
    {
        var child = new TreeViewItem { Header = "Invoice.pdf" };
        var parent = new TreeViewItem { Header = "Receipts", IsExpanded = true, IsSelected = true, Items = { child } };
        var tree = new TreeView { Foreground = Brushes.Brown, Items = { parent } };
        tree.Resources[MaterialTokens.Comp.ListItem.SelectedContainerColor] = Colors.Navy;
        tree.Resources[MaterialTokens.Comp.ListItem.SelectedContentColor] = Colors.White;
        tree.Resources[MaterialTokens.Sys.State.HoverStateLayerOpacity] = 0.1;
        tree.Resources[MaterialTokens.Sys.State.FocusStateLayerOpacity] = 0.2;
        tree.Resources[MaterialTokens.Sys.State.PressedStateLayerOpacity] = 0.3;
        tree.Resources[MaterialTokens.Sys.State.DisabledContentOpacity] = 0.4;
        var window = Show(tree);
        try
        {
            var row = Part<Border>(parent, "PART_LayoutRoot");
            var parentLayer = Part<Border>(parent, "HeaderStateLayer");
            var childLayer = Part<Border>(child, "HeaderStateLayer");
            Assert.Equal(Colors.Navy, ColorOf(row.Background));
            Assert.Equal(Colors.White, ColorOf(Assert.IsType<TextBlock>(Header(parent).Child).Foreground));
            Assert.Equal(Colors.White, ColorOf(parentLayer.Background));
            Assert.Equal(Colors.White, ColorOf(Part<ToggleButton>(parent, "PART_ExpandCollapseChevron").Foreground));
            Assert.Equal(Colors.Brown, ColorOf(Assert.IsType<TextBlock>(Header(child).Child).Foreground));
            Assert.Equal(Colors.Transparent, ColorOf(Part<Border>(child, "PART_LayoutRoot").Background));
            Assert.True(row.Bounds.Height < parent.Bounds.Height);

            var parentPoint = Center(Header(parent), window);
            var childPoint = Center(Header(child), window);
            window.MouseMove(childPoint);
            Assert.True(parent.IsPointerOver);
            Assert.Equal(0, parentLayer.Opacity);
            Assert.Equal(0.1, childLayer.Opacity, 3);

            Assert.True(child.Focus(NavigationMethod.Tab));
            window.MouseMove(new Point(350, 300));
            Assert.Equal(0, parentLayer.Opacity);
            Assert.Equal(0.2, childLayer.Opacity, 3);
            var adornerLayer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(child));
            Assert.Empty(adornerLayer.Children);

            Assert.True(Part<Border>(child, "PART_LayoutRoot").Focus(NavigationMethod.Tab));
            Assert.Equal(0.2, childLayer.Opacity, 3);
            Assert.Empty(adornerLayer.Children);

            window.MouseMove(parentPoint);
            Assert.Equal(0.1, parentLayer.Opacity, 3);
            window.MouseDown(parentPoint, MouseButton.Left);
            Assert.Equal(0.3, parentLayer.Opacity, 3);
            window.MouseUp(parentPoint, MouseButton.Left);

            parent.IsEnabled = false;
            Layout(window);
            Assert.True(parent.IsSelected);
            Assert.Equal(Colors.Navy, ColorOf(row.Background));
            Assert.Equal(0, parentLayer.Opacity);
            Assert.Equal(0.4, Part<Grid>(parent, "PART_Header").Opacity, 3);
            Assert.Equal(0.4, Part<Grid>(child, "PART_Header").Opacity, 3);
            Assert.Equal(1, Part<ItemsPresenter>(parent, "PART_ItemsPresenter").Opacity);
            Click(window, Center(Part<ToggleButton>(parent, "PART_ExpandCollapseChevron"), window));
            Click(window, childPoint);
            Assert.True(parent.IsExpanded);
            Assert.Same(parent, tree.SelectedItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitItemAndContainerThemes_OverrideTheImplicitTheme()
    {
        var containerTheme = CustomTheme(24);
        var itemTheme = CustomTheme(36);
        var item = new TreeViewItem { Header = "Custom", Theme = itemTheme };
        var tree = new TreeView { Items = { "Generated", item }, ItemContainerTheme = containerTheme };
        var window = Show(tree);
        try
        {
            var generated = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
            Assert.Same(containerTheme, generated.Theme);
            Assert.Equal(24, generated.Bounds.Height);
            Assert.Same(itemTheme, item.Theme);
            Assert.Equal(36, item.Bounds.Height);
        }
        finally { window.Close(); }

        static ControlTheme CustomTheme(double height)
        {
            var theme = new ControlTheme(typeof(TreeViewItem));
            theme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<TreeViewItem>((_, _) => new Border { Height = height })));
            return theme;
        }
    }

    private static ContentPresenter Header(TreeViewItem item) =>
        Part<ContentPresenter>(item, "PART_HeaderPresenter");

    private static T Part<T>(TreeViewItem item, string name) where T : Control =>
        Assert.Single(item.GetTemplateDescendants().OfType<T>(), part => part.Name == name);

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 360, Height = 320 };
        AnimationScope.Initialize(window);
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
    }

    private sealed record Node(string Name, params Node[] Children);
}
