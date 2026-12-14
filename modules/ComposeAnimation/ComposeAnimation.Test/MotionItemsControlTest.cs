using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace ComposeAnimation.Test;

public class MotionItemsControlTest
{
    private static MotionItemsControl Items(ObservableCollection<string> data) => new()
    {
        ItemsSource = data,
        ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel()),
        ItemContainerTheme = new ControlTheme(typeof(MotionSlot))
        {
            Setters = { new Setter(MotionSlot.SpecProperty, MotionSlotFixture.Linear()) }
        },
        ItemTemplate = new FuncDataTemplate<string>((value, _) =>
            new TextBlock { Text = value, Width = 80, Height = 30 })
    };

    private static TextBlock Label(MotionItemsControl items, string name) =>
        items.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == name);

    [Fact]
    public Task ReorderMovesSurvivingItemsAndPlacesNewContainersAtTheirDestination() => OnUi(() =>
    {
        var data = new ObservableCollection<string>(["A", "B", "C"]);
        var items = Items(data);
        using var scene = new MotionSlotFixture(items);
        scene.AssertIdle();
        var b = Label(items, "B");
        var c = Label(items, "C");
        var originalA = items.ContainerFromIndex(0);
        Assert.Equal(80, scene.Actual(b).Left);

        data.Move(0, 2);
        scene.Layout();
        Assert.Same(b, Label(items, "B"));
        Assert.Equal(80, scene.Actual(b).Left);
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(40, scene.Actual(b).Left);
        Assert.Equal(120, scene.Actual(c).Left);
        var a = Label(items, "A");
        var retained = ReferenceEquals(originalA, items.ContainerFromIndex(2));
        Assert.Equal(retained ? 80 : 160, scene.Actual(a).Left);

        scene.Step(100);
        Assert.Equal(0, scene.Actual(b).Left);
        Assert.Equal(80, scene.Actual(c).Left);
        Assert.Equal(160, scene.Actual(a).Left);
        scene.AssertIdle();
    });

    [Fact]
    public Task InsertAndRemoveMoveNeighborsAndClearingRetiresActiveContainers() => OnUi(() =>
    {
        var data = new ObservableCollection<string>(["A", "B", "C"]);
        var items = Items(data);
        using var scene = new MotionSlotFixture(items);
        var b = Label(items, "B");
        data.RemoveAt(0);
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(40, scene.Actual(b).Left);
        scene.Step(100);
        Assert.Equal(0, scene.Actual(b).Left);

        data.Insert(0, "New");
        scene.Layout();
        Assert.Equal(0, scene.Actual(Label(items, "New")).Left);
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(40, scene.Actual(b).Left);
        data.Clear();
        scene.Layout();
        scene.AssertIdle();
        Assert.Empty(items.GetVisualDescendants().OfType<TextBlock>());

        data.Add("After");
        scene.Layout();
        Assert.Equal(0, scene.Actual(Label(items, "After")).Left);
        scene.AssertIdle();
    });

    [Fact]
    public Task ControlItemsOwnTheirContainerAndTheirLayoutState() => OnUi(() =>
    {
        var ordinary = new Border { Width = 80, Height = 30 };
        var custom = new MotionSlot { Child = new Border { Width = 80, Height = 30 }, LayoutState = "application" };
        var items = new MotionItemsControl
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel()),
            Items = { ordinary, custom }
        };
        using var scene = new MotionSlotFixture(items);
        Assert.Same(ordinary, items.ContainerFromIndex(0));
        Assert.Same(custom, items.ContainerFromIndex(1));
        Assert.Equal(80, scene.Actual(custom.Child!).Left);

        items.Items.RemoveAt(0);
        scene.Layout();
        Assert.Same(custom, items.ContainerFromIndex(0));
        Assert.Equal("application", custom.LayoutState);
        Assert.Equal(0, scene.Actual(custom.Child!).Left);
        scene.AssertIdle();
    });
}
