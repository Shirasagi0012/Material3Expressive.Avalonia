using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using SmoothScroll.Avalonia.Interaction;
using SmoothScroll.Avalonia.Controls;

namespace SmoothScroll.Avalonia.Tests;

[Collection(nameof(TestApplication))]
public sealed class ScrollOperationTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingInStartingInterruptsThatRequestBeforeApplyingItsValue(bool zoom)
    {
        using var host = new ScrollViewHost(new Size(320, 240), new Size(900, 800), view => view.IsZoomEnabled = true);
        var view = host.View;
        var completed = new List<(int Id, ScrollingOperationResult Result)>();
        view.ScrollStarting += (_, _) => host.Window.Close();
        view.ZoomStarting += (_, _) => host.Window.Close();
        view.ScrollCompleted += (_, e) => completed.Add((e.CorrelationId, e.Result));
        view.ZoomCompleted += (_, e) => completed.Add((e.CorrelationId, e.Result));

        var id = zoom ? view.ZoomTo(2, false) : view.ScrollTo(new Vector(150, 80), false);
        Dispatcher.UIThread.RunJobs();
        Assert.True(id > 0);
        Assert.Equal([(id, ScrollingOperationResult.Interrupted)], completed);
        Assert.Equal(default, view.Offset);
        Assert.Equal(1, view.ZoomFactor);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TeardownCannotStrandARequestFromAnInterruptionHandler(bool zoom)
    {
        using var host = new ScrollViewHost(new Size(320, 240), new Size(900, 800), view => view.IsZoomEnabled = true);
        var view = host.View;
        var starts = new List<int>();
        var completions = new List<int>();
        var attempted = false;
        var nested = 0;
        view.ScrollStarting += (_, e) => starts.Add(e.CorrelationId);
        view.ZoomStarting += (_, e) => starts.Add(e.CorrelationId);
        view.ZoomCompleted += (_, e) => completions.Add(e.CorrelationId);
        view.ScrollCompleted += (_, e) =>
        {
            completions.Add(e.CorrelationId);
            if (attempted) return;
            attempted = true;
            nested = zoom ? view.ZoomTo(2, false) : view.ScrollTo(new Vector(100, 80), false);
        };

        var id = view.ScrollTo(new Vector(120, 90), true);
        host.Window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.True(attempted);
        Assert.Equal(ScrollView.NoCorrelationId, nested);
        Assert.Equal([id], starts);
        Assert.Equal(starts, completions);
        Assert.Equal(default, view.Offset);
        Assert.Equal(1, view.ZoomFactor);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReplacementCannotStartAfterItsInterruptionHandlerClosedTheWindow(bool zoom)
    {
        using var host = new ScrollViewHost(new Size(320, 240), new Size(900, 800), view => view.IsZoomEnabled = true);
        var view = host.View;
        var results = new List<(int Id, ScrollingOperationResult Result)>();
        var first = view.ScrollTo(new Vector(150, 80));
        view.ScrollCompleted += (_, e) =>
        {
            results.Add((e.CorrelationId, e.Result));
            if (e.CorrelationId == first) host.Window.Close();
        };
        view.ZoomCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        var next = zoom ? view.ZoomTo(2, false) : view.ScrollTo(new Vector(100, 30), false);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ScrollView.NoCorrelationId, next);
        Assert.Equal([(first, ScrollingOperationResult.Interrupted)], results);
        Assert.Equal(default, view.Offset);
        Assert.Equal(1, view.ZoomFactor);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NavigationFromStartingWinsOnTheSharedTracker(bool zoomFirst)
    {
        using var host = new ScrollViewHost(new Size(320, 240), new Size(900, 800), view => view.IsZoomEnabled = true);
        var view = host.View;
        var nested = 0;
        var results = new List<(int Id, ScrollingOperationResult Result)>();
        view.ScrollCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        view.ZoomCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        if (zoomFirst)
            view.ZoomStarting += (_, _) => nested = view.ScrollTo(new Vector(100, 30), false);
        else
            view.ScrollStarting += (_, _) => nested = view.ZoomTo(2, false);

        var first = zoomFirst ? view.ZoomTo(3, false) : view.ScrollTo(new Vector(150, 80), false);
        host.Render();
        Assert.True(first > 0 && nested > first);
        Assert.Equal([(first, ScrollingOperationResult.Interrupted), (nested, ScrollingOperationResult.Completed)], results);
        if (zoomFirst) Assert.Equal(new Vector(100, 30), view.Offset);
        else Assert.Equal(2, view.ZoomFactor);
    }

    [AvaloniaFact]
    public void InterruptingBothAxesReleasesBothBeforeNotifyingEither()
    {
        var view = new ScrollView();
        var scrollId = view.BeginScrollOperation(default, new Vector(10, 10), false, ScrollChangeSource.User);
        var zoomId = view.BeginZoomOperation(1, 2, null, false, ScrollChangeSource.User);
        var next = ScrollView.NoCorrelationId;
        var completed = new List<int>();
        view.ScrollCompleted += (_, e) =>
        {
            completed.Add(e.CorrelationId);
            Assert.False(view.IsZoomOperationActive(zoomId));
            next = view.BeginZoomOperation(1, 3, null, false, ScrollChangeSource.Programmatic);
        };
        view.ZoomCompleted += (_, e) => completed.Add(e.CorrelationId);
        view.InterruptOperations();

        Assert.Equal([scrollId, zoomId], completed);
        Assert.True(view.IsZoomOperationActive(next));
        view.CompleteZoomOperation(next, ScrollingOperationResult.Completed);
        Assert.Equal([scrollId, zoomId, next], completed);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NavigationDuringIdleDeliveryKeepsItsOwnResultAndSource(bool zoom, bool fromState)
    {
        using var host = new ScrollViewHost(new Size(320, 240), new Size(900, 800), view =>
        {
            view.IsZoomEnabled = true;
            view.IsScrollInertiaEnabled = false;
            view.GestureBindings[new ScrollGesture(ScrollInputGesture.MouseLeftDrag)] = ScrollGestureAction.Pan;
        });
        var view = host.View;
        var results = new List<(int Id, ScrollingOperationResult Result)>();
        var changes = new List<ScrollChangeSource>();
        var nextId = ScrollView.NoCorrelationId;
        var started = false;
        void Navigate()
        {
            if (started) return;
            started = true;
            nextId = zoom ? view.ZoomTo(1.5, false) : view.ScrollTo(new Vector(170, 90), false);
        }

        view.ScrollCompleted += (_, e) =>
        {
            results.Add((e.CorrelationId, e.Result));
            if (!fromState) Navigate();
        };
        view.ZoomCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        view.StateChanged += (_, _) =>
        {
            if (fromState && view.State == ScrollingInteractionState.Idle) Navigate();
        };
        view.ZoomChanged += (_, e) => { if (zoom && started) changes.Add(e.ChangeSource); };
        view.ScrollChanged += (_, e) => { if (!zoom && started) changes.Add(e.ChangeSource); };

        host.Window.MouseDown(new Point(200, 150), MouseButton.Left);
        host.Window.MouseMove(new Point(160, 120), RawInputModifiers.LeftMouseButton);
        host.Window.MouseMove(new Point(120, 100), RawInputModifiers.LeftMouseButton);
        host.Render();
        Assert.Equal(ScrollingInteractionState.Interaction, view.State);
        host.Window.MouseUp(new Point(120, 100), MouseButton.Left);
        host.Render();

        Assert.True(nextId > 0);
        Assert.Equal(2, results.Count);
        Assert.NotEqual(nextId, results[0].Id);
        Assert.Equal(ScrollingOperationResult.Completed, results[0].Result);
        Assert.Equal((nextId, ScrollingOperationResult.Completed), results[1]);
        Assert.Equal([ScrollChangeSource.Programmatic], changes);
        if (zoom) Assert.Equal(1.5, view.ZoomFactor);
        else Assert.Equal(new Vector(170, 90), view.Offset);
    }

    [AvaloniaFact]
    public void BeforeCompositionScrollAndZoomCanCompleteIndependently()
    {
        var view = new ScrollView { IsZoomEnabled = true };
        var presenter = new ScrollPresenter { Content = new Border { Width = 500, Height = 500 } };
        presenter.AttachToScrollView(view);
        presenter.UpdateChild();
        presenter.Measure(new Size(100, 100));
        presenter.Arrange(new Rect(0, 0, 100, 100));
        var results = new List<(int Id, ScrollingOperationResult Result)>();
        view.ScrollCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        view.ZoomCompleted += (_, e) => results.Add((e.CorrelationId, e.Result));
        var scroll = presenter.ScrollTo(new Vector(80, 40));
        var zoom = presenter.ZoomTo(2, false);
        Assert.True(scroll > 0 && zoom > scroll);
        Assert.Empty(results);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([(scroll, ScrollingOperationResult.Completed), (zoom, ScrollingOperationResult.Completed)], results);
        presenter.DetachFromScrollView(view);
    }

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
