using Avalonia;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class LookaheadNotificationFailureTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task NotificationFailure_ClearsTargetAndCancelsEveryParticipant(bool notifyRoot) => OnUi(() =>
    {
        var clock = new ManualFrameSource();
        var first = Card();
        var second = Card();
        var box = new LookaheadStackPanel { Children = { first, second }, Width = 300, Height = 240 };
        var root = new LookaheadRoot { Child = box, Width = 300, Height = 240 };
        var window = new AnimationTestWindow(clock) { Content = root, Width = 400, Height = 340 };
        try
        {
            window.Show();
            Layout();
            first.TargetSize = second.TargetSize = new Size(140, 60);
            Layout();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Layout();
            Assert.True(first.IsRunning);
            Assert.True(second.IsRunning);

            if (notifyRoot)
            {
                root.TargetLayoutUpdated += Fail;
            }
            else
            {
                Lookahead.AddTargetLayoutUpdatedHandler(first, Fail);
            }

            first.TargetSize = new Size(100, 50);
            var error = Assert.Throws<InvalidOperationException>(() =>
            {
                root.Measure(new Size(300, 240));
                root.Arrange(new Rect(0, 0, 300, 240));
            });
            Assert.Equal("notification failed", error.Message);
            Assert.Null(Lookahead.GetSnapshot(root));
            Assert.Null(first.TargetBounds);
            Assert.False(first.IsRunning);
            Assert.False(second.IsRunning);
            Assert.Equal(0, clock.PendingFrameCount);

            if (notifyRoot)
            {
                root.TargetLayoutUpdated -= Fail;
            }
            else
            {
                Lookahead.RemoveTargetLayoutUpdatedHandler(first, Fail);
            }

            Layout();
            Assert.NotNull(Lookahead.GetSnapshot(root));
            Assert.False(first.IsRunning);
            Assert.False(second.IsRunning);
        }
        finally
        {
            window.Close();
        }

        static void Fail(object? sender, EventArgs args) =>
            throw new InvalidOperationException("notification failed");

        static AnimatedBounds Card() => new()
        {
            Child = new LookaheadTextBlock { Text = "notification" },
            TargetSize = new Size(60, 30),
            BoundsTransform = new BoundsTransform { Spec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200)) }
        };

        void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    });
}
