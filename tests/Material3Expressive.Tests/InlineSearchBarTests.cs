using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Xunit;

namespace Material3Expressive.Tests;

public class InlineSearchBarTests
{
    [AvaloniaFact]
    public void ExpandsInsideItsParentAndPreservesInputAndInheritedInsets()
    {
        using var clock = new MotionTestClockScope();
        var input = new Border { MinWidth = 138, Height = 41 };
        var results = new Border { Height = 250 };
        var bar = new InlineSearchBar { InputField = input, Content = results, WindowInsets = new(12, 23, 8, 18) };
        var grid = new Grid { Width = 400, Height = 260, Children = { bar } };
        MaterialWindowInsets.SetConsumePadding(grid, new Thickness(3, 11, 9, 20));
        var window = DialogTests.Show(grid);
        try
        {
            var surface = bar.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new Size(138, 61), bar.Bounds.Size);
            Assert.Equal(new Rect(0, 20, 138, 41), surface.Bounds);
            Assert.Equal(new Thickness(12, 23, 9, 20), input.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            bar.IsExpanded = true;
            Advance(clock, window, 60);
            Assert.Equal(1f, bar.ExpansionProgress);
            Assert.Equal(new Size(400, 260), bar.Bounds.Size);
            Assert.Equal(new Rect(0, 0, 400, 260), surface.Bounds);
            Assert.Equal(default, surface.CornerRadius);
            Assert.Equal(20, input.TranslatePoint(default, bar)!.Value.Y);
            var resultSlot = bar.GetVisualDescendants().OfType<ContentPresenter>().Single(child => child.Child == results);
            Assert.Equal(70, resultSlot.TranslatePoint(default, bar)!.Value.Y);
            Assert.Equal(190, resultSlot.Bounds.Height);
            Assert.Same(bar, input.Parent);
            var requests = 0;
            bar.CollapseRequested += (_, _) => requests++;
            input.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Assert.Equal(1, requests);
            Assert.True(bar.IsExpanded);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReversalUsesUndelayedExitAndResultTemplateExistsOnlyWhileProgressIsPositive()
    {
        using var clock = new MotionTestClockScope();
        var count = 0;
        var shape = new CutCornerShape(6);
        var bar = new InlineSearchBar
        {
            InputField = new Border { MinWidth = 120, Height = 40 }, Shape = shape, Content = "item",
            ContentTemplate = new FuncDataTemplate<string>((_, _) => { count++; return new Border { Height = 40 }; })
        };
        var parent = new Grid { Children = { bar } };
        var window = DialogTests.Show(parent);
        try
        {
            var surface = bar.GetVisualDescendants().OfType<MaterialSurface>().Single();
            var content = bar.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.TemplatedControl>().Single(p => p.Name == "PART_ResultsHost");
            Assert.Empty(content.GetVisualChildren());
            Assert.Same(shape, surface.Shape);
            bar.IsExpanded = true;
            Advance(clock, window, 5);
            Assert.Equal(0, bar.ExpansionProgress);
            Assert.Equal(0, count);
            Advance(clock, window, 10);
            var partial = bar.ExpansionProgress;
            Assert.InRange(partial, .01f, .99f);
            Assert.Equal(1, count);
            Assert.NotEmpty(content.GetVisualChildren());
            bar.IsExpanded = false;
            Advance(clock, window, 4);
            Assert.True(bar.ExpansionProgress < partial);
            Assert.Same(shape, surface.Shape);
            Advance(clock, window, 30);
            Assert.Empty(content.GetVisualChildren());
            Assert.Equal(0, bar.ExpansionProgress);
            bar.IsExpanded = true;
            Advance(clock, window, 60);
            Assert.Null(surface.Shape);
            Assert.Equal(2, count);
            bar.IsExpanded = false;
            Advance(clock, window, 4);
            Assert.Equal(1, bar.ExpansionProgress);
            window.Content = null;
            Advance(clock, window, 1);
            window.Content = parent;
            window.UpdateLayout();
            Assert.Equal(0, bar.ExpansionProgress);
            Assert.Equal(2, count);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void RetainsNativeSelectionAndFocusWhileTheInputSlotChangesWidth()
    {
        using var clock = new MotionTestClockScope();
        var input = new SearchBarInputField { Text = "Kyoto" };
        var bar = new InlineSearchBar { InputField = input, WindowInsets = new(0, 12, 0, 0) };
        var parent = new Grid { Width = 480, Height = 230, Children = { bar } };
        var window = DialogTests.Show(parent);
        try
        {
            Assert.True(input.Focus());
            input.SelectionStart = 1;
            input.SelectionEnd = 4;
            bar.IsExpanded = true;
            Advance(clock, window, 55);
            Assert.True(input.IsFocused);
            Assert.Equal("yot", input.SelectedText);
            Assert.Equal(480, bar.Bounds.Width);
            MaterialWindowInsets.SetConsumePadding(parent, new Thickness(0, 10, 0, 0));
            window.UpdateLayout();
            Assert.Equal(10, input.TranslatePoint(default, bar)!.Value.Y);
            bar.IsExpanded = false;
            Advance(clock, window, 40);
            Assert.True(input.IsFocused);
            Assert.Equal("Kyoto", input.Text);
            Assert.Equal("yot", input.SelectedText);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BackGestureMovesTheSlotsAndLetsTheApplicationAcceptOrKeepExpansion()
    {
        using var clock = new MotionTestClockScope();
        var input = new Border { MinWidth = 110, Height = 40 };
        var bar = new InlineSearchBar { InputField = input, IsExpanded = true };
        Assert.False(bar.TryUpdateBackProgress(.5f, true, 20));
        var window = DialogTests.Show(new Grid { Width = 500, Height = 420, Children = { bar } });
        try
        {
            var requests = 0;
            bar.CollapseRequested += (_, _) => requests++;
            Assert.True(bar.TryUpdateBackProgress(0, true, 20));
            Assert.True(bar.TryUpdateBackProgress(.75f, true, 330));
            window.UpdateLayout();
            Assert.InRange(bar.Bounds.Width, 450, 470);
            var left = input.TranslatePoint(default, bar)!.Value;
            Assert.True(left.X > 0 && left.Y > 8);
            Assert.True(bar.TryUpdateBackProgress(.75f, false, -290));
            window.UpdateLayout();
            var right = input.TranslatePoint(default, bar)!.Value;
            Assert.Equal(-left.X, right.X);
            Assert.True(right.Y < 8);
            var cancel = bar.CancelBackProgressAsync();
            Advance(clock, window, 30);
            Assert.True(cancel.IsCompletedSuccessfully);
            Assert.Equal(1f, bar.ExpansionProgress);
            Assert.Equal(new Point(0, 8), input.TranslatePoint(default, bar));
            Assert.Equal(0, requests);
            bar.TryUpdateBackProgress(.4f, true, 120);
            bar.CompleteBackProgress();
            bar.CompleteBackProgress();
            Assert.Equal(1, requests);
            Assert.True(bar.IsExpanded);
            Assert.InRange(bar.ExpansionProgress, .01f, .99f);
            bar.CollapseRequested += (_, _) => bar.IsExpanded = false;
            bar.TryUpdateBackProgress(.7f, true, 100);
            bar.CompleteBackProgress();
            Advance(clock, window, 30);
            Assert.Equal(0f, bar.ExpansionProgress);
            Assert.False(bar.TryUpdateBackProgress(0, true, 0));
            Assert.Equal(new Size(110, 48), bar.Bounds.Size);
        }
        finally { window.Close(); }
    }

    private static void Advance(MotionTestClockScope clock, Window window, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
