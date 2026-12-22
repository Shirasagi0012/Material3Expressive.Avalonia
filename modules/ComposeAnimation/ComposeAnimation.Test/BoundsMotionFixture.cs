using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

internal sealed class BoundsMotionFixture : IDisposable
{
    internal sealed class LogicalHost : Grid
    {
        internal void RemoveLogical(Control child) => LogicalChildren.Remove(child);
        internal void AddLogical(Control child) => LogicalChildren.Add(child);
    }

    private readonly ManualFrameSource frames = new();
    private readonly AnimationTestWindow window;
    private readonly List<Exception> errors = [];

    internal BoundsMotionFixture(Control root)
    {
        window = new AnimationTestWindow(frames) { Width = 480, Height = 160, Content = root };
        window.AnimationRoot.AnimationFailed += (_, e) => errors.Add(e.Exception);
        window.Show();
        Layout();
    }

    internal static TweenSpec<Rect> Linear() =>
        new(TimeSpan.FromMilliseconds(200), easing: new LinearEasing());

    internal void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    internal void Step(int milliseconds)
    {
        frames.Pump(TimeSpan.FromMilliseconds(milliseconds));
        window.UpdateLayout();
    }

    internal Rect Actual(Control child)
    {
        var matrix = child.TransformToVisual(window) ?? throw new InvalidOperationException("Detached child.");
        return new Rect(child.Bounds.Size).TransformToAABB(matrix);
    }

    internal void AssertIdle()
    {
        Assert.Empty(errors);
        Assert.Equal(0, frames.PendingFrameCount);
    }

    internal Exception TakeFailure()
    {
        var error = Assert.Single(errors);
        errors.Clear();
        return error;
    }

    public void Dispose()
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
        frames.Dispose();
    }
}
