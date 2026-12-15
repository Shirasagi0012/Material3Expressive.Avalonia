using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Xunit;

namespace Reply.Tests;

public class PaneTests
{
    [AvaloniaFact]
    public void SeparatingFoldsAndWidthChangesRetainTheCurrentMailAndRespectWindowEdges()
    {
        var window = new MainWindow { Width = 760, Height = 720 };
        try
        {
            AnimationScope.SetDurationScale(window, 0);
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var list = window.FindControl<AnimatedPane>("ListPane")!;
            var detail = window.FindControl<AnimatedPane>("DetailPane")!;
            Rect Bounds(Control control)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(control.IsEffectivelyVisible);
                return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);
            }
            var mail = model.Emails[4];
            var ruler = Assert.Single(ThreePaneScaffold.GetPaneMarginRulers(list));
            Assert.Same(ruler, Assert.Single(ThreePaneScaffold.GetPaneMarginRulers(detail)));
            Assert.True(ruler.UsePlatformInsets && ruler.UseSoftwareKeyboardInset);
            ruler.SetInsets(window, new Thickness(0, 22, 0, 19));
            Assert.Equal(22, Bounds(list).Top);
            Assert.Equal(701, Bounds(list).Bottom);
            Assert.False(detail.IsEffectivelyVisible);
            model.Open(mail);
            Assert.Equal(22, Bounds(detail).Top);
            Assert.False(list.IsEffectivelyVisible);
            window.Posture = new WindowPosture(hinges: [new(new Rect(365, 0, 30, 720), false, true, false, true)]);
            Assert.Equal(365, Bounds(list).Right);
            Assert.Equal(395, Bounds(detail).Left);
            window.Posture = new WindowPosture(isTabletop: true,
                hinges: [new(new Rect(0, 346, 760, 28), true, false, true, true)]);
            Assert.Equal(346, Bounds(list).Bottom);
            Assert.Equal(374, Bounds(detail).Top);
            window.Posture = new WindowPosture(hinges: [new(new Rect(365, 0, 1, 720), true, true, false, false)]);
            Assert.Equal(760, Bounds(detail).Right);
            window.Posture = WindowPosture.Flat;
            Assert.Equal(701, Bounds(detail).Bottom);
            Assert.False(list.IsEffectivelyVisible);
            window.Width = 840;
            var left = Bounds(list);
            var right = Bounds(detail);
            Assert.Equal(16, right.Left - left.Right);
            Assert.Equal(left.Width, right.Width);
            window.Width = 841;
            Assert.Equal(841, Bounds(detail).Right);
            Assert.Equal(Bounds(list).Width + 1, Bounds(detail).Width);
            Assert.Equal(16, Bounds(detail).Left - Bounds(list).Right);
            Assert.Equal(22, right.Top);
            Assert.Same(mail, model.OpenedEmail);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactNavigationKeepsBothPanesOnlyDuringTheTransition()
    {
        using var clock = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var window = new MainWindow { Width = 540, Height = 720 };
        var failures = new List<Exception>();
        var root = AnimationScope.Initialize(window, clock);
        root.AnimationFailed += (_, args) => failures.Add(args.Exception);
        try
        {
            window.Show();
            var model = Assert.IsType<ReplyViewModel>(window.DataContext);
            var layout = window.FindControl<ListDetailPaneScaffold>("MailPanes")!;
            var list = layout.ListPane!;
            var detail = layout.DetailPane!;
            void Advance(int frames)
            {
                for (var frame = 0; frame < frames; ++frame)
                {
                    clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
                Assert.Empty(failures);
            }
            Advance(3);
            Assert.True(list.IsEffectivelyVisible);
            Assert.False(detail.IsEffectivelyVisible);
            model.Open(model.Emails[2]);
            Advance(5);
            Assert.True(list.IsEffectivelyVisible);
            Assert.True(detail.IsEffectivelyVisible);
            Assert.InRange(layout.ScaffoldState!.MotionProgress, 0.001f, 0.999f);
            Advance(70);
            Assert.False(list.IsEffectivelyVisible);
            Assert.True(detail.IsEffectivelyVisible);
            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            window.KeyRelease(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            Advance(5);
            Assert.True(list.IsEffectivelyVisible);
            Assert.True(detail.IsEffectivelyVisible);
            Advance(70);
            Assert.True(list.IsEffectivelyVisible);
            Assert.False(detail.IsEffectivelyVisible);
            var box = window.FindControl<SearchBarInputField>("SearchBox")!;
            Assert.True(box.IsFocused);
            window.KeyTextInput("Frank");
            Assert.Equal("Frank", model.SearchText);
        }
        finally { window.Close(); }
    }
}
