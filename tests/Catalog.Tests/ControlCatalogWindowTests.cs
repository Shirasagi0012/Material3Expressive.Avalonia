using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ControlCatalog.Pages.Foundation;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Catalog.Tests;

public sealed class ControlCatalogWindowTests
{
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
