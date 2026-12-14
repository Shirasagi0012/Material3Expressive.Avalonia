using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Styles;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class ExpandedDockedSearchBarTests
{
    [AvaloniaTheory]
    [InlineData(600, 40, 240)]
    [InlineData(600, 700, 400)]
    [InlineData(240, 700, 160)]
    public void ExpandedHeightConstrainsWholeSurfaceAndDeclarationTakesNoSpace(int windowHeight, int resultHeight, int expectedHeight)
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state, resultHeight);
        var window = Show(root, height: windowHeight);
        Assert.True(popup.IsPresented);
        Assert.Equal(default, popup.DesiredSize);
        Assert.Equal(new Size(360, 56), bar.Bounds.Size);
        Assert.Equal(new Size(360, expectedHeight), popup.Presentation!.Bounds.Size);
        Assert.Equal(new Point(16, 24), popup.Presentation!.TranslatePoint(default, window));
        window.Height = 300; Flush(window);
        Assert.Equal(200, popup.Presentation.Bounds.Height);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClippingMovesPopupInsideClientAndUpdatesWhileOpen(bool gap)
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state);
        if (gap)
        {
            root.Children.Remove(popup);
            popup = new ExpandedDockedSearchBarWithGap { State = state, DropdownScrimColor = Colors.Transparent,
                InputField = new Border { Width = 360, Height = 56 }, Content = new Marker(160) };
            root.Children.Add(popup);
        }
        bar.Margin = new Thickness(16, 490, 0, 0);
        var window = Show(root);
        try
        {
            var surface = popup.Presentation!;
            double Top() => surface.TranslatePoint(default, window)!.Value.Y;
            Assert.Equal(490, Top());
            clock.SendFrame(TimeSpan.Zero);
            popup.ClippingEnabled = true;
            Assert.Equal(490, Top());
            clock.SendFrame(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal(window.ClientSize.Height - surface.Bounds.Height, Top());
            if (popup is ExpandedDockedSearchBarWithGap withGap)
            {
                withGap.DropdownScrimColor = Colors.Black;
                Flush(window);
                Assert.Equal(490, Top());
            }
            popup.ClippingEnabled = false;
            clock.SendFrame(TimeSpan.FromMilliseconds(32));
            Flush(window);
            Assert.Equal(490, Top());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(300, 300)]
    [InlineData(479, 320)]
    [InlineData(480, 440)]
    [InlineData(599, 440)]
    [InlineData(600, 580)]
    public void PlatformWidthTracksClientSizeAndCanBeCleared(int width, int expected)
    {
        using var clock = new MotionTestClockScope();
        var (bar, popup, root) = Create(new SearchBarState(SearchBarValue.Expanded));
        bar.Margin = default;
        ((Border)bar.Content!).Width = 640;
        ((Border)popup.InputField!).Width = 640;
        popup.UsePlatformDefaultWidth = true;
        var window = Show(root, width, 720);
        try
        {
            Assert.Equal(expected, popup.Presentation!.Bounds.Width);
            window.Width = 700;
            window.Height = 480;
            Flush(window);
            Assert.Equal(440, popup.Presentation.Bounds.Width);
            popup.UsePlatformDefaultWidth = false;
            clock.SendFrame(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal(640, popup.Presentation.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DockedInsetsArePhysicalAndSurviveAClockReplacement(bool gap)
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state);
        if (gap)
        {
            root.Children.Remove(popup);
            popup = new ExpandedDockedSearchBarWithGap
            {
                State = state, DropdownScrimColor = Colors.Transparent,
                InputField = new Border { Width = 360, Height = 56 }, Content = new Marker(40)
            };
            root.Children.Add(popup);
        }
        MaterialWindowInsets.SetConsumePadding(root, new Thickness(90));
        var window = Show(root);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var padding = new Thickness(40, 28, 36, 16);
            MaterialWindowInsets.SetSystemBarsOverride(window, padding);
            Flush(window);
            Assert.Equal(new Point(56, 52), Origin());
            Assert.Equal(new Thickness(90), bar.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Assert.Equal(padding, ((Control)popup.InputField!).GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            popup.UsePlatformInsets = false;
            var scope = AnimationScope.Get(popup);
            await scope.Diagnostics.EndAsync();
            Assert.NotSame(scope, AnimationScope.Get(popup));
            Assert.Equal(new Point(56, 52), Origin());
            Frames(clock, window, 16, 16);
            Assert.Equal(new Point(16, 24), Origin());
            Assert.Equal(default, popup.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            popup.UsePlatformInsets = true;
            Frames(clock, window, 32, 32);
            Assert.Equal(new Point(56, 52), Origin());
            var keyboard = new Thickness(0, 0, 0, 225);
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, keyboard);
            Flush(window);
            // The caller's modifier encloses imePadding, the colored surface does not.
            Assert.Equal(240, popup.Presentation!.Bounds.Height);
            Assert.Equal(465, popup.PresentationLayout!.Bounds.Height);
            Assert.Equal(padding + keyboard, ((Control)popup.InputField!).GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            popup.UseSoftwareKeyboardInset = false;
            Frames(clock, window, 48, 48);
            Assert.Equal(240, popup.PresentationLayout.Bounds.Height);
            await state.SnapToAsync(0);
            Flush(window);
            Assert.False(popup.IsPresented);
            Assert.Equal(new Thickness(90), popup.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));

            Point Origin() => popup.Presentation!.TranslatePoint(default, window)!.Value;
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ZeroWidthAnchorIsARealConstraintAndIsDifferentFromAnAbsentAnchor()
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state);
        ((Border)bar.Content!).Width = 0;
        var window = Show(root);
        Assert.Equal(0, popup.Presentation!.Bounds.Width);
        root.Children.Remove(bar); Flush(window);
        Assert.Equal(360, popup.Presentation.Bounds.Width);
        window.Close();
    }

    [AvaloniaFact]
    public async Task StateRetainsRawProgressAndUsesUpstreamThresholdAndTargetRule()
    {
        var state = new SearchBarState();
        await state.SnapToAsync(.02f);
        Assert.Equal(SearchBarValue.Collapsed, state.CurrentValue);
        await state.SnapToAsync(.02001f);
        Assert.Equal(SearchBarValue.Expanded, state.CurrentValue);
        Assert.Equal(SearchBarValue.Collapsed, state.TargetValue);
        await state.SnapToAsync(1.2f);
        Assert.Equal(1, state.Progress);
        Assert.Equal(1.2f, state.RawProgress);
        Assert.Equal(SearchBarValue.Collapsed, state.TargetValue);
        await state.SnapToAsync(1);
        Assert.Equal(SearchBarValue.Expanded, state.TargetValue);
        Assert.Equal(0, state.ContentProgress);
        await state.SnapToAsync(-.3f);
        Assert.Equal(0, state.Progress);
        Assert.Equal(SearchBarValue.Collapsed, state.CurrentValue);
    }

    [AvaloniaTheory]
    [InlineData(.02f, SearchBarValue.Collapsed, SearchBarValue.Collapsed)]
    [InlineData(.25f, SearchBarValue.Expanded, SearchBarValue.Collapsed)]
    [InlineData(1.2f, SearchBarValue.Expanded, SearchBarValue.Expanded)]
    public async Task SavedStateRecreatesTwoIndependentTracksAtRest(float raw, SearchBarValue current, SearchBarValue target)
    {
        var source = new SearchBarState(SearchBarValue.Expanded);
        await source.SnapToAsync(raw);
        var saved = source.Save();
        Assert.Equal(new SearchBarSavedState(Math.Min(raw, 1), 1), saved);
        foreach (var restored in new[] { new SearchBarState(saved), SearchBarState.CreateContained(saved), SearchBarState.CreateWithGap(saved) })
        {
            Assert.Equal(saved, restored.Save());
            Assert.Equal(saved.Progress, restored.RawProgress);
            Assert.Equal(current, restored.CurrentValue);
            Assert.Equal(target, restored.TargetValue);
            Assert.False(restored.IsAnimating);
        }
    }

    [AvaloniaFact]
    public void SavedScrollOffsetsPreserveValuesAfterLimitChanges()
    {
        var state = new SearchBarScrollState(-100, -80, -130) { ScrollOffsetLimit = -40 };
        var restored = new SearchBarScrollState(state.Save());
        Assert.Equal(new SearchBarScrollSavedState(-40, -80, -130), restored.Save());
        restored.ScrollOffset = -81;
        Assert.Equal(-40, restored.ScrollOffset);
    }

    [AvaloniaFact]
    public void ReversePreservesProgressAndDetachCancelsOnlyThisStatesAnimations()
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState();
        var (bar, popup, root) = Create(state);
        var window = Show(root);
        clock.SendFrame(TimeSpan.Zero);
        var expand = state.AnimateToExpandedAsync(); clock.Track(expand);
        Frames(clock, window, 16, 96);
        var before = state.Progress;
        Assert.InRange(before, .02f, .99f); Assert.True(popup.IsPresented);
        var collapse = state.AnimateToCollapsedAsync(); clock.Track(collapse);
        Assert.Equal(before, state.Progress);
        Frames(clock, window, 112, 960);
        Assert.True(expand.IsCompletedSuccessfully); Assert.True(collapse.IsCompletedSuccessfully);
        Assert.Equal(0, state.Progress); Assert.False(popup.IsPresented);
        var next = state.AnimateToExpandedAsync(); clock.Track(next);
        Frames(clock, window, 976, 1040);
        root.Children.Clear(); Flush(window);
        Assert.True(next.IsCompletedSuccessfully); Assert.False(popup.IsPresented);
        Assert.Equal(0, clock.PendingFrameCount);
        root.Children.Add(bar); root.Children.Add(popup); Flush(window);
        clock.Track(state.AnimateToExpandedAsync()); Frames(clock, window, 1056, 2208);
        Assert.Equal(1, state.Progress); Assert.True(popup.IsPresented);
        window.Close(); Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovingTheFirstStateConsumerDoesNotEndTheRemainingConsumersAnimationLifetime(bool popupFirst)
    {
        using var clock = new MotionTestClockScope();
        var state = SearchBarState.CreateWithGap();
        var (bar, popup, root) = Create(state);
        if (popupFirst)
        {
            root.Children.Clear();
            root.Children.Add(popup);
            root.Children.Add(bar);
        }
        var window = Show(root);
        clock.SendFrame(TimeSpan.Zero);
        var expand = state.AnimateToExpandedAsync();
        clock.Track(expand);
        Frames(clock, window, 16, 96);
        root.Children.Remove(popupFirst ? popup : bar);
        Flush(window);
        Frames(clock, window, 112, 1008);
        Assert.True(expand.IsCompletedSuccessfully);
        Assert.Equal(1, state.Progress);
        Assert.Equal(!popupFirst, popup.IsPresented);
        var collapse = state.AnimateToCollapsedAsync();
        clock.Track(collapse);
        Frames(clock, window, 1024, 2016);
        Assert.True(collapse.IsCompletedSuccessfully);
        Assert.False(popup.IsPresented);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void EscapeAndOutsidePressCollapseAndRestoreFocusAfterExit()
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState();
        var (bar, popup, root) = Create(state);
        var anchor = new Button { Content = "Open", Width = 360, Height = 56 };
        var input = new TextBox { Width = 360, Height = 56 };
        bar.Content = anchor; popup.InputField = input;
        var window = Show(root); anchor.Focus();
        clock.SendFrame(TimeSpan.Zero); clock.Track(state.AnimateToExpandedAsync()); Frames(clock, window, 16, 1008);
        Assert.True(input.IsFocused);
        input.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        Assert.Equal(SearchBarValue.Collapsed, state.TargetValue); Assert.True(popup.IsPresented);
        Frames(clock, window, 1024, 2016);
        Assert.False(popup.IsPresented); Assert.True(anchor.IsFocused);
        Assert.InRange(state.Progress, float.Epsilon, .02f);
        Assert.False(state.IsAnimating); // Dismissal coroutine belonged to the removed popup.
        clock.Track(state.AnimateToExpandedAsync()); Frames(clock, window, 2032, 3024);
        window.MouseDown(new Point(550, 550), MouseButton.Left); Flush(window);
        Assert.Equal(SearchBarValue.Collapsed, state.TargetValue);
        window.MouseUp(new Point(550, 550), MouseButton.Left);
        Frames(clock, window, 3040, 4032); Assert.False(popup.IsPresented);
        window.Close();
    }

    [AvaloniaFact]
    public async Task TemplatesAreLazyAndChangingStateReleasesOldPresentation()
    {
        var state = new SearchBarState();
        var (bar, popup, root) = Create(state);
        var builds = 0;
        popup.Content = "results";
        popup.ContentTemplate = new FuncDataTemplate<string>((_, _) => { builds++; return new Border { Height = 40 }; });
        var window = Show(root);
        Assert.Equal(0, builds);
        await state.SnapToAsync(1); Flush(window);
        Assert.True(popup.IsPresented); Assert.Equal(1, builds);
        Assert.Same(popup, ((Control)popup.InputField!).Parent);
        var other = new SearchBarState(); popup.State = other; Flush(window);
        Assert.False(popup.IsPresented);
        await state.SnapToAsync(.5f); Flush(window); Assert.False(popup.IsPresented);
        popup.State = state; Flush(window); Assert.True(popup.IsPresented);
        popup.Resources[Comp.SearchBar.MinimumResultsHeight] = 180d;
        popup.Resources[Comp.SearchBar.ContainerColor] = Colors.Red; Flush(window);
        Assert.Equal(180, popup.Presentation!.Bounds.Height);
        Assert.Equal(Colors.Red, ((ISolidColorBrush)((MaterialSurface)popup.Presentation).Background!).Color);
        var count = builds;
        await state.SnapToAsync(0); Flush(window);
        Assert.False(((Control)popup.InputField!).IsAttachedToVisualTree());
        await state.SnapToAsync(1); Flush(window);
        Assert.Equal(count + 1, builds);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ReplacingBothStatesOnAnAlreadyArrangedPairPreservesTheAnchorAndDisconnectsTheOldState()
    {
        var first = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(first);
        var window = Show(root);
        var second = new SearchBarState(SearchBarValue.Expanded);
        bar.State = second; popup.State = second; Flush(window);
        Assert.True(popup.IsPresented);
        Assert.Equal(new Point(16, 24), popup.Presentation!.TranslatePoint(default, window));
        await first.SnapToAsync(0); Flush(window);
        Assert.True(popup.IsPresented);
        await second.SnapToAsync(0); Flush(window);
        Assert.False(popup.IsPresented);
        window.Close();
    }

    [AvaloniaFact]
    public async Task MovingTheSameAnchorDoesNotInvalidateAnOpenPopupButReopeningReadsItsCoordinates()
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state);
        var window = Show(root);
        bar.Margin = new(32, 48, 0, 0); Flush(window);
        Assert.Equal(new Point(16, 24), popup.Presentation!.TranslatePoint(default, window));
        await state.SnapToAsync(0); Flush(window);
        await state.SnapToAsync(1); Flush(window);
        Assert.Equal(new Point(32, 48), popup.Presentation!.TranslatePoint(default, window));
        window.Close();
    }

    [AvaloniaFact]
    public void HandledEscapeAndNestedPopupDoNotDismissTheSearchSurface()
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (bar, popup, root) = Create(state);
        var input = new TextBox { Width = 360, Height = 56 };
        popup.InputField = input;
        var window = Show(root);
        input.AddHandler(InputElement.KeyDownEvent, (_, e) => { if (e.Key == Key.Escape) e.Handled = true; });
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Flush(window);
        Assert.Equal(SearchBarValue.Expanded, state.TargetValue);
        var menu = new ContextMenu { Items = { new MenuItem { Header = "Result" } } };
        input.ContextMenu = menu;
        menu.Open(input); Flush(window);
        Assert.True(menu.IsOpen);
        Assert.True(menu.IsFocused);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Flush(window);
        Assert.False(menu.IsOpen); Assert.True(popup.IsPresented);
        Assert.Equal(SearchBarValue.Expanded, state.TargetValue);
        window.Close();
    }

    [AvaloniaFact]
    public void AutomationExposesInputOnceThroughTheOverlayAndRemovesItOnClose()
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (_, popup, root) = Create(state);
        var input = new TextBox { Width = 360, Height = 56 }; popup.InputField = input;
        var window = Show(root);
        var windowPeer = ControlAutomationPeer.CreatePeerForElement(window)!;
        Assert.Single(Walk(windowPeer).OfType<ControlAutomationPeer>(), peer => peer.Owner == input);
        _ = state.SnapToAsync(0); Flush(window);
        Assert.DoesNotContain(Walk(windowPeer).OfType<ControlAutomationPeer>(), peer => peer.Owner == input);
        window.Close();
        static IEnumerable<AutomationPeer> Walk(AutomationPeer peer)
        {
            yield return peer;
            foreach (var child in peer.GetChildren())
                foreach (var descendant in Walk(child)) yield return descendant;
        }
    }

    [AvaloniaFact]
    public void IndependentContentAnimationOutlivesMainProgressAndCallerCancellationStopsBoth()
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState(SearchBarValue.Collapsed, new SnapSpec<float>(), new SnapSpec<float>(),
            new TweenSpec<float>(TimeSpan.FromSeconds(1), easing: new Avalonia.Animation.Easings.LinearEasing()));
        var (_, popup, root) = Create(state);
        var window = Show(root); clock.SendFrame(TimeSpan.Zero);
        using var cancellation = new CancellationTokenSource();
        var expand = state.AnimateToExpandedAsync(cancellation.Token); clock.Track(expand);
        Frames(clock, window, 16, 512);
        Assert.Equal(1, state.Progress); Assert.False(state.IsAnimating); Assert.True(popup.IsPresented);
        Assert.InRange(state.ContentProgress, .45f, .55f); Assert.False(expand.IsCompleted);
        var content = state.ContentProgress;
        _ = state.SnapToAsync(.5f); Flush(window);
        Assert.Equal(content, state.ContentProgress); // Snap changes only the main animatable.
        cancellation.Cancel(); Flush(window);
        Assert.True(expand.IsCompletedSuccessfully); Assert.Equal(0, clock.PendingFrameCount);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutsideInputCanReachTheUnderlyingButtonIndependentlyOfDismissal(bool dismiss)
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (_, popup, root) = Create(state);
        popup.ConsumePointerInputOutside = false;
        popup.DismissOnPointerOutside = dismiss;
        var behind = new Button { Width = 100, Height = 80, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        root.Children.Insert(0, behind);
        var clicks = 0;
        behind.Click += (_, _) => clicks++;
        var window = Show(root);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            window.MouseDown(new Point(550, 550), MouseButton.Left);
            window.MouseUp(new Point(550, 550), MouseButton.Left);
            Flush(window);
            Assert.Equal(1, clicks);
            Assert.Equal(dismiss ? SearchBarValue.Collapsed : SearchBarValue.Expanded, state.TargetValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Right)]
    [InlineData(MouseButton.Middle)]
    public void AnyOutsideButtonPressDismissesAndDoesNotActivateTheUnderlyingControl(MouseButton button)
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (_, popup, root) = Create(state);
        var behind = new Button { Width = 100, Height = 50, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        root.Children.Insert(0, behind); var presses = 0;
        behind.AddHandler(InputElement.PointerPressedEvent, (_, _) => presses++, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
        var window = Show(root); clock.SendFrame(TimeSpan.Zero);
        window.MouseDown(new Point(550, 550), button); Flush(window);
        Assert.Equal(SearchBarValue.Collapsed, state.TargetValue); Assert.Equal(0, presses);
        window.MouseUp(new Point(550, 550), button);
        Frames(clock, window, 16, 1008); Assert.False(popup.IsPresented); window.Close();
    }

    [AvaloniaFact]
    public void RetemplatingAnOpenDeclarationReleasesTheOldPopupAndKeepsOneFocusScope()
    {
        var state = new SearchBarState(SearchBarValue.Expanded);
        var (_, popup, root) = Create(state);
        var input = new TextBox { Width = 360, Height = 56 }; popup.InputField = input;
        var window = Show(root); var previous = popup.Presentation;
        var template = popup.Template;
        popup.Template = null; Flush(window);
        Assert.False(popup.IsPresented); Assert.False(previous!.IsAttachedToVisualTree());
        popup.Template = template; Flush(window);
        Assert.True(popup.IsPresented); Assert.True(input.IsFocused);
        Assert.NotSame(previous, popup.Presentation);
        Assert.Single(window.GetVisualDescendants().OfType<SearchBarPopupPresenter>());
        window.Close();
    }

    private static (SearchBar Bar, ExpandedDockedSearchBar Popup, Grid Root) Create(SearchBarState state, double height = 40)
    {
        var bar = new SearchBar { State = state, Content = new Border { Width = 360, Height = 56 }, Margin = new(16, 24, 0, 0) };
        var popup = new ExpandedDockedSearchBar { State = state, InputField = new Border { Width = 360, Height = 56 }, Content = new Marker(height) };
        return (bar, popup, new Grid { Children = { bar, popup } });
    }
    private sealed class Marker(double height) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(availableSize.Width, Math.Min(height, availableSize.Height));
    }
    private static MotionTestWindow Show(Control content, double width = 600, double height = 600)
    {
        var window = new MotionTestWindow { Width = width, Height = height };
        window.Styles.Add(new MaterialTheme());
        window.Content = content; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    private static void Frames(MotionTestClockScope clock, Window window, int start, int end)
    { for (var ms = start; ms <= end; ms += 16) { clock.SendFrame(TimeSpan.FromMilliseconds(ms)); Flush(window); } }
}
