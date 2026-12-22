using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace ComposeAnimation.Test;

public class ConstraintBoxTest
{
    private static ConstraintBox Box(params Control[] children)
    {
        var box = new ConstraintBox
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false
        };
        foreach (var child in children) box.Children.Add(child);
        return box;
    }

    private sealed class ConstrainedProbe : Control, IConstrainedLayout
    {
        internal LayoutConstraints LastConstraints { get; private set; }

        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            LastConstraints = constraints;
            return constraints.MinSize;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            LastConstraints = LayoutConstraints.AtMost(availableSize);
            return default;
        }

        protected override Size MeasureCore(Size availableSize)
            => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
                ? desired : base.MeasureCore(availableSize);

        protected override void ArrangeCore(Rect finalRect)
        {
            if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
            {
                Bounds = bounds;
            }
            else
            {
                base.ArrangeCore(finalRect);
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ConstrainedMeasure.Forget(this);
            base.OnDetachedFromVisualTree(e);
        }
    }

    private static Border Leaf(
        double width,
        double height,
        HorizontalAlignment horizontal = HorizontalAlignment.Left,
        VerticalAlignment vertical = VerticalAlignment.Top
    ) => new()
    {
        Width = width, Height = height, HorizontalAlignment = horizontal, VerticalAlignment = vertical,
        UseLayoutRounding = false
    };

    private sealed class Fixture : IDisposable
    {
        public ManualFrameSource Frames { get; } = new();
        public Window Window { get; }

        public Fixture(Control child)
        {
            Window = new AnimationTestWindow(Frames) { Width = 500, Height = 400, Content = child };
            Window.Show();
            Layout();
        }

        public Point Position(Control node) => node.TranslatePoint(default, (Visual)Window.Content!)!.Value;

        public void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Dispose()
        {
            Window.Close();
            Dispatcher.UIThread.RunJobs();
            Frames.Dispose();
        }
    }

    [Fact]
    public Task NativeMeasure_PropagatesMinimumAndClearsItWhenOnlyPropagationChanges() => OnUi(() =>
    {
        var child = new ConstraintBox { Height = 18 };
        var box = new ConstraintBox
        {
            MinHeight = 64,
            PropagateMinConstraints = true,
            Children = { child }
        };
        var available = new Size(200, 120);
        box.Measure(available);
        Assert.Equal(64, child.DesiredSize.Height);
        Assert.Equal(64, box.DesiredSize.Height);

        box.PropagateMinConstraints = false;
        box.Measure(available);
        Assert.Equal(18, child.DesiredSize.Height);
        Assert.Equal(64, box.DesiredSize.Height);
        Assert.Equal(18, child.Height);
    });

    [Fact]
    public Task SharedSlot_UsesMaxDesiredSizeAndSameConstraints() => OnUi(() =>
    {
        var wide = Leaf(80, 20);
        var tall = Leaf(30, 60);
        var corner = Leaf(24, 16, HorizontalAlignment.Right, VerticalAlignment.Bottom);
        var probe = new ConstrainedProbe();
        var inner = Box(probe);
        inner.MinWidth = 40;
        inner.PropagateMinConstraints = true;
        var box = Box(wide, tall, corner, inner);
        using var f = new Fixture(box);
        Assert.Equal(new Size(80, 60), box.DesiredSize);
        Assert.Equal(new Size(80, 60), box.Bounds.Size);
        Assert.Equal(new LayoutConstraints(40, 500, 0, 400), probe.LastConstraints);
        Assert.Equal(new Point(0, 0), f.Position(wide));
        Assert.Equal(new Point(0, 0), f.Position(tall));
        Assert.Equal(new Point(56, 44), f.Position(corner));
    });

    [Fact]
    public Task VisibilityAndChildrenChanges_UpdateMeasuredSlot() => OnUi(() =>
    {
        var back = Leaf(80, 80);
        var front = Leaf(40, 40, HorizontalAlignment.Right, VerticalAlignment.Bottom);
        var box = Box(back, front);
        using var f = new Fixture(box);
        Assert.Equal(new Size(80, 80), box.Bounds.Size);
        Assert.Equal(new Point(40, 40), f.Position(front));

        back.IsVisible = false;
        f.Layout();
        Assert.Equal(new Size(40, 40), box.Bounds.Size);
        Assert.Equal(new Point(0, 0), f.Position(front));

        back.IsVisible = true;
        f.Layout();
        Assert.Equal(new Size(80, 80), box.Bounds.Size);
        Assert.Equal(new Point(40, 40), f.Position(front));

        box.Children.Remove(back);
        f.Layout();
        Assert.Equal(new Size(40, 40), box.Bounds.Size);
    });

    [Fact]
    public Task MarginAlignmentAndRounding_ArrangeInsideSharedSlot() => OnUi(() =>
    {
        var child = new Border
        {
            Width = 30.2, Height = 20.2, Margin = new Thickness(8),
            UseLayoutRounding = true, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom
        };
        var box = new ConstraintBox { Width = 100, Height = 80, UseLayoutRounding = false, Children = { child } };
        using var f = new Fixture(box);
        var pos = f.Position(child);
        Assert.Equal(100 - 8 - child.Bounds.Width, pos.X, 4);
        Assert.Equal(80 - 8 - child.Bounds.Height, pos.Y, 4);
    });
}
