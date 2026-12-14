using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    [AvaloniaTheory]
    [InlineData(500, "BottomNavigation")]
    [InlineData(720, "Rail")]
    [InlineData(1300, "DesktopDrawer")]
    [InlineData(720, "ModalDrawer")]
    public async Task DestinationsSelectAndSearchTheSameMailboxAtEachWidth(int width, string surface)
    {
        var window = new MainWindow { Width = width, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var navigation = window.FindControl<Control>(surface)!;
            Assert.True(navigation.IsEffectivelyVisible);
            var drawer = navigation as ModalNavigationDrawer;
            var contents = drawer == null ? navigation : Assert.IsType<ModalDrawerSheet>(drawer.DrawerContent);
            var buttons = contents.GetVisualDescendants().OfType<Button>()
                .Where(button => button is NavigationBarItem or NavigationRailItem or NavigationDrawerItem).ToArray();
            Assert.Equal(["Inbox", "Direct Messages", "Articles", "Groups"],
                buttons.Select(button => AutomationProperties.GetName(button) ?? button.Content as string));
            async Task Select(int index, params int[] expected)
            {
                if (drawer != null)
                {
                    await drawer.State.SnapToAsync(DrawerValue.Open);
                    window.UpdateLayout();
                }
                var button = buttons[index];
                Assert.True(button.IsEffectivelyEnabled);
                var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                if (drawer != null) Assert.Equal(DrawerValue.Closed, drawer.State.TargetValue);
                Assert.Same(button, Assert.Single(buttons, candidate => candidate switch
                {
                    NavigationRailItem item => item.IsSelected,
                    NavigationBarItem item => item.IsSelected,
                    NavigationDrawerItem item => item.IsSelected,
                    _ => false
                }));
                Assert.False(model.DetailOpen);
                Assert.Empty(model.SearchText);
                Assert.False(model.HasSelection);
                Assert.Equal(expected, model.Emails.Select(mail => mail.Id));
                Assert.Contains(model.OpenedEmail!, model.Emails);
            }
            model.ToggleSelection(model.Emails[0]);
            model.SearchText = "Frank";
            await Select(1, 1, 2, 6, 9);
            model.SearchText = "Allison";
            Assert.Equal(2, Assert.Single(model.SearchResults).Id);
            await Select(2, 0, 5, 7, 8, 10, 11);
            await Select(3, 3, 4);
            await Select(0, Enumerable.Range(0, 12).ToArray());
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
                var gap = items[1].TranslatePoint(default, rail)!.Value.Y
                    - items[0].TranslatePoint(new Point(0, items[0].Bounds.Height), rail)!.Value.Y;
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
    public void AccountMenuIsolatesMailboxStateAndCancelsTheOldUndo()
    {
        var window = new MainWindow { Width = 960, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var accounts = window.FindControl<MenuItem>("Accounts")!;
            var choices = accounts.Items.OfType<MenuItem>().ToArray();
            Assert.Equal(3, choices.Length);
            Assert.False(choices[0].IsEnabled);
            var first = Assert.IsType<ReplyViewModel>(window.DataContext);
            var opened = first.Emails[0];
            opened.IsStarred = false;
            var search = window.FindControl<SearchBarInputField>("SearchBox")!;
            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            window.KeyRelease(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            window.KeyTextInput("Frank");
            Assert.True(search.CanUndo);
            Assert.Equal("Frank", first.SearchText);
            var oldSearch = search.EditingState;
            first.ToggleSelection(opened);
            var archive = Assert.Single(window.GetVisualDescendants().OfType<IconButton>(),
                button => AutomationProperties.GetName(button) == "Archive");
            archive.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var state = window.FindControl<SnackbarHost>("Messages")!.State;
            var old = Assert.IsAssignableFrom<ISnackbarData>(state.CurrentSnackbarData);
            first.ToggleSelection(first.Emails[0]);
            foreach (var choice in choices.Skip(1))
            {
                choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Null(state.CurrentSnackbarData);
                Assert.False(choice.IsEnabled);
                var other = Assert.IsType<ReplyViewModel>(window.DataContext);
                Assert.Equal(choice.Header, other.Account.DisplayName);
                Assert.NotSame(first.ProfileImage, other.ProfileImage);
                Assert.NotSame(opened, other.Emails[0]);
                Assert.True(other.Emails[0].IsStarred);
                Assert.False(other.HasSelection);
                Assert.Empty(other.SearchText);
                search.Undo();
                Assert.Empty(other.SearchText);
                Assert.False(search.CanUndo);
                Assert.False(search.CanRedo);
                Assert.NotSame(oldSearch, search.EditingState);
                Assert.Equal(12, other.Emails.Count);
                old.PerformAction();
                Assert.False(other.UndoLastMove());
            }
            choices[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Same(first, window.DataContext);
            Assert.Equal(11, first.Emails.Count);
            Assert.False(first.HasSelection);
            Assert.Empty(first.SearchText);
            first.Navigate(MailFolder.Archive);
            Assert.Same(opened, Assert.Single(first.Emails));
            Assert.False(opened.IsStarred);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReadingStartsWithTheOpenedMessageAndKeepsOtherFoldersOut()
    {
        var window = new MainWindow { Width = 1000, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var scroll = window.FindControl<ScrollViewer>("ThreadScroll")!;
            Card[] Cards()
            {
                window.UpdateLayout();
                return scroll.GetVisualDescendants().OfType<Card>().Where(card => card.Classes.Contains("thread")).ToArray();
            }
            var opened = model.Emails[0];
            var initial = Cards();
            Assert.Same(opened, initial.First().DataContext);
            Assert.Equal(opened.Threads, initial.Skip(1).Select(card => (Email)card.DataContext!));
            Assert.Equal("8 Messages", opened.MessageCount);
            var paris = model.Emails[2];
            model.Open(paris);
            var cards = Cards();
            Assert.Same(paris, cards[0].DataContext);
            Assert.Single(cards, card => card.DataContext == paris);
            Assert.Contains(cards[0].GetVisualDescendants().OfType<TextBlock>(), text => text.Text == paris.CreatedAt);
            model.MoveOpenedTo(MailFolder.Archive);
            Assert.DoesNotContain(Cards(), card => card.DataContext == paris);
            model.Navigate(MailFolder.Archive);
            Assert.Same(paris, Assert.Single(Cards()).DataContext);
            Assert.Equal("1 Message", paris.MessageCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AttachmentPreviewLoadsTheSelectedPhotoAndEscapeKeepsTheConversation()
    {
        var window = new MainWindow { Width = 420, Height = 660 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var paris = model.Emails[2];
            model.Open(paris);
            window.UpdateLayout();
            var photo = window.FindControl<Image>("PreviewPhoto")!;
            Assert.Null(photo.Source);
            var dialog = window.FindControl<AlertDialog>("AttachmentPreview")!;
            var buttons = window.GetVisualDescendants().OfType<Button>()
                .Where(button => button.DataContext is EmailAttachment).ToArray();
            Assert.Equal(4, buttons.Length);
            foreach (var button in buttons)
            {
                var file = Assert.IsType<EmailAttachment>(button.DataContext);
                Assert.Equal(160, file.Thumbnail!.PixelSize.Width);
                Assert.Equal(file.Description, AutomationProperties.GetName(button));
                var point = button.TranslatePoint(new Point(28, 28), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(dialog.IsOpen);
                Assert.Equal(file.Description, dialog.Title);
                Assert.Equal(1000, photo.Source!.Size.Width);
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(dialog.IsOpen);
                Assert.True(model.DetailOpen);
                Assert.Same(paris, model.OpenedEmail);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DetailActionsNeverOperateOnTheListSelection()
    {
        var window = new MainWindow { Width = 940, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var opened = model.Emails[1];
            var selected = model.Emails[2];
            model.Open(opened);
            model.ToggleSelection(selected);
            var options = Assert.Single(window.GetVisualDescendants().OfType<IconButton>(),
                button => AutomationProperties.GetName(button) == "More options");
            var menu = Assert.IsType<MenuFlyout>(options.Flyout);
            var archive = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Archive"));
            archive.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.DoesNotContain(opened, model.Emails);
            Assert.Same(selected, Assert.Single(model.Emails, mail => mail.IsSelected));
            Assert.Equal(1, model.SelectionCount);
            var state = window.FindControl<SnackbarHost>("Messages")!.State;
            var previous = Assert.IsAssignableFrom<ISnackbarData>(state.CurrentSnackbarData);
            Assert.Equal("Moved to Archive", previous.Visuals.Message);
            var delete = Assert.Single(window.GetVisualDescendants().OfType<IconButton>(),
                button => AutomationProperties.GetName(button) == "Delete");
            delete.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            previous.PerformAction();
            Assert.DoesNotContain(selected, model.Emails);
            Assert.DoesNotContain(opened, model.Emails);
            var latest = Assert.IsAssignableFrom<ISnackbarData>(state.CurrentSnackbarData);
            Assert.Equal("Moved to Trash", latest.Visuals.Message);
            latest.PerformAction();
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(selected, model.Emails);
            Assert.DoesNotContain(opened, model.Emails);

            var profile = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => AutomationProperties.GetName(button) == "Profile");
            var folders = Assert.IsType<MenuFlyout>(profile.Flyout);
            var folder = folders.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Archive"));
            folder.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Same(opened, Assert.Single(model.Emails));
            menu.ShowAt(options);
            Dispatcher.UIThread.RunJobs();
            Assert.False(archive.IsVisible);
            var restore = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Move to inbox"));
            Assert.True(restore.IsEffectivelyVisible);
            restore.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.Hide();
            Assert.True(model.IsEmpty);
            var back = Assert.Single(window.GetVisualDescendants().OfType<IconButton>(),
                button => AutomationProperties.GetName(button) == "Back to inbox");
            back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(12, model.Emails.Count);
        }
        finally { window.Close(); }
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
