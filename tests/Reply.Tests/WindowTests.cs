using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Xunit;

namespace Reply.Tests;

public class WindowTests
{
    [AvaloniaFact]
    public void SearchOpensAResultWithoutReplacingTheList()
    {
        var window = new MainWindow { Width = 500, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var search = window.FindControl<DockedSearchBar>("Search")!;
            var box = window.FindControl<SearchBarInputField>("SearchBox")!;
            void Render()
            {
                for (var i = 0; i < 4; ++i)
                {
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
            }
            void Find()
            {
                window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
                window.KeyRelease(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
                Render();
                Assert.True(search.IsExpanded);
                Assert.True(box.IsFocused);
            }

            Find();
            var empty = Assert.Single(search.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "No search history");
            Assert.True(empty.IsEffectivelyVisible);
            window.KeyTextInput("bon");
            Render();
            Assert.Equal(2, Assert.Single(model.SearchResults).Id);
            Assert.False(empty.IsEffectivelyVisible);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            Render();
            Assert.False(search.IsExpanded);
            Assert.Equal("bon", model.SearchText);
            Find();
            Assert.Equal("bon", box.SelectedText);
            var row = Assert.Single(search.GetVisualDescendants().OfType<ListItem>());
            var point = row.TranslatePoint(new Point(80, row.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Render();
            Assert.False(search.IsExpanded);
            Assert.Equal("", model.SearchText);
            Assert.True(model.DetailOpen);
            Assert.Equal(2, model.OpenedEmail?.Id);
            Assert.Equal(12, model.Emails.Count);
            Find();
            Assert.False(model.DetailOpen);
            window.KeyTextInput("Frank");
            Render();
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            Render();
            Assert.False(search.IsExpanded);
            Assert.Equal("Frank", model.SearchText);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactLayoutUpdatesOnlyTheCurrentWindowAndRestoresTheOriginalSpacing()
    {
        var window = new MainWindow { Width = 940, Height = 720 };
        var other = new MainWindow { Width = 940, Height = 720 };
        try
        {
            foreach (var instance in new[] { window, other })
            {
                AnimationScope.SetDurationScale(instance, 0);
                instance.Show();
            }
            static (double Gap, Thickness Padding) Read(MainWindow instance)
            {
                Dispatcher.UIThread.RunJobs();
                instance.UpdateLayout();
                var rail = instance.FindControl<NavigationRail>("Rail")!;
                var items = rail.GetVisualDescendants().OfType<NavigationRailItem>().ToArray();
                var gap = items[1].Bounds.Top - items[0].Bounds.Bottom;
                var card = instance.GetVisualDescendants().OfType<Card>().First(c => c.Classes.Contains("email"));
                return (gap, card.Padding);
            }
            var choice = window.FindControl<MenuItem>("CompactLayout")!;
            var normal = (4d, new Thickness(20));
            Assert.Equal(normal, Read(window));
            choice.IsChecked = true;
            Assert.Equal((2d, new Thickness(16, 12)), Read(window));
            Assert.Equal(normal, Read(other));
            choice.IsChecked = false;
            Assert.Equal(normal, Read(window));
        }
        finally { other.Close(); window.Close(); }
    }

    [AvaloniaFact]
    public void PermanentNavigationFitsInsideTheDrawersAvailableHeight()
    {
        var window = new MainWindow { Width = 1300, Height = 750 };
        try
        {
            window.Show();
            var drawer = window.FindControl<PermanentDrawerSheet>("DesktopDrawer")!;
            drawer.WindowInsets = new Thickness(0, 22, 0, 19);
            window.UpdateLayout();
            Assert.True(drawer.IsEffectivelyVisible);
            var content = Assert.IsAssignableFrom<Control>(drawer.Content);
            var bounds = new Rect(content.Bounds.Size).TransformToAABB(content.TransformToVisual(drawer)!.Value);
            Assert.Equal(22, bounds.Y);
            Assert.Equal(drawer.Bounds.Height - 19, bounds.Bottom);
        }
        finally { window.Close(); }
    }
}
