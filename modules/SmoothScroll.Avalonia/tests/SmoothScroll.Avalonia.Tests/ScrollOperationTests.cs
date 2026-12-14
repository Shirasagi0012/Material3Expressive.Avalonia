using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using SmoothScroll.Avalonia.Controls;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollOperationTests
{
    [AvaloniaTheory]
    [InlineData("scroll", false)]
    [InlineData("offset", false)]
    [InlineData("zoom", false)]
    [InlineData("scroll", true)]
    [InlineData("offset", true)]
    [InlineData("zoom", true)]
    public void QueuedCompletionBelongsToTheRequestAndViewThatPostedIt(string kind, bool reattach)
    {
        // A presenter can be templated and measured before a composition
        // visual exists. The value is immediate, completion is dispatched.
        var first = new ScrollView();
        var next = reattach ? new ScrollView() : first;
        var presenter = new ScrollPresenter { Content = new Border { Width = 500, Height = 500 } };
        presenter.AttachToScrollView(first);
        presenter.UpdateChild();
        presenter.Measure(new Size(100, 100));
        presenter.Arrange(new Rect(0, 0, 100, 100));
        int Start(int step) => kind switch
        {
            "zoom" => presenter.ZoomTo(1 + step * .25, false),
            "offset" => presenter.SetOffsetFromOwner(presenter.Offset, new Vector(0, step * 40), ScrollChangeSource.Programmatic),
            _ => presenter.ScrollTo(new Vector(0, step * 40))
        };

        var events = new List<string>();
        void Observe(ScrollView view)
        {
            view.ScrollCompleted += (_, args) => events.Add($"scroll {args.CorrelationId} {args.Result}");
            view.ZoomCompleted += (_, args) => events.Add($"zoom {args.CorrelationId} {args.Result}");
        }
        Observe(first);
        var oldId = Start(1);
        Assert.True(oldId > 0);
        if (reattach)
        {
            presenter.DetachFromScrollView(first);
            presenter.AttachToScrollView(next);
            Observe(next);
        }
        Dispatcher.UIThread.Post(() => events.Add("between"), DispatcherPriority.Render);
        var newId = Start(2);
        Assert.True(newId > 0);
        if (reattach) Assert.Equal(oldId, newId);
        var axis = kind == "zoom" ? "zoom" : "scroll";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([$"{axis} {oldId} Interrupted", "between", $"{axis} {newId} Completed"], events);
        presenter.DetachFromScrollView(next);
    }
}
