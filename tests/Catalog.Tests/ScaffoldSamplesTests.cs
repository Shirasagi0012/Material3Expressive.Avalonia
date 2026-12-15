using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class ScaffoldSamplesTests
{
    [AvaloniaFact]
    public void Only_the_clicked_bar_and_placement_change()
    {
        var samples = new ScaffoldSamples();
        var bars = new NavigationBarSamples();
        var owner = new Window
        {
            Content = new StackPanel { Children = { samples, bars } }, Width = 900, Height = 900,
        };
        try
        {
            owner.Show();
            var scaffold = samples.FindControl<Scaffold>("DemoScaffold")!;
            var footer = Assert.IsType<NavigationBar>(scaffold.BottomBar).Items.OfType<NavigationBarItem>().ToArray();
            var separate = bars.FindControl<NavigationBar>("DemoNavigationBar")!.Items.OfType<NavigationBarItem>().ToArray();
            var compact = bars.FindControl<ShortNavigationBar>("DemoShortNavigationBar")!.Items.OfType<ShortNavigationBarItem>().ToArray();
            Click(footer[1]);
            Assert.Same(footer[1], Assert.Single(footer, b => b.IsSelected));
            Assert.Same(separate[0], Assert.Single(separate, b => b.IsSelected));
            Click(separate[2]);
            Click(compact[1]);
            Assert.Same(footer[1], Assert.Single(footer, b => b.IsSelected));
            Assert.Same(separate[2], Assert.Single(separate, b => b.IsSelected));
            Assert.Same(compact[1], Assert.Single(compact, b => b.IsSelected));
            foreach (var position in Enum.GetValues<FabPosition>())
            {
                Click(samples.GetLogicalDescendants().OfType<Button>().Single(b => Equals(position, b.Tag)));
                Assert.Equal(position, scaffold.FloatingActionButtonPosition);
            }
        }
        finally { owner.Close(); }

        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    [AvaloniaFact]
    public void Detach_releases_visible_and_queued_requests_before_reuse()
    {
        var samples = new ScaffoldSamples();
        var owner = new Window { Content = samples, Width = 800, Height = 900 };
        try
        {
            owner.Show();
            var state = samples.FindControl<SnackbarHost>("DemoScaffoldSnackbar")!.State;
            var scaffold = samples.FindControl<Scaffold>("DemoScaffold")!;
            var button = samples.GetLogicalDescendants().OfType<Button>().Single(b => Equals("Show snackbar", b.Content));
            var fab = Assert.IsType<FloatingActionButton>(scaffold.FloatingActionButton);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("Scaffold positions this message above the FAB", state.CurrentSnackbarData?.Visuals.Message);
            owner.Content = null;
            Dispatcher.UIThread.RunJobs();
            Assert.Null(state.CurrentSnackbarData);
            owner.Content = samples;
            owner.UpdateLayout();
            fab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("New item created", state.CurrentSnackbarData?.Visuals.Message);
            state.CurrentSnackbarData!.Dismiss();
            Dispatcher.UIThread.RunJobs();
            Assert.Null(state.CurrentSnackbarData);
        }
        finally { owner.Close(); }
    }
}
