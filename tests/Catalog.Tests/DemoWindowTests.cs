using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class DemoWindowTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DensityDemoMeasuresBothFormsAndKeepsTheSameEditorsOnTextScaling(bool dark)
    {
        var window = Assert.IsType<CompactDensityDemo>(DemoWindows.CreateMainWindow(["--density"]));
        try
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Show();
            var standard = window.FindControl<ContentControl>("StandardSample")!;
            var compact = window.FindControl<ContentControl>("CompactSample")!;
            CheckHeights();
            var editor = compact.FindDescendantOfType<TextBox>()!;
            editor.Text = "Notes";
            var scale = window.FindControl<CheckBox>("TextScale")!;
            scale.IsChecked = true;
            CheckHeights();
            Assert.Same(editor, compact.FindDescendantOfType<TextBox>());
            Assert.Equal("Notes", editor.Text);
            Assert.NotEqual(editor.Text, standard.FindDescendantOfType<TextBox>()!.Text);

            void CheckHeights()
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.InRange(compact.Bounds.Height, 1, standard.Bounds.Height * .8);
                Assert.Equal($"{compact.Bounds.Height:0} DIP", window.FindControl<TextBlock>("CompactHeight")!.Text);
                Assert.Equal($"{standard.Bounds.Height:0} DIP", window.FindControl<TextBlock>("StandardHeight")!.Text);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Command_line_keeps_switch_priority_case_and_fallback()
    {
        Check(["--carousel", "--unknown", "--app-bars"], typeof(AppBarDemo));
        Check(["--bottom-sheet-scaffold", "--modal-bottom-sheet"], typeof(ModalBottomSheetDemo));
        Check(["--SEARCH-GAP"], typeof(MainWindow));
        Check(["--trace-rail-layout"], typeof(MainWindow));
        Check(["--trace-rail-layout", "--carousel"], typeof(CarouselDemo));
        Check(null, typeof(MainWindow));

        static void Check(string[]? args, Type expected)
        {
            var window = DemoWindows.CreateMainWindow(args);
            try { Assert.IsType(expected, window); }
            finally { window.Close(); }
        }
    }

    [AvaloniaFact]
    public void Each_shortcut_has_a_unique_visible_button_and_each_switch_has_one_owner()
    {
        var main = new MainWindow();
        try
        {
            var captions = DemoWindows.Entries.Select(d => d.Caption).ToArray();
            var options = DemoWindows.Entries.Select(d => d.Option).OfType<string>().ToArray();
            Assert.Distinct(captions);
            Assert.Distinct(options);
            var links = main.FindControl<WrapPanel>("DemoLinks")!;
            Assert.Equal(captions.Order(StringComparer.OrdinalIgnoreCase),
                links.Children.Cast<Button>().Where(b => b.IsVisible).Select(b => b.Content));
        }
        finally { main.Close(); }
    }

    [AvaloniaFact]
    public void Inline_stroke_example_opens_in_the_current_owner()
    {
        var samples = new SelectionSamples();
        var owner = new Window { Content = samples };
        try
        {
            owner.Show();
            var button = samples.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "路径效果示例"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsType<CheckBoxStrokeDemo>(Assert.Single(owner.OwnedWindows));
        }
        finally { owner.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("Modal bottom sheet", "--modal-bottom-sheet", "Modal bottom sheet", typeof(ModalBottomSheetDemo))]
    [InlineData("Bottom sheet", "--bottom-sheet", "Bottom sheet", typeof(BottomSheetDemo))]
    [InlineData("Persistent bottom sheet", "--bottom-sheet-scaffold", "Persistent bottom sheet", typeof(BottomSheetScaffoldDemo))]
    [InlineData("Search popup", "--search-popup", "Search popup", typeof(ExpandedSearchBarDemo))]
    [InlineData("Search popup with gap", "--search-gap", "Search popup with gap", typeof(ExpandedSearchBarDemo))]
    [InlineData("Full-screen search", "--search-full-screen", "FullScreen search", typeof(ExpandedSearchBarDemo))]
    [InlineData("Contained search", "--search-contained", "Contained search", typeof(ExpandedSearchBarDemo))]
    public void Buttons_and_switches_open_the_same_presentation_in_separate_windows(
        string caption, string option, string title, Type type)
    {
        var main = new MainWindow();
        var startup = DemoWindows.CreateMainWindow([option]);
        try
        {
            Assert.IsType(type, startup);
            Assert.Equal(title, startup.Title);
            main.Show();
            var button = main.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, caption));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var child = Assert.Single(main.OwnedWindows);
            Assert.IsType(type, child);
            Assert.Equal(title, child.Title);
            Assert.NotSame(startup, child);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(2, main.OwnedWindows.Count);
        }
        finally
        {
            startup.Close();
            main.Close();
        }
    }
}
