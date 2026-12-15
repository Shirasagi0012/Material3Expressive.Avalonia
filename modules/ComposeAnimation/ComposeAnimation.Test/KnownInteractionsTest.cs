using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

/// <summary>O6. Property ownership is local to each host and follows its current native transitions.</summary>
public sealed class KnownInteractionsTest
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(16);
    private static DoubleTransition Native(AvaloniaProperty property) => new()
    {
        Property = property, Duration = TimeSpan.FromHours(1)
    };

    private static AnimatedDouble Compose(AvaloniaProperty property) => new()
    {
        Property = property, Spec = new TweenSpec<double>(10 * Step, easing: new LinearEasing())
    };

    private static AnimationTestWindow Show(Control border, ManualFrameSource frames)
    {
        var window = new AnimationTestWindow(frames) { Width = 200, Height = 200, Content = border };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Fact]
    public Task SharedDeclarationRunsOnTheHostWithoutANativeTransitionOnly() => OnUi(() =>
    {
        using var frames = new ManualFrameSource();
        var transition = Native(Visual.OpacityProperty);
        var native = new Border { Transitions = [transition] };
        var plain = new Border();
        AnimatedPropertyCollection shared = [Compose(Visual.OpacityProperty)];
        Animated.SetProperties(plain, shared);
        Animated.SetProperties(native, shared);
        var window = Show(new Grid { Children = { plain, native } }, frames);
        try
        {
            native.Opacity = plain.Opacity = 0;
            Dispatcher.UIThread.RunJobs();
            var previous = 1d;
            for (var i = 0; i < 12; i++)
            {
                frames.AdvanceBy(Step);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(Math.Max(0, 1 - i * .1), plain.Opacity, 6);
                // A one-hour native fade cannot reach zero and jump back in ten manual frames.
                Assert.InRange(native.Opacity, .99, previous);
                previous = native.Opacity;
            }
            Assert.Equal(0, native.GetBaseValue(Visual.OpacityProperty).Value);
            Assert.Same(transition, Assert.Single(native.Transitions!));
            Assert.Equal(0, frames.PendingFrameCount);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task NativeTransitionOwnsOnlyItsOwnPropertyUntilRemoved() => OnUi(() =>
    {
        using var frames = new ManualFrameSource();
        var border = new Border { Width = 40, Transitions = [Native(Visual.OpacityProperty)] };
        Animated.SetProperties(border, [Compose(Visual.OpacityProperty), Compose(Border.WidthProperty)]);
        var window = Show(border, frames);
        try
        {
            border.Opacity = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, frames.PendingFrameCount);
            border.Width = 140;
            for (var i = 0; i < 11; i++)
            {
                frames.AdvanceBy(Step);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(40 + i * 10, border.Width, 5);
                Assert.InRange(border.Opacity, .99, 1);
            }
            Assert.Equal(0, border.GetBaseValue(Visual.OpacityProperty).Value);
            border.Transitions!.Clear();
            Assert.Equal(0, border.Opacity);
            border.Opacity = 1;
            for (var i = 0; i < 11; i++)
            {
                frames.AdvanceBy(Step);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(i / 10d, border.Opacity, 6);
            }
            Assert.Equal(0, frames.PendingFrameCount);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task AddingATransitionReleasesOnlyTheOverlappingRunAndCollectionReplacementRestoresIt() => OnUi(() =>
    {
        using var frames = new ManualFrameSource();
        var original = new Transitions { Native(Border.HeightProperty) };
        var border = new Border { Width = 40, Height = 40, Transitions = original };
        Animated.SetProperties(border, [Compose(Visual.OpacityProperty), Compose(Border.WidthProperty)]);
        var window = Show(border, frames);
        try
        {
            border.Opacity = 0;
            border.Width = 140;
            for (var i = 0; i < 4; i++) { frames.AdvanceBy(Step); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal(.7, border.Opacity, 6);
            Assert.Equal(70, border.Width, 6);
            original.Add(Native(Visual.OpacityProperty));
            Assert.Equal(0, border.Opacity);
            Assert.False(border.IsAnimating(Visual.OpacityProperty));
            frames.AdvanceBy(Step);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(80, border.Width, 6);
            border.Transitions = new Transitions();
            border.Opacity = 1;
            original.Clear();
            original.Add(Native(Visual.OpacityProperty));
            for (var i = 0; i < 6; i++) { frames.AdvanceBy(Step); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal(.5, border.Opacity, 6);
            Assert.Equal(140, border.Width, 6);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ChangingEitherDeclarationAndReattachingReevaluatesOwnership() => OnUi(() =>
    {
        using var frames = new ManualFrameSource();
        var native = Native(Border.WidthProperty);
        var motion = Compose(Visual.OpacityProperty);
        var untouched = Native(Border.MaxWidthProperty);
        var original = new Transitions { native, untouched };
        var mutations = 0;
        original.CollectionChanged += (_, _) => mutations++;
        var border = new Border { Width = 40, Height = 40, Transitions = original };
        Animated.SetProperties(border, [motion]);
        var window = Show(border, frames);
        try
        {
            border.Opacity = 0;
            Assert.Equal(1, frames.PendingFrameCount);
            native.Property = Visual.OpacityProperty;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, border.Opacity);
            Assert.Equal(0, frames.PendingFrameCount);
            Assert.Same(original, border.Transitions);
            Assert.Same(untouched, original[1]);
            Assert.Equal(0, mutations);
            motion.Property = Border.HeightProperty;
            border.Height = 100;
            Assert.Equal(1, frames.PendingFrameCount);
            window.Content = null;
            native.Property = Border.HeightProperty;
            window.Content = border;
            window.UpdateLayout();
            frames.AdvanceBy(Step);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(100, border.Height);
            Assert.Equal(0, frames.PendingFrameCount);
            Animated.SetProperties(border, null);
            native.Property = Border.WidthProperty;
            border.Height = 160;
            Assert.Equal(160, border.Height);
            Assert.Equal(0, frames.PendingFrameCount);
        }
        finally { window.Close(); }
    });
}
