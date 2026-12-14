using Avalonia;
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

public class DraftTests
{
    [AvaloniaFact]
    public void CompactComposerResumesKeyboardInputAndIsolatesHistoryOnAccountChange()
    {
        var window = new MainWindow { Width = 400, Height = 640 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var editor = window.FindControl<MessageEditor>("Editor")!;
            var compose = window.FindControl<ExtendedFloatingActionButton>("MobileCompose")!;
            var to = editor.FindControl<StateTextField>("Recipients")!;
            var body = editor.FindControl<StateTextField>("Body")!;
            var save = Assert.IsType<Button>(editor.ConfirmButton);
            void Layout()
            {
                for (var i = 0; i < 3; ++i)
                {
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
            }
            void Click(Button button)
            {
                var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Layout();
            }
            void Escape()
            {
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
                Layout();
                Assert.False(editor.IsOpen);
            }

            Click(compose);
            Assert.True(editor.IsOpen);
            Assert.True(to.IsFocused);
            Assert.False(save.IsEffectivelyEnabled);
            window.KeyTextInput("Kim");
            Assert.True(body.Focus());
            window.KeyTextInput("See you");
            Layout();
            Assert.True(save.IsEffectivelyEnabled);
            Assert.True(body.CanUndo);
            Escape();

            var choices = window.FindControl<MenuItem>("Accounts")!.Items.OfType<MenuItem>().ToArray();
            choices[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Layout();
            Click(compose);
            Assert.Equal("", body.EditingState.Text);
            Assert.False(body.CanUndo);
            Escape();
            choices[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Layout();
            Click(compose);
            Assert.Equal("Kim", to.EditingState.Text);
            Assert.Equal("See you", body.EditingState.Text);
            Assert.True(body.CanUndo);
            Click(save);
            Assert.False(editor.IsOpen);
            var sent = Assert.Single(model.Emails);
            Assert.Equal("Kim", sent.SentTo);
            Assert.Equal("(No subject)", sent.Subject);
            Assert.Equal("See you", sent.Body);
            Assert.True(model.DetailOpen);
            Assert.False(body.CanUndo);

            model.Navigate(MailFolder.Inbox);
            var trip = model.Emails[4];
            model.Open(trip);
            Layout();
            var actions = window.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("reply-action") && button.DataContext == trip).ToArray();
            Assert.Equal(2, actions.Length);
            foreach (var action in actions)
            {
                action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Layout();
                Assert.True(editor.IsOpen);
                Assert.True(body.IsFocused);
                Assert.Equal(Equals(action.Content, "Reply") ? "Trevor Hansen" : "Trevor Hansen, Kim Alen, Allison Trabucco",
                    to.EditingState.Text);
                Escape();
                Assert.True(model.DetailOpen);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(700, "ModalDrawer")]
    [InlineData(700, "Rail")]
    [InlineData(1260, "DesktopDrawer")]
    public async Task ComposeFromNavigationClosesDrawerAndFocusesRecipients(int width, string name)
    {
        var window = new MainWindow { Width = width, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var editor = window.FindControl<MessageEditor>("Editor")!;
            var drawer = window.FindControl<ModalNavigationDrawer>("ModalDrawer")!;
            var parent = window.FindControl<Control>(name)!;
            if (parent == drawer)
            {
                await drawer.State.SnapToAsync(DrawerValue.Open);
                parent = Assert.IsType<ModalDrawerSheet>(drawer.DrawerContent);
            }
            window.UpdateLayout();
            var button = Assert.Single(parent.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("compose"));
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            for (var i = 0; i < 5; ++i)
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                await Task.Yield();
            }
            Assert.True(drawer.State.IsClosed);
            Assert.True(editor.IsOpen);
            Assert.True(editor.FindControl<StateTextField>("Recipients")!.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RepliesKeepSeparateRecipientsAndOnlySaveTheActiveDraft()
    {
        using var model = new ReplyViewModel();
        var trip = model.Emails[4];
        model.BeginDraft(trip);
        var single = model.Draft;
        Assert.Equal("Trevor Hansen", single.To.Text);
        Assert.Equal(trip.Subject, single.Subject.Text);
        Assert.False(model.SaveToSent());
        single.Body.SetTextAndPlaceCursorAtEnd("Thanks");
        model.BeginDraft(trip, replyAll: true);
        var all = model.Draft;
        Assert.Equal("Trevor Hansen, Kim Alen, Allison Trabucco", all.To.Text);
        Assert.Equal("", all.Body.Text);
        all.Body.SetTextAndPlaceCursorAtEnd("Let's go!");
        Assert.True(model.SaveToSent());
        Assert.False(model.SaveToSent());
        var sent = Assert.Single(model.Emails);
        Assert.Same(sent, model.OpenedEmail);
        Assert.Equal(MailFolder.Sent, model.Folder);
        Assert.Equal(all.To.Text, sent.SentTo);
        Assert.Equal("Let's go!", sent.Body);
        model.SearchText = "Trevor";
        Assert.Same(sent, Assert.Single(model.SearchResults));
        model.BeginDraft(trip);
        Assert.Same(single, model.Draft);
        Assert.True(model.SaveToSent());
        Assert.Equal(2, model.Emails.Count);
        Assert.NotEqual(sent.Id, model.OpenedEmail?.Id);
        model.BeginDraft(trip, replyAll: true);
        Assert.NotSame(all, model.Draft);
        Assert.Empty(model.Draft.Body.Text);
        model.Navigate(MailFolder.Inbox);
        Assert.Equal(12, model.Emails.Count);
        Assert.Same(trip, model.Emails[4]);
    }
}
