using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class DemoWindowTests
{
    [AvaloniaFact]
    public void Command_line_keeps_switch_priority_case_and_fallback()
    {
        Check(["--carousel", "--unknown", "--app-bars"], typeof(AppBarDemo));
        Check(["--bottom-sheet-scaffold", "--modal-bottom-sheet"], typeof(ModalBottomSheetDemo));
        Check(["--SEARCH-GAP"], typeof(MainWindow));
        Check(null, typeof(MainWindow));

        static void Check(string[]? args, Type expected)
        {
            var window = DemoWindows.CreateMainWindow(args);
            try { Assert.IsType(expected, window); }
            finally { window.Close(); }
        }
    }

    [AvaloniaTheory]
    [InlineData("Search popup", "--search-popup", "Search popup")]
    [InlineData("Search popup with gap", "--search-gap", "Search popup with gap")]
    [InlineData("Full-screen search", "--search-full-screen", "FullScreen search")]
    [InlineData("Contained search", "--search-contained", "Contained search")]
    public void Buttons_and_switches_open_the_same_presentation_in_separate_windows(
        string caption, string option, string title)
    {
        var main = new MainWindow();
        var startup = DemoWindows.CreateMainWindow([option]);
        try
        {
            Assert.IsType<ExpandedSearchBarDemo>(startup);
            Assert.Equal(title, startup.Title);
            main.Show();
            var button = main.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, caption));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var child = Assert.Single(main.OwnedWindows);
            Assert.IsType<ExpandedSearchBarDemo>(child);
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
