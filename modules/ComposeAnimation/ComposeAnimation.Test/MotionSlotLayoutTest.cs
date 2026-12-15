using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;

namespace ComposeAnimation.Test;

public sealed class MotionSlotLayoutTest
{
    private static Grid CreateTrack(Control slot) => new()
    {
        ColumnDefinitions = new ColumnDefinitions("120,360"),
        Children = { slot }
    };

    private static void Move(MotionSlot slot, int column)
    {
        Grid.SetColumn(slot, column);
        slot.LayoutState = column;
    }

    private sealed class LayoutProbe : Control
    {
        internal List<string> Calls { get; } = [];
        internal Exception? Failure { get; set; }
        internal bool FailArrange { get; set; }
        internal double? FailWidth { get; set; }

        protected override Size MeasureOverride(Size availableSize) => Check(availableSize, false);
        protected override Size ArrangeOverride(Size finalSize) => Check(finalSize, true);

        private Size Check(Size size, bool arrange)
        {
            Calls.Add(arrange ? nameof(ArrangeOverride) : nameof(MeasureOverride));
            if (Failure is { } error && arrange == FailArrange && (FailWidth == null || size.Width == FailWidth))
            {
                Failure = null;
                throw error;
            }
            return size;
        }
    }

    [Fact]
    public Task HiddenSlotSkipsChildLayoutAtMountAndAfterInterruptingMotion() => OnUi(() =>
    {
        var child = new LayoutProbe();
        var slot = new MotionSlot { Child = child, IsVisible = false, Spec = MotionSlotFixture.Linear() };
        using var scene = new MotionSlotFixture(CreateTrack(slot));
        Assert.Empty(child.Calls);

        slot.IsVisible = true;
        scene.Layout();
        Move(slot, 1);
        scene.Layout();
        scene.Step(16);
        scene.Step(50);
        Assert.Equal(180, child.Bounds.Width);

        child.Calls.Clear();
        slot.IsVisible = false;
        scene.Layout();
        Move(slot, 0);
        scene.Layout();
        Assert.Empty(child.Calls);
        scene.AssertIdle();

        slot.IsVisible = true;
        scene.Layout();
        Assert.Equal(new Rect(0, 0, 120, 160), scene.Actual(child));
        scene.AssertIdle();
    });

    [Theory]
    [InlineData(false, false, null)]
    [InlineData(false, true, null)]
    [InlineData(true, false, 120d)] // Measure the new destination.
    [InlineData(true, false, 180d)] // Restore the displayed constraint.
    [InlineData(true, true, null)]
    public Task ChildLayoutFailureStopsMotionAndNextLayoutRecovers(
        bool retarget, bool arrange, double? failWidth) => OnUi(() =>
    {
        var child = new LayoutProbe();
        var slot = new MotionSlot { Child = child, Spec = MotionSlotFixture.Linear() };
        using var scene = new MotionSlotFixture(CreateTrack(slot));
        Move(slot, 1);
        scene.Layout();
        scene.Step(16);
        scene.Step(50);
        Assert.Equal(new Rect(30, 0, 180, 160), scene.Actual(child));

        var failure = new InvalidOperationException("Injected child layout failure");
        child.FailArrange = arrange;
        child.FailWidth = failWidth;
        child.Failure = failure;
        var thrown = Assert.Throws<InvalidOperationException>(() =>
        {
            if (retarget)
            {
                Move(slot, 0);
                scene.Layout();
            }
            else
            {
                scene.Step(50);
            }
        });
        Assert.Same(failure, thrown);
        scene.AssertIdle();

        scene.Layout();
        var destination = retarget ? new Rect(0, 0, 120, 160) : new Rect(120, 0, 360, 160);
        Assert.Equal(destination, slot.Bounds);
        Assert.Equal(destination, scene.Actual(child));
        scene.AssertIdle();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MovingButtonUsesItsDisplayedBoundsAndHonorsTheParentsClip(bool clip) => OnUi(() =>
    {
        var button = new Button
        {
            Content = "Open",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        var clicks = 0;
        button.Click += (_, _) => clicks++;
        var slot = new MotionSlot { Child = button, ClipToBounds = clip, Spec = MotionSlotFixture.Linear() };
        using var scene = new MotionSlotFixture(CreateTrack(slot));
        var window = Assert.IsAssignableFrom<Window>(TopLevel.GetTopLevel(button));
        Move(slot, 1);
        scene.Layout();
        scene.Step(16);
        scene.Step(20);

        var moving = scene.Actual(button).Center;
        Assert.True(moving.X < slot.Bounds.Left);
        Click(moving);
        Assert.Equal(clip ? 0 : 1, clicks);

        scene.Step(180);
        Click(scene.Actual(button).Center);
        Assert.Equal(clip ? 1 : 2, clicks);
        scene.AssertIdle();

        void Click(Point location)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.MouseMove(location);
            window.MouseDown(location, MouseButton.Left);
            window.MouseUp(location, MouseButton.Left);
            scene.Layout();
        }
    });

    [Fact]
    public Task TwoAxisSizingLetsNativeContainerQueriesFollowOnlyTheDisplayedWidth() => OnUi(() =>
    {
        var grid = AvaloniaRuntimeXamlLoader.Parse<Grid>("""
            <Grid xmlns="https://github.com/avaloniaui"
                  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                  xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
                  ColumnDefinitions="120,360">
                <Grid.Styles>
                    <Style Selector="TextBlock#Badge">
                        <Setter Property="HorizontalAlignment" Value="Left"/>
                    </Style>
                    <ContainerQuery Name="CardWidth" Query="min-width:240">
                        <Style Selector="TextBlock#Badge">
                            <Setter Property="HorizontalAlignment" Value="Right"/>
                        </Style>
                    </ContainerQuery>
                </Grid.Styles>
                <ca:MotionSlot x:Name="Card" Container.Sizing="WidthAndHeight">
                    <Border x:Name="Body" Container.Name="CardWidth" Container.Sizing="Width">
                        <TextBlock x:Name="Badge" Text="Label"/>
                    </Border>
                </ca:MotionSlot>
            </Grid>
            """, typeof(MotionSlotLayoutTest).Assembly);
        var slot = grid.FindControl<MotionSlot>("Card")!;
        var body = grid.FindControl<Border>("Body")!;
        var badge = grid.FindControl<TextBlock>("Badge")!;
        slot.Spec = MotionSlotFixture.Linear();
        using var scene = new MotionSlotFixture(grid);
        var switches = new List<HorizontalAlignment>();
        badge.PropertyChanged += (_, change) =>
        {
            if (change.Property == Layoutable.HorizontalAlignmentProperty)
            {
                switches.Add(badge.HorizontalAlignment);
            }
        };

        Move(slot, 1);
        scene.Layout();
        Assert.Equal(360, slot.Bounds.Width);
        Assert.Equal(120, body.Bounds.Width);
        scene.Step(16);
        scene.Step(90);
        Assert.Equal(228, body.Bounds.Width);
        Assert.Equal(HorizontalAlignment.Left, badge.HorizontalAlignment);
        Assert.Empty(switches);

        scene.Step(10);
        Assert.Equal(240, body.Bounds.Width);
        Assert.Equal(HorizontalAlignment.Right, badge.HorizontalAlignment);
        scene.Step(100);
        Assert.Equal(360, body.Bounds.Width);
        Assert.Equal(HorizontalAlignment.Right, Assert.Single(switches));
        scene.AssertIdle();
    });
}
