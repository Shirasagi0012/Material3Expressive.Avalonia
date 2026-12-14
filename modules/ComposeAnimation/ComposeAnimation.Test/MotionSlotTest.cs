using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace ComposeAnimation.Test;

public class MotionSlotTest
{
    private static MotionSlot Slot(Control child) => new()
    {
        Child = child,
        Spec = MotionSlotFixture.Linear(),
        UseLayoutRounding = false
    };

    private static Grid Columns(Control child) => new()
    {
        ColumnDefinitions = new ColumnDefinitions("120,360"),
        Children = { child }
    };

    [Fact]
    public Task InheritedStateReservesTheDestinationAndReflowsTheLiveChildAtEachDisplayedSize() => OnUi(() =>
    {
        var second = new Border { Width = 100, Height = 20 };
        var content = new WrapPanel
        {
            Children = { new Border { Width = 100, Height = 20 }, second }
        };
        var slot = Slot(content);
        var parent = Columns(slot);
        MotionSlot.SetLayoutState(parent, "narrow");
        using var scene = new MotionSlotFixture(parent);
        var start = scene.Actual(content);
        Assert.Equal(new Rect(0, 0, 120, 160), start);
        Assert.Equal(20, second.Bounds.Top);
        scene.AssertIdle();

        Grid.SetColumn(slot, 1);
        MotionSlot.SetLayoutState(parent, "wide");
        scene.Layout();
        Assert.Equal(new Rect(120, 0, 360, 160), slot.Bounds);
        Assert.Equal(start, scene.Actual(content));
        Assert.Equal(20, second.Bounds.Top);

        scene.Step(16);
        scene.Step(100);
        Assert.Equal(new Rect(60, 0, 240, 160), scene.Actual(content));
        Assert.Equal(new Point(100, 0), second.Bounds.Position);
        scene.Step(100);
        Assert.Equal(slot.Bounds, scene.Actual(content));
        scene.AssertIdle();
    });

    [Fact]
    public Task OnlyChangesAccompanyingANewStateStartMotion() => OnUi(() =>
    {
        var body = new Border();
        var slot = Slot(body);
        var root = Columns(slot);
        using var scene = new MotionSlotFixture(root);
        Grid.SetColumn(slot, 1);
        scene.Layout();
        Assert.Equal(new Rect(120, 0, 360, 160), scene.Actual(body));

        slot.LayoutState = 1;
        scene.Layout();
        scene.AssertIdle();

        slot.LayoutState = 2;
        Grid.SetColumn(slot, 0);
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(new Rect(60, 0, 240, 160), scene.Actual(body));

        root.ColumnDefinitions[0].Width = new GridLength(100);
        scene.Layout();
        Assert.True(slot.Bounds.Width < 120);
        Assert.Equal(slot.Bounds, scene.Actual(body));
        scene.AssertIdle();
    });

    [Fact]
    public Task AnArrangeOnlyMoveInterruptsMotionEvenWithTheSameMeasureConstraint() => OnUi(() =>
    {
        var body = new Border();
        var slot = Slot(body);
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("160,160,160"),
            Children = { slot }
        };
        using var scene = new MotionSlotFixture(grid);
        Grid.SetColumn(slot, 1);
        slot.LayoutState = "move";
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(80, scene.Actual(body).X);

        Grid.SetColumn(slot, 2);
        scene.Layout();
        Assert.Equal(320, scene.Actual(body).X);
        scene.AssertIdle();
        scene.Step(100);
        Assert.Equal(320, scene.Actual(body).X);
    });

    [Fact]
    public Task OrdinaryScrollingDoesNotStartAnAnimation() => OnUi(() =>
    {
        var body = new Border { Height = 1000 };
        var slot = Slot(body);
        var scroll = new ScrollViewer { Content = slot };
        using var scene = new MotionSlotFixture(scroll);
        var initial = scene.Actual(body);
        scroll.Offset = new Vector(0, 93);
        scene.Layout();
        Assert.Equal(93, initial.Top - scene.Actual(body).Top);
        scene.AssertIdle();
    });

    [Fact]
    public Task ALocalStateCanOptOutOfTheParentsCurrentTransition() => OnUi(() =>
    {
        var a = Slot(new Border());
        var b = Slot(new Border());
        b.LayoutState = "local";
        var grid = Columns(a);
        grid.Children.Add(b);
        using var scene = new MotionSlotFixture(grid);

        MotionSlot.SetLayoutState(grid, true);
        Grid.SetColumn(a, 1);
        Grid.SetColumn(b, 1);
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(60, scene.Actual(a.Child!).X);
        Assert.Equal(120, scene.Actual(b.Child!).X);
        scene.Step(100);
        scene.AssertIdle();
    });

    [Fact]
    public Task AnUnrelatedStateChangeDoesNotDelayArrivalAtTheSameDestination() => OnUi(() =>
    {
        var body = new Border();
        var slot = Slot(body);
        var parent = Columns(slot);
        using var scene = new MotionSlotFixture(parent);
        Grid.SetColumn(slot, 1);
        MotionSlot.SetLayoutState(parent, "details");
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(60, scene.Actual(body).X);

        MotionSlot.SetLayoutState(parent, "editing");
        scene.Layout();
        scene.Step(100);
        Assert.Equal(slot.Bounds, scene.Actual(body));
        scene.AssertIdle();
    });

    private sealed class NaturalContent : Control
    {
        public double Length
        {
            get;
            set
            {
                field = value;
                InvalidateMeasure();
            }
        }

        protected override Size MeasureOverride(Size availableSize) =>
            new Size(Length, 32).Constrain(availableSize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task IntrinsicRequestIsHeldUntilAnExplicitRetargetOrCompletion(bool signal) => OnUi(() =>
    {
        var text = new NaturalContent { Length = 80, UseLayoutRounding = false };
        var body = new Border { Child = text, UseLayoutRounding = false };
        var slot = Slot(body);
        slot.HorizontalAlignment = HorizontalAlignment.Left;
        var sibling = new Border { Height = 20 };
        var parent = new StackPanel { Children = { slot, sibling } };
        using var scene = new MotionSlotFixture(parent);

        text.Length = 350;
        slot.LayoutState = "expanded";
        scene.Layout();
        Assert.Equal(350, slot.DesiredSize.Width);
        Assert.Equal(80, text.Bounds.Width);
        Assert.Equal(32, sibling.Bounds.Top);

        scene.Step(16);
        scene.Step(100);
        Assert.Equal(215, text.Bounds.Width);
        text.Length = 420;
        if (signal)
        {
            slot.LayoutState = "edited";
        }

        scene.Layout();
        Assert.Equal(215, text.Bounds.Width);
        Assert.Equal(signal ? 420 : 350, slot.DesiredSize.Width);
        scene.Step(50);
        Assert.Equal(signal ? 420 : 350, slot.DesiredSize.Width);
        Assert.InRange(text.Bounds.Width, 216, 349);
        scene.Step(250);
        Assert.Equal(420, text.Bounds.Width);
        Assert.Equal(420, slot.DesiredSize.Width);
        scene.AssertIdle();
    });

    [Fact]
    public Task ALogicalParentRefreshDoesNotLeaveTheLiveChildAtAnIntermediateSize() => OnUi(() =>
    {
        var child = new Border();
        var slot = Slot(child);
        var parent = new MotionSlotFixture.LogicalHost
        {
            ColumnDefinitions = new ColumnDefinitions("120,360"),
            Children = { slot }
        };
        using var scene = new MotionSlotFixture(parent);
        Grid.SetColumn(slot, 1);
        slot.LayoutState = "expanded";
        scene.Layout();
        scene.Step(16);
        scene.Step(60);
        var previous = AnimationScope.Get(slot);
        var before = scene.Actual(child);
        Assert.InRange(before.Width, 121, 359);

        AnimationScope.Get(parent);
        parent.RemoveLogical(slot);
        parent.AddLogical(slot);
        scene.Step(16);
        Assert.Same(parent, slot.GetVisualParent());
        Assert.NotSame(previous, AnimationScope.Get(slot));
        Assert.InRange(scene.Actual(child).Width, before.Width, 240);

        scene.Step(300);
        Assert.Equal(new Rect(120, 0, 360, 160), scene.Actual(child));
        scene.AssertIdle();
    });

    [Fact]
    public Task PaddingAndMarginBelongToTheSlotAndTheChildCanMoveOutsideIt() => OnUi(() =>
    {
        var body = new Border();
        var slot = Slot(body);
        slot.Padding = new Thickness(6, 7, 4, 3);
        slot.Margin = new Thickness(3, 5, 7, 9);
        using var scene = new MotionSlotFixture(Columns(slot));
        Assert.Equal(new Rect(9, 12, 100, 136), scene.Actual(body));

        Grid.SetColumn(slot, 1);
        slot.LayoutState = 1;
        scene.Layout();
        Assert.False(slot.ClipToBounds);
        Assert.Equal(new Rect(9, 12, 100, 136), scene.Actual(body));
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(new Rect(69, 12, 220, 136), scene.Actual(body));
        scene.Step(100);
        Assert.Equal(new Rect(129, 12, 340, 136), scene.Actual(body));
        scene.AssertIdle();
    });

    [Theory]
    [InlineData("hide")]
    [InlineData("detach")]
    [InlineData("replace")]
    public Task EndingTheMountDiscardsThePreviousScreenPosition(string action) => OnUi(() =>
    {
        var slot = Slot(new Border());
        var parent = Columns(slot);
        using var scene = new MotionSlotFixture(parent);
        Grid.SetColumn(slot, 1);
        slot.LayoutState = 1;
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(60, scene.Actual(slot.Child!).X);

        switch (action)
        {
            case "hide":
                slot.IsVisible = false;
                scene.Layout();
                slot.IsVisible = true;
                break;
            case "detach":
                parent.Children.Remove(slot);
                parent.Children.Add(slot);
                break;
            case "replace":
                slot.Child = new Border();
                break;
        }
        scene.Layout();
        scene.AssertIdle();
        Assert.Equal(slot.Bounds, scene.Actual(slot.Child!));
        scene.Step(300);
        Assert.Equal(slot.Bounds, scene.Actual(slot.Child!));
    });

    private sealed class ReplacingContent : Control
    {
        public Action? Replace { get; set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (availableSize.Width == 120 && Replace is { } replace)
            {
                Replace = null;
                replace();
            }
            return availableSize;
        }
    }

    [Fact]
    public Task ReplacementInsideTheFirstLiveMeasureDoesNotArrangeTheRetiredChild() => OnUi(() =>
    {
        var body = new ReplacingContent();
        var replacement = new Border();
        var slot = Slot(body);
        using var scene = new MotionSlotFixture(Columns(slot));
        var first = body.Bounds;
        body.Replace = () => slot.Child = replacement;

        Grid.SetColumn(slot, 1);
        slot.LayoutState = true;
        scene.Layout();

        Assert.Null(body.GetVisualParent());
        Assert.Equal(first, body.Bounds);
        Assert.Equal(slot.Bounds, scene.Actual(replacement));
        scene.AssertIdle();
    });
}
