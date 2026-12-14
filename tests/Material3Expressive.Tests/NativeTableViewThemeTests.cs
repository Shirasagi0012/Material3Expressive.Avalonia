using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeTableViewThemeTests
{
    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void CompactHeaderAndRowsStayAlignedAndScaleTogether(FlowDirection direction)
    {
        var table = CreateTable(32, new GridLength(1, GridUnitType.Star));
        table.FlowDirection = direction;
        var density = new MaterialResource();
        table.Resources.MergedDictionaries.Add(density);
        var window = Show(table);
        try
        {
            var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().First();
            var handle = Assert.Single(header.GetVisualDescendants().OfType<Thumb>());
            var row = Assert.IsType<TableViewRow>(table.ContainerFromIndex(0));
            var cell = GetFirstCell(row);
            var text = Assert.IsType<TextBlock>(cell.Presenter!.Child);
            var originalSize = text.FontSize;
            var standardHeight = row.Bounds.Height;
            Assert.Equal(new Thickness(6, 9, 6, 12), row.Padding);
            Assert.Equal(row.Padding, table.FindResource("MaterialTableViewRowPadding"));
            density.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(26, row.Bounds.Height);
            Assert.Equal(26, handle.Bounds.Height);
            Assert.Equal(new Thickness(4), row.Padding);
            Assert.Equal(new Thickness(6, 9, 6, 12), table.FindResource("MaterialTableViewRowPadding"));
            Assert.Equal(new Thickness(4, 0), cell.Padding);
            Assert.Equal(13, text.FontSize);
            Assert.Equal(GetPosition(header, window).X, GetPosition(cell, window).X, 2);
            Assert.Equal(cell.Bounds.Width, header.Bounds.Width, 2);
            cell.Padding = new Thickness(8, 0);
            table.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
            Layout(window);
            Assert.Equal(16.25, text.FontSize, 2);
            Assert.True(row.Bounds.Height >= text.Bounds.Height + 8);
            Assert.Equal(new Thickness(8, 0), cell.Padding);
            Assert.Equal(GetPosition(header, window).X, GetPosition(cell, window).X, 2);
            table.Resources.Remove(MaterialTokens.Sys.TypeScale.FontScale);
            density.Children.Clear();
            Layout(window);
            Assert.Equal(originalSize, text.FontSize);
            Assert.Equal(standardHeight, row.Bounds.Height);
            Assert.Equal(new Thickness(8, 0), cell.Padding);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NativeSelectionAndResize_UseMaterialOnlyTemplateParts()
    {
        var table = CreateTable(4, new GridLength(1, GridUnitType.Star));
        var column = table.Columns![0];
        var window = Show(table);
        try
        {
            var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().First();
            var row = Assert.IsType<TableViewRow>(table.ContainerFromIndex(0));
            var cell = GetFirstCell(row);
            Assert.Equal("Destination", Assert.IsType<TextBlock>(header.Presenter!.Child).Text);
            Assert.Equal("Departure 0", Assert.IsType<TextBlock>(cell.Presenter!.Child).Text);
            Assert.Equal(new Thickness(6, 0), cell.Padding);
            Assert.Equal(cell.Bounds.Width, header.Bounds.Width);

            var second = Assert.IsType<TableViewRow>(table.ContainerFromIndex(1));
            var point = GetPosition(GetFirstCell(second), window) + new Vector(16, 5);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, table.SelectedIndex);
            Assert.True(second.IsSelected);
            Assert.True(second.IsFocused);

            window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            window.KeyRelease(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            Layout(window);
            Assert.Equal(0, table.SelectedIndex);
            Assert.True(row.IsSelected);
            Assert.True(row.IsFocused);
            Assert.False(second.IsSelected);

            var handle = Assert.Single(header.GetVisualDescendants().OfType<Thumb>());
            var widthsBeforeDrag = table.Columns.Select(c => c.ActualWidth).ToArray();
            var handleCenter = GetPosition(handle, window) + new Vector(handle.Bounds.Width / 2, handle.Bounds.Height / 2);
            var dragEnd = handleCenter + new Vector(24, 0);
            window.MouseDown(handleCenter, MouseButton.Left);
            window.MouseMove(dragEnd);
            window.MouseUp(dragEnd, MouseButton.Left);
            Layout(window);
            Assert.True(column.Width.IsAbsolute);
            Assert.Equal(widthsBeforeDrag[0] + 24, column.ActualWidth, 2);
            Assert.Equal(widthsBeforeDrag[1] - 24, table.Columns[1].ActualWidth, 2);
            Assert.Equal(header.Bounds.Width, cell.Bounds.Width);
            Assert.True(row.IsSelected);

            table.CanUserResizeColumns = false;
            Assert.False(handle.IsEnabled);
            column.CanUserResize = true;
            Assert.True(handle.IsEnabled);

            window.FocusManager!.Focus(null);
            Assert.True(row.Focus(NavigationMethod.Tab));
            Layout(window);
            var adornerLayer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(row));
            Assert.Empty(adornerLayer.Children);
            var stateLayer = Assert.Single(row.GetTemplateDescendants().OfType<Border>(), border => border.Name == "StateLayer");
            Assert.True(stateLayer.Opacity > 0);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HeadersStayPinnedAndAlignWithVirtualizedRowsAcrossBothAxes()
    {
        var table = CreateTable(200, new GridLength(370));
        table.Padding = new Thickness(11, 5, 17, 7);
        var window = Show(table);
        try
        {
            var scroller = Assert.IsType<ScrollViewer>(table.Scroll);
            Assert.IsType<ScrollContentPresenter>(scroller.Presenter);
            Assert.IsType<VirtualizingStackPanel>(table.ItemsPanelRoot);
            Assert.InRange(table.GetRealizedContainers().Count(), 2, 8);
            Assert.Null(table.ContainerFromIndex(100));

            var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().First();
            var firstRow = Assert.IsType<TableViewRow>(table.ContainerFromIndex(0));
            var firstCell = GetFirstCell(firstRow);
            var initialHeader = GetPosition(header, window);
            Assert.Equal(initialHeader.X, GetPosition(firstCell, window).X, 2);
            Assert.True(GetPosition(firstCell, window).Y > initialHeader.Y);

            window.MouseWheel(GetPosition(firstCell, window) + new Vector(18, 8), new Vector(0, -1));
            Layout(window);
            Assert.True(scroller.Offset.Y > 0);
            Assert.Equal(initialHeader, GetPosition(header, window));

            var horizontal = Assert.Single(scroller.GetVisualDescendants().OfType<ScrollBar>(),
                bar => bar.Orientation == Orientation.Horizontal);
            Assert.True(horizontal.IsVisible);
            horizontal.Value = 72;
            scroller.Offset = new Vector(scroller.Offset.X, scroller.Extent.Height / 2);
            Layout(window);
            Assert.Equal(72, scroller.Offset.X, 2);
            Assert.Null(table.ContainerFromIndex(0));
            Assert.InRange(table.GetRealizedContainers().Count(), 2, 8);

            var visible = Assert.IsType<TableViewRow>(table.GetRealizedContainers().First());
            var recycledCell = GetFirstCell(visible);
            Assert.Equal($"Departure {table.IndexFromContainer(visible)}", recycledCell.Content);
            var movedHeader = GetPosition(header, window);
            Assert.Equal(initialHeader.Y, movedHeader.Y, 2);
            Assert.Equal(initialHeader.X - 72, movedHeader.X, 2);
            Assert.Equal(movedHeader.X, GetPosition(recycledCell, window).X, 2);
            Assert.Equal(header.Bounds.Width, recycledCell.Bounds.Width, 2);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ThemeVariantChangesAndLocalOverridesReachTheNativeParts()
    {
        var table = CreateTable(2, new GridLength(1, GridUnitType.Star));
        table.Background = Brushes.MistyRose;
        table.Foreground = Brushes.Maroon;
        ScrollViewer.SetHorizontalScrollBarVisibility(table, ScrollBarVisibility.Disabled);
        ScrollViewer.SetIsScrollChainingEnabled(table, false);
        ScrollViewer.SetIsScrollInertiaEnabled(table, false);
        var column = table.Columns![1];
        column.CellTheme = new ControlTheme(typeof(TableViewCell))
        {
            Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(9)) },
        };
        column.HeaderTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock { Text = $"Header: {value}" });
        var window = Show(table);
        try
        {
            var scroller = Assert.IsType<ScrollViewer>(table.Scroll);
            var viewport = Assert.IsType<ScrollContentPresenter>(scroller.Presenter);
            Assert.False(viewport.CanHorizontallyScroll);
            Assert.False(viewport.IsScrollChainingEnabled);
            Assert.False(ScrollViewer.GetIsScrollInertiaEnabled(viewport));
            var row = Assert.IsType<TableViewRow>(table.ContainerFromIndex(0));
            var cell = row.GetVisualDescendants().OfType<TableViewCell>().Last();
            Assert.Same(column.CellTheme, cell.Theme);
            Assert.Equal(new Thickness(9), cell.Presenter!.Padding);
            Assert.Same(Brushes.Maroon, cell.Foreground);

            var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().Last();
            Assert.Equal("Header: Platform", Assert.IsType<TextBlock>(header.Presenter!.Child).Text);
            var headerSurface = Assert.IsType<Border>(header.GetVisualAncestors().OfType<TableViewColumnHeadersPresenter>().Single().Parent);
            var light = Assert.IsAssignableFrom<ISolidColorBrush>(headerSurface.Background).Color;
            table.SelectedIndex = 0;
            Layout(window);
            var lightSelection = Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color;

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(light, Assert.IsAssignableFrom<ISolidColorBrush>(headerSurface.Background).Color);
            Assert.NotEqual(lightSelection, Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color);
            Assert.Same(Brushes.MistyRose, Assert.IsType<Border>(Assert.Single(table.GetVisualChildren())).Background);
            Assert.Equal(new Thickness(9), cell.Presenter.Padding);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowColumns_TrimDefaultTextAndHonorExplicitCellWrapping(bool compact)
    {
        var table = CreateTable(1, new GridLength(80));
        if (compact)
        {
            table.Resources.MergedDictionaries.Add(new MaterialResource { Children = { new CompactDensityTokenSource() } });
            table.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
        }
        var columns = table.Columns!;
        columns[0].Width = new GridLength(80);
        columns[0].Header = "Overlong column header";
        columns[1].CellTemplate = new FuncDataTemplate<Departure>((value, _) =>
        {
            var block = new TextBlock
            {
                Text = value!.Destination,
                TextTrimming = TextTrimming.None,
                TextWrapping = TextWrapping.Wrap,
            };
            if (compact) { block.FontSize = 14; block.LineHeight = 20; }
            return block;
        });
        table.ItemsSource = new[] { new Departure("Repeated very long destination name", 1) };
        var window = Show(table);
        try
        {
            var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().First();
            var row = Assert.IsType<TableViewRow>(table.ContainerFromIndex(0));
            var cells = row.GetVisualDescendants().OfType<TableViewCell>().ToArray();
            Assert.True(Assert.Single(Assert.IsType<TextBlock>(header.Presenter!.Child).TextLayout.TextLines).HasCollapsed);
            Assert.True(Assert.Single(Assert.IsType<TextBlock>(cells[0].Presenter!.Child).TextLayout.TextLines).HasCollapsed);

            var wrapped = Assert.IsType<TextBlock>(cells[1].Presenter!.Child);
            Assert.Same(TextTrimming.None, wrapped.TextTrimming);
            if (compact)
            {
                Assert.Equal(14, wrapped.FontSize);
                Assert.Equal(20, wrapped.LineHeight);
            }
            Assert.True(wrapped.TextLayout.TextLines.Count > 1);
            Assert.True(row.Bounds.Height >= wrapped.Bounds.Height + row.Padding.Top + row.Padding.Bottom);
        }
        finally { window.Close(); }
    }

    private static TableView CreateTable(int count, GridLength secondWidth) => new()
    {
        Width = 300,
        Height = 184,
        ItemsSource = Enumerable.Range(0, count).Select(i => new Departure($"Departure {i}", i + 1)).ToArray(),
        Columns =
        {
            new TableViewColumn { Header = "Destination", Width = new GridLength(140), Binding = new Binding(nameof(Departure.Destination)) },
            new TableViewColumn { Header = "Platform", Width = secondWidth, Binding = new Binding(nameof(Departure.Platform)) },
        },
    };

    private static TableViewCell GetFirstCell(TableViewRow row) =>
        row.GetVisualDescendants().OfType<TableViewCell>().First();

    private static Point GetPosition(Control control, Window window) =>
        control.TranslatePoint(default, window)!.Value;

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow { Width = 360, Height = 260, RequestedThemeVariant = ThemeVariant.Light };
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

    public sealed record Departure(string Destination, int Platform);
}
