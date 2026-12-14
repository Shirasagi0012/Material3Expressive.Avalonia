using System.Diagnostics;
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
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SmoothScroll.Avalonia.Controls;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeListBoxThemeTests
{
    [AvaloniaFact]
    public void DeclaredRows_UseNativePointerAndKeyboardSelection()
    {
        using var clock = new MotionTestClockScope();
        var first = new ListBoxItem { Content = "Email receipt", IsSelected = true };
        var disabled = new ListBoxItem { Content = "Unavailable", IsEnabled = false };
        var last = new ListBoxItem { Content = "Paper receipt" };
        var list = new ListBox { Items = { first, disabled, last } };
        list.Resources[MaterialTokens.Comp.ListItem.SelectedContainerColor] = Colors.Navy;
        list.Resources[MaterialTokens.Comp.ListItem.SelectedContentColor] = Colors.White;
        list.Resources[MaterialTokens.Comp.ListItem.DisabledContentColor] = Colors.Gray;
        MaterialInteraction.SetFocusFeedback(list, FocusFeedback.InsetRing);
        var beforeList = new Button { Content = "Before list" };
        var window = Show(new StackPanel { Children = { beforeList, list } });
        try
        {
            Assert.Same(first, list.ContainerFromIndex(0));
            Assert.Same(first, list.SelectedItem);
            Assert.Equal(Colors.Navy, Assert.IsAssignableFrom<ISolidColorBrush>(first.Background).Color);
            Assert.Equal(Colors.Gray, Assert.IsAssignableFrom<ISolidColorBrush>(disabled.Foreground).Color);

            Assert.True(beforeList.Focus());
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            for (var i = 0; i < 40; i++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(first.IsFocused);
            Assert.Equal(1f, Assert.Single(first.GetVisualDescendants().OfType<InsetFocusRingPresenter>()).Progress);

            // Click in the row padding, away from the content.
            var point = last.TranslatePoint(new Point(last.Bounds.Width - 8, last.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Layout(window);
            Assert.Same(last, list.SelectedItem);
            Assert.False(first.IsSelected);
            Assert.True(last.IsSelected);
            Assert.Equal(Colors.Navy, Assert.IsAssignableFrom<ISolidColorBrush>(last.Background).Color);
            var content = Assert.Single(last.GetVisualDescendants().OfType<ContentPresenter>());
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(content.Foreground).Color);

            window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            Assert.Same(first, list.SelectedItem);
            Assert.True(first.IsSelected);
            Assert.False(last.IsSelected);
            Assert.False(disabled.IsSelected);
            Assert.True(first.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task GeneratedRows_VirtualizeRecycleAndKeepNativeRangeSelection()
    {
        var list = new ListBox
        {
            Height = 168,
            ItemsSource = Enumerable.Range(0, 200).ToArray(),
            ItemTemplate = new FuncDataTemplate<int>((value, _) => new TextBlock { Text = $"Row {value}" }),
            SelectionMode = SelectionMode.Multiple,
            SelectedIndex = 0,
        };
        ScrollViewer.SetIsScrollInertiaEnabled(list, false);
        var window = Show(list);
        try
        {
            var viewer = Assert.IsType<ScrollViewer>(list.Scroll);
            Assert.IsType<ScrollViewerPresenter>(viewer.Presenter);
            Assert.False(viewer.IsScrollInertiaEnabled);
            Assert.IsType<VirtualizingStackPanel>(list.ItemsPanelRoot);
            Assert.InRange(list.GetRealizedContainers().Count(), 2, 6);
            Assert.Null(list.ContainerFromIndex(100));
            var initial = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            Assert.True(initial.IsSelected);
            // Avalonia keeps the tab anchor alive outside the viewport. Select a second
            // row so the first stays selected while becoming eligible for recycling.
            list.Selection.Select(1);
            Assert.Equal(1, list.Selection.AnchorIndex);

            viewer.Offset = new Vector(0, 56 * 100);
            Layout(window);
            Assert.True(viewer.Offset.Y > 0);
            Assert.Null(list.ContainerFromIndex(0));
            Assert.Contains(initial, list.GetRealizedContainers());
            Assert.False(initial.IsSelected);
            var recycledIndex = list.IndexFromContainer(initial);
            Assert.Equal(recycledIndex, initial.Content);
            Assert.Equal($"Row {recycledIndex}", Assert.Single(initial.GetVisualDescendants().OfType<TextBlock>()).Text);
            Assert.Equal(new object[] { 0, 1 }, list.SelectedItems!.Cast<object>());

            list.ScrollIntoView(0);
            // BringIntoView animates on the compositor. Wait for the target viewport
            // and the virtualizing panel's layout before using the restored container.
            var elapsed = Stopwatch.StartNew();
            do
            {
                await Task.Delay(16);
                Layout(window);
            }
            while ((viewer.Offset.Y > 0.001 || list.ContainerFromIndex(0) is null)
                   && elapsed.Elapsed < TimeSpan.FromSeconds(2));
            Assert.InRange(viewer.Offset.Y, 0, 0.001);
            var first = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            Assert.True(first.IsSelected);
            list.UnselectAll();
            list.SelectedIndex = 0;
            Assert.True(first.Focus());
            Assert.Single(list.SelectedItems!);
            window.KeyPress(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
            window.KeyRelease(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
            Assert.Equal(new object[] { 0, 1 }, list.SelectedItems!.Cast<object>());
            var next = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
            Assert.True(next.IsSelected);
            Assert.True(next.IsFocused);

            Assert.Null(list.ContainerFromIndex(8));
            for (var index = 2; index <= 8; index++)
            {
                window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                Layout(window);
                Assert.Equal(index, list.SelectedIndex);
                Assert.True(Assert.IsType<ListBoxItem>(list.ContainerFromIndex(index)).IsFocused);
            }
            Assert.True(viewer.Offset.Y > 0);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitThemesAndItemsPanel_TakePrecedenceOverImplicitDefaults()
    {
        var containerTheme = new ControlTheme(typeof(ListBoxItem));
        containerTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
            new FuncControlTemplate<ListBoxItem>((_, _) => new Border { Height = 24 })));
        var itemTheme = new ControlTheme(typeof(ListBoxItem));
        itemTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
            new FuncControlTemplate<ListBoxItem>((_, _) => new Border { Height = 36 })));
        var explicitItem = new ListBoxItem { Theme = itemTheme };
        var list = new ListBox
        {
            Items = { "Generated", explicitItem },
            ItemContainerTheme = containerTheme,
            ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel()),
        };
        var window = Show(list);
        try
        {
            Assert.IsType<StackPanel>(list.ItemsPanelRoot);
            var generated = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            Assert.Same(containerTheme, generated.Theme);
            Assert.Equal(24, generated.Bounds.Height);
            Assert.Same(itemTheme, explicitItem.Theme);
            Assert.Equal(36, explicitItem.Bounds.Height);

            var listTheme = new ControlTheme(typeof(ListBox));
            listTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<ListBox>((_, _) => new Border())));
            list.Theme = listTheme;
            Layout(window);
            Assert.Null(list.Scroll);
            Assert.IsType<Border>(Assert.Single(list.GetVisualChildren()));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LiveCompactDensity_UpdatesRowSizeAndKeepsLocalPadding()
    {
        var first = new ListBoxItem { Content = "Default row" };
        var second = new ListBoxItem { Content = "Custom row", Padding = new Thickness(7) };
        var list = new ListBox { Items = { first, second } };
        var density = new MaterialResource();
        list.Resources.MergedDictionaries.Add(density);
        var window = Show(list);
        try
        {
            Assert.Equal(56, first.Bounds.Height);
            Assert.Equal(new Thickness(16, 10), first.Padding);

            density.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(32, first.Bounds.Height);
            Assert.Equal(new Thickness(8, 4), first.Padding);
            Assert.Equal(new Thickness(7), second.Padding);
            Assert.Equal(13, Assert.IsType<TextBlock>(first.Presenter!.Child).FontSize);
            second.MinHeight = 42;
            list.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
            Layout(window);
            Assert.Equal(16.25, Assert.IsType<TextBlock>(first.Presenter!.Child).FontSize, 2);
            Assert.Equal(42, second.Bounds.Height);
            list.Resources.Remove(MaterialTokens.Sys.TypeScale.FontScale);
            density.Children.Clear();
            Layout(window);
            Assert.Equal(56, first.Bounds.Height);
            Assert.Equal(new Thickness(7), second.Padding);
        }
        finally { window.Close(); }
    }

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow { Width = 360, Height = 300 };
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
}
