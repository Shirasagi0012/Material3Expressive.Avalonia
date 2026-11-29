using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Xunit;

namespace Material3Expressive.Tests;

public class AppBarArrangementTests
{
    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void AbsoluteOrderSurvivesDirectionChangeAndClearRestoresTheme(bool rtl)
    {
        var bar = new FlexibleBottomAppBar { Width = 300, ContentPadding = default,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var first = new Border { Width = 40, Height = 24 };
        var second = new Border { Width = 60, Height = 32 };
        bar.Items.Add(first); bar.Items.Add(second);
        using var clock = new MotionTestClockScope(); var window = DialogTests.Show(bar);
        double X(Control c) => new Rect(c.Bounds.Size).TransformToAABB(c.TransformToVisual(window)!.Value).X
            - new Rect(bar.Bounds.Size).TransformToAABB(bar.TransformToVisual(window)!.Value).X;
        try
        {
            bar.HorizontalArrangement = MaterialHorizontalArrangement.Absolute.Left; window.UpdateLayout();
            Assert.Equal(0, X(first)); Assert.Equal(40, X(second));
            bar.FlowDirection = rtl ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; window.UpdateLayout();
            Assert.Equal(0, X(first)); Assert.Equal(40, X(second));
            bar.HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(-8, HorizontalAlignment.Center); window.UpdateLayout();
            Assert.Equal(32, Math.Abs(X(first) - X(second)) - (bar.FlowDirection == FlowDirection.RightToLeft ? 20 : 0));
            bar.ClearValue(BottomAppBar.HorizontalArrangementProperty); window.UpdateLayout();
            Assert.Equal(MaterialHorizontalArrangement.SpaceBetween, bar.HorizontalArrangement);
            Assert.Equal(bar.FlowDirection == FlowDirection.RightToLeft ? 260 : 0, X(first));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomArrangementReceivesMeasuredItemsAndUpdatesAfterCollectionChanges()
    {
        var arrangement = new ObservedArrangement();
        var bar = new FlexibleBottomAppBar { Width = 300, ContentPadding = default, HorizontalArrangement = arrangement };
        bar.Items.Add(new Border { Width = 40, Height = 24 });
        using var clock = new MotionTestClockScope(); var window = DialogTests.Show(bar);
        try
        {
            Assert.Equal(new[] { 40 }, arrangement.Sizes);
            bar.Items.Add(new Border { Width = 60, Height = 32 }); window.UpdateLayout();
            Assert.Equal(new[] { 40, 60 }, arrangement.Sizes);
            bar.FlowDirection = FlowDirection.RightToLeft; window.UpdateLayout();
            Assert.Equal(FlowDirection.RightToLeft, arrangement.Direction);
            bar.Items.Clear(); window.UpdateLayout(); Assert.Empty(arrangement.Sizes);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RuntimeArrangementKeepsButtonActivationAndBoundContent()
    {
        var button = new Button { Content = "Action" };
        var bar = new FlexibleBottomAppBar { Width = 300, Items = { button } };
        using var clock = new MotionTestClockScope(); var window = DialogTests.Show(bar);
        try
        {
            var clicks = 0; button.Click += (_, _) => clicks++;
            bar.HorizontalArrangement = MaterialHorizontalArrangement.Absolute.Right; window.UpdateLayout();
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks); Assert.Equal("Action", button.Content);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeightedBoxesReserveFixedActionsAndKeepContentAtStart(bool templated)
    {
        var first = new AppBarActionBox { Weight = 1, Child = new Border { Width = 7, Height = 9 },
            VerticalAlignment = VerticalAlignment.Top };
        var second = new AppBarActionBox { Weight = 2, Child = new Border { Width = 13, Height = 12 },
            VerticalAlignment = VerticalAlignment.Bottom };
        var fixedItem = new Border { Width = 20, Height = 30 };
        var bar = new FlexibleBottomAppBar { Width = 101, ContentPadding = default,
            HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(3) };
        if (templated)
        {
            bar.ItemsSource = new[] { "first", "fixed", "second" };
            bar.ItemTemplate = new FuncDataTemplate<string>((id, _) => id switch
            {
                "first" => first, "second" => second, _ => fixedItem
            });
        }
        else
        {
            bar.Items.Add(first);
            bar.Items.Add(fixedItem);
            bar.Items.Add(second);
        }
        using var clock = new MotionTestClockScope();
        var window = DialogTests.Show(bar);
        try
        {
            Assert.Equal(25, first.Bounds.Width);
            Assert.Equal(50, second.Bounds.Width);
            Assert.Equal(7, first.Child!.Bounds.Width);
            Assert.Equal(0, first.TranslatePoint(default, bar)!.Value.Y);
            Assert.Equal(bar.Bounds.Height - 12, second.TranslatePoint(default, bar)!.Value.Y);

            first.Fill = false;
            window.UpdateLayout();
            Assert.Equal(7, first.Bounds.Width);
            Assert.Equal(10, fixedItem.TranslatePoint(default, bar)!.Value.X);
            Assert.Equal(50, second.Bounds.Width);

            first.Weight = double.NaN;
            window.UpdateLayout();
            Assert.Equal(68, second.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ActionAlignmentLinesUseTheAllocatedSizeAndMeasuredTextBaseline()
    {
        var text = new TextBlock { Text = "Departures", FontSize = 22 };
        var label = new AppBarActionBox { Child = text, Padding = new Thickness(1, 3), AlignByBaseline = true };
        var icon = new AppBarActionBox { Weight = 1, Child = new Border { Width = 14, Height = 18 },
            AlignBy = size => size.Width > 40 ? 7 : 2 };
        var unspecified = new AppBarActionBox { AlignByBaseline = true, Child = new Border { Width = 9, Height = 9 } };
        var bar = new FlexibleBottomAppBar { Width = 220, ContentPadding = default, Items = { label, icon, unspecified } };
        using var clock = new MotionTestClockScope();
        var window = DialogTests.Show(bar);
        try
        {
            double Y(Control control) => control.TranslatePoint(default, bar)!.Value.Y;
            var first = Material3Expressive.Foundation.Typography.MaterialTextBaseline.Read(text, 1).First;
            Assert.Equal(Y(text) + first, Y(icon) + 7);
            Assert.Equal(0, Y(unspecified));
            Material3Expressive.Foundation.Typography.MaterialTextBaseline.SetFirst(text, 34);
            window.UpdateLayout();
            Assert.Equal(Y(text) + 34, Y(icon) + 7);
            icon.AlignBy = _ => null;
            window.UpdateLayout();
            Assert.Equal(0, Y(icon));
            icon.AlignBy = null;
            icon.AlignmentLine = -6;
            window.UpdateLayout();
            Assert.Equal(Y(text) + 34, Y(icon) - 6);
        }
        finally { window.Close(); }
    }

    private sealed record ObservedArrangement : MaterialHorizontalArrangement
    {
        public int[] Sizes { get; private set; } = [];
        public FlowDirection Direction { get; private set; }
        public override void Arrange(double density, int totalSize, ReadOnlySpan<int> sizes, FlowDirection direction, Span<int> positions)
        {
            Sizes = sizes.ToArray(); Direction = direction;
            Center.Arrange(density, totalSize, sizes, direction, positions);
        }
    }
}
