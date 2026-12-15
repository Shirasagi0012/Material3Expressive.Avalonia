using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ControlCatalog.Controls;
using ControlCatalog.Pages.Foundation;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Catalog.Tests;

public sealed class ControlCatalogWindowTests
{
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void Sticky_toc_text_stays_on_the_same_pixels_while_layout_catches_up(double scale)
    {
        var window = new ControlCatalog.MainWindow(new CatalogEnvironment(), "native.button");
        try
        {
            window.Show();
            window.SetRenderScaling(scale);
            var shell = window.FindControl<CatalogPageShell>("PageShell")!;
            var viewer = shell.FindControl<ScrollViewer>("PageScrollViewer")!;
            var toc = shell.FindControl<StackPanel>("TocContainer")!;
            var title = shell.FindControl<TextBlock>("TocPageTitle")!;
            viewer.IsScrollInertiaEnabled = false;
            shell.ScrollToAnchor("button-sizes");
            using var initial = window.CaptureRenderedFrame()!;
            Assert.Equal(44, toc.TranslatePoint(default, viewer)!.Value.Y, 5);
            var position = title.TranslatePoint(default, window)!.Value;
            var area = PixelRect.FromRect(new Rect(position, title.Bounds.Size), scale);
            var expected = ReadTitle(initial);
            Assert.Contains(expected, pixel => pixel != expected[0]);
            var start = viewer.Offset.Y;
            using var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Scroll(-.125);
            Assert.True(viewer.Offset.Y > start);
            Scroll(.125);
            Assert.Equal(start, viewer.Offset.Y, 5);

            // MouseWheel() drains the dispatcher and hides the frame between the tracker
            // moving and ScrollChanged catching up. Capture just that frame in each direction.
            void Scroll(double delta)
            {
                title.RaiseEvent(new PointerWheelEventArgs(title, pointer, window, position, 0,
                    new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other),
                    KeyModifiers.None, new Vector(0, delta)));
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var moving = window.GetLastRenderedFrame()!;
                Assert.Equal(expected, ReadTitle(moving));
                using var settled = window.CaptureRenderedFrame()!;
                Assert.Equal(expected, ReadTitle(settled));
            }

            uint[] ReadTitle(WriteableBitmap image)
            {
                var pixels = GC.AllocateArray<uint>(area.Width * area.Height, pinned: true);
                image.CopyPixels(area, Marshal.UnsafeAddrOfPinnedArrayElement(pixels, 0),
                    pixels.Length * sizeof(uint), area.Width * sizeof(uint));
                return pixels;
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Sticky_toc_keeps_click_targets_aligned_after_resize_and_fractional_scrolling()
    {
        var window = new ControlCatalog.MainWindow(new CatalogEnvironment(), "native.button");
        try
        {
            window.Show();
            using (window.CaptureRenderedFrame()) { }
            var shell = window.FindControl<CatalogPageShell>("PageShell")!;
            var viewer = shell.FindControl<ScrollViewer>("PageScrollViewer")!;
            var toc = shell.FindControl<StackPanel>("TocContainer")!;
            var columns = shell.FindControl<Grid>("ContentColumnsGrid")!;
            var stack = shell.FindControl<StackPanel>("PageRootStack")!;
            Assert.Equal(columns.TranslatePoint(default, viewer)!.Value.Y, toc.TranslatePoint(default, viewer)!.Value.Y);

            var wide = window.Width;
            window.Width = 1100;
            using (window.CaptureRenderedFrame()) { }
            Assert.False(toc.IsVisible);
            window.Width = wide;
            using (window.CaptureRenderedFrame()) { }
            Assert.True(toc.IsVisible);
            viewer.Offset = new Vector(0, 390.5);
            using (window.CaptureRenderedFrame()) { }
            Assert.Equal(44, toc.TranslatePoint(default, viewer)!.Value.Y);

            var card = shell.GetVisualDescendants().OfType<ExampleCard>().Single(c => c.AnchorId == "button-sizes");
            var item = toc.GetVisualDescendants().OfType<SelectableSurface>()
                .Single(s => ((TextBlock)s.Content!).Text == card.Title);
            Assert.False(item.IsSelected);
            Click(item);
            Assert.True(item.IsSelected);
            Assert.Equal(card.TranslatePoint(default, stack)!.Value.Y + stack.Margin.Top - 24, viewer.Offset.Y, 5);
            Click(shell.FindControl<TextBlock>("TocPageTitle")!);
            Assert.Equal(0, viewer.Offset.Y);
            Assert.Equal(columns.TranslatePoint(default, viewer)!.Value.Y, toc.TranslatePoint(default, viewer)!.Value.Y);

            void Click(Control control)
            {
                var center = control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value;
                window.MouseDown(center, MouseButton.Left);
                window.MouseUp(center, MouseButton.Left);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Global_density_switch_updates_existing_editors_and_keeps_the_local_preview_compact()
    {
        var environment = Assert.IsType<ControlCatalog.App>(Application.Current).Environment;
        var original = environment.IsCompactDensity;
        var window = new ControlCatalog.MainWindow(environment, "foundation.theme-color") { Width = 1440 };
        try
        {
            environment.IsCompactDensity = false;
            window.Show();
            Flush();
            var page = window.FindDescendantOfType<ThemeAndColorPage>()!;
            var check = page.FindControl<CheckBox>("GlobalCompactCheck")!;
            var current = page.FindControl<ContentControl>("CurrentPreview")!;
            var compact = page.FindControl<ContentControl>("CompactPreview")!;
            var editor = current.FindDescendantOfType<TextBox>()!;
            var local = compact.FindDescendantOfType<TextBox>()!;
            var standardHeight = editor.Bounds.Height;
            var compactHeight = local.Bounds.Height;
            Assert.True(compactHeight > 0 && compactHeight < standardHeight);
            editor.Text = "Project A";
            check.IsChecked = true;
            Flush();
            Assert.True(environment.IsCompactDensity);
            Assert.Equal(compactHeight, editor.Bounds.Height);
            Assert.Equal(compactHeight, local.Bounds.Height);
            Assert.Same(editor, current.FindDescendantOfType<TextBox>());

            environment.IsCompactDensity = false;
            Flush();
            Assert.False(check.IsChecked);
            Assert.Equal(standardHeight, editor.Bounds.Height);
            Assert.Equal(compactHeight, local.Bounds.Height);
            Assert.Equal("Project A", editor.Text);

            void Flush()
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }
        finally
        {
            window.Close();
            environment.IsCompactDensity = original;
        }
    }

    [AvaloniaFact]
    public void Search_opens_the_color_page_and_both_contrast_pickers_update_the_same_environment()
    {
        var environment = new CatalogEnvironment();
        var window = new ControlCatalog.MainWindow(environment);
        try
        {
            window.Show();
            window.FindControl<Button>("SearchTriggerButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.FindControl<TextBox>("SearchBox")!.Text = "Color & Density";
            Dispatcher.UIThread.RunJobs();
            var results = window.FindControl<StackPanel>("SearchResultsPanel")!;
            Assert.IsType<ClickableSurface>(Assert.Single(results.Children)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(window.FindControl<Dialog>("SearchDialog")!.IsOpen);
            window.UpdateLayout();

            var page = window.FindDescendantOfType<ThemeAndColorPage>()!;
            var global = window.FindControl<WrapPanel>("EnvContrastChipsPanel")!.Children.Cast<FilterChip>().ToArray();
            var local = page.FindControl<WrapPanel>("ContrastChipsPanel")!.Children.Cast<FilterChip>().ToArray();
            Assert.Equal(["Standard", "Medium", "High"], local.Select(chip => chip.Content));
            Assert.Equal(local.Select(chip => chip.Tag), global.Select(chip => chip.Tag));

            local[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(0.5, environment.ContrastLevel);
            Assert.True(global[1].IsSelected);
            global[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1.0, environment.ContrastLevel);
            Assert.True(local[2].IsSelected);
            Assert.False(local[1].IsSelected);

            // The quick sheet highlights nearby presets. The example shows exact matches.
            environment.ContrastLevel = 0.505;
            Assert.True(global[1].IsSelected);
            Assert.DoesNotContain(local, chip => chip.IsSelected);
        }
        finally { window.Close(); }
    }
}
