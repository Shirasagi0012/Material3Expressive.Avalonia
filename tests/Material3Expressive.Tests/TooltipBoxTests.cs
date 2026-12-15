using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class TooltipBoxTests
{
    [AvaloniaTheory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    public void RtlAnchor_UsesPhysicalOriginWithLocalSize(bool parentRtl, double scale)
    {
        using var clock = new MotionTestClockScope();
        var tooltip = new PlainTooltip { Content = new Border { Width = 64, Height = 8 } };
        var box = Box(tooltip, new(initialIsVisible: true, mutatorMutex: new()));
        box.FlowDirection = FlowDirection.RightToLeft;
        box.RenderTransform = new ScaleTransform(scale, scale);
        var window = DialogTests.Show(new Grid
        {
            FlowDirection = parentRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Children = { box }
        });
        // BasicTooltipBox's outer Box excludes the WrappedAnchor modifier and uses
        // the physical layout origin even when the anchor content is mirrored.
        var anchorOrigin = TooltipPopup.BoundsInWindow(box, window).Position;
        var first = tooltip.TranslatePoint(default, window)!.Value;
        var last = tooltip.TranslatePoint(new Point(tooltip.Bounds.Width, 0), window)!.Value;
        var tooltipOrigin = new Point(Math.Min(first.X, last.X), first.Y);
        Assert.Equal(new Point(anchorOrigin.X - 28, anchorOrigin.Y - 28), tooltipOrigin);
        Assert.Equal(new Size(24, 24), box.Bounds.Size);
    }

    [AvaloniaFact]
    public void TransformedAnchor_UsesUnmodifiedOuterBoxLikeCorePopup()
    {
        using var clock = new MotionTestClockScope();
        var tooltip = new PlainTooltip { Content = new Border { Width = 64, Height = 8 } };
        var box = Box(tooltip, new(initialIsVisible: true, mutatorMutex: new()));
        box.RenderTransform = new ScaleTransform(2, 2);
        var window = DialogTests.Show(new Grid { Children = { box } });
        var anchor = box.GetVisualParent()!.TranslatePoint(box.Bounds.Position, window)!.Value;
        Assert.Equal(new Point(anchor.X - 28, anchor.Y - 28), tooltip.TranslatePoint(default, window));
        Assert.Equal(new Size(24, 24), box.Bounds.Size);
    }

    [AvaloniaFact]
    public void AnchorMeasuresAlone_AndInitialPopupUsesWindowPixelPosition()
    {
        using var clock = new MotionTestClockScope();
        var tooltip = new PlainTooltip { Content = new Border { Width = 64, Height = 8 } };
        var box = Box(tooltip, new(initialIsVisible: true, mutatorMutex: new()));
        var window = DialogTests.Show(new Grid { Children = { box } });
        Assert.Equal(new Size(24, 24), box.Bounds.Size);
        Assert.Equal(new Size(80, 24), tooltip.Bounds.Size);
        var anchor = box.TranslatePoint(default, window)!.Value;
        var origin = tooltip.TranslatePoint(default, window)!.Value;
        Assert.Equal(new Point(anchor.X - 28, anchor.Y - 28), origin);
        Assert.True(box.IsPresented);
        Assert.False(tooltip.GetVisualAncestors().OfType<OverlayPopupHost>().Single().ClipToBounds);
    }

    [AvaloniaFact]
    public void AppearanceCommitsAfterTheFrameAndKeepsThePublicRequestSynchronous()
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(mutatorMutex: new());
        var tooltip = new PlainTooltip { Content = "More options" };
        var box = Box(tooltip, state);
        var window = DialogTests.Show(new Grid { Children = { box } });
        try
        {
            state.Transition.TargetState = true;
            Flush(window);
            Assert.True(state.IsVisible);
            Assert.False(box.IsPresented);
            Assert.False(tooltip.IsAttachedToVisualTree());
            state.Dismiss();
            Advance(clock, window, 1);
            Assert.False(box.IsPresented);
            state.Transition.TargetState = true;
            Advance(clock, window, 1);
            Assert.True(box.IsPresented);
            var label = Assert.Single(tooltip.GetVisualDescendants().OfType<MaterialTextBlock>());
            Assert.Equal("More options", label.Text);
            Assert.Equal(12, label.FontSize);
            Assert.Equal(16, label.LineHeight);
            Advance(clock, window, 1);
            Assert.Equal(0, box.AppearanceAlpha);
            Assert.Equal(.8f, box.AppearanceScale);
            Advance(clock, window, 2);
            Assert.InRange(box.AppearanceAlpha, .01f, .99f);
            var alpha = box.AppearanceAlpha;
            state.Dismiss();
            Advance(clock, window, 1);
            Assert.True(box.AppearanceAlpha > alpha);
            Advance(clock, window, 40);
            Assert.False(box.IsPresented);
            Assert.False(state.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DismissRetainsPopupUntilExit_AndDetachCancelsFrameWaiters(bool rebuildScope)
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(initialIsVisible: true, isPersistent: false, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = "Tooltip" }, state);
        var root = new Grid { Children = { box } };
        var window = DialogTests.Show(root);
        state.Dismiss(); Flush(window);
        Assert.True(box.IsPresented); Assert.True(state.IsVisible);
        if (rebuildScope) await AnimationScope.Get(box).Diagnostics.EndAsync();
        Advance(clock, window, 50);
        Assert.False(box.IsPresented); Assert.False(state.IsVisible);
        var show = state.ShowAsync(MutatePriority.UserInput); Flush(window);
        Assert.True(state.IsVisible);
        Assert.False(box.IsPresented);
        Advance(clock, window, 1);
        Assert.True(box.IsPresented);
        window.Content = null; Flush(window);
        Assert.False(box.IsPresented); Assert.Equal(0, clock.PendingFrameCount);
        Assert.True(show.IsCompletedSuccessfully);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HoverExit_UsesPersistence_AndDisabledInputDoesNotShow(bool persistent)
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(isPersistent: persistent, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = "Tooltip" }, state);
        var window = DialogTests.Show(new Grid { Children = { box } });
        var center = box.TranslatePoint(new Point(12, 12), window)!.Value;
        window.MouseMove(center); Flush(window); Assert.True(state.Transition.TargetState);
        window.MouseMove(new Point(500, 280)); Flush(window); Assert.Equal(persistent, state.Transition.TargetState);
        state.Dismiss(); box.EnableUserInput = false;
        window.MouseMove(center); Flush(window); Assert.False(state.Transition.TargetState);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DisablingInputCancelsHover_WithoutCancellingApplicationRequest(bool persistent, bool applicationRequest)
    {
        using var clock = new MotionTestClockScope();
        using var state = new TooltipState(isPersistent: persistent, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = new Border { Width = 40, Height = 8 } }, state);
        var window = DialogTests.Show(new Grid { Children = { box } });
        try
        {
            var center = box.TranslatePoint(new Point(12, 12), window)!.Value;
            window.MouseMove(center); Flush(window); Assert.True(state.Transition.TargetState);
            var application = applicationRequest ? state.ShowAsync(MutatePriority.UserInput) : null;
            Flush(window);
            box.EnableUserInput = false; Flush(window);
            Assert.Equal(applicationRequest, state.Transition.TargetState);
            if (application is not null)
            {
                Assert.False(application.IsCompleted);
                state.OnDispose();
                Assert.False(await application);
            }
            box.EnableUserInput = true;
            window.MouseMove(new Point(500, 280)); window.MouseMove(center); Flush(window);
            Assert.True(state.Transition.TargetState);
            box.EnableUserInput = false; Flush(window); Assert.False(state.Transition.TargetState);
        }
        finally { window.Close(); Advance(clock, window, 1); }
        Assert.Equal(0, clock.PendingFrameCount); Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ActionTabIsExplicitAndDismissalRestoresTheAnchor(bool programmatic, bool beforeMount)
    {
        using var clock = new MotionTestClockScope();
        using var state = new TooltipState(initialIsVisible: programmatic, mutatorMutex: new());
        var anchor = new Button { Content = "Anchor" };
        var action = new Button { Content = "Got it" };
        var count = 0;
        action.Click += (_, _) => { count++; state.Dismiss(); };
        var box = new TooltipBox
        {
            Content = anchor, HasAction = true, EnableUserInput = !programmatic, State = state,
            Tooltip = new RichTooltip { Content = "Hint", Action = action }
        };
        var window = DialogTests.Show(new StackPanel { Children = { box, new Button { Content = "Next" } } });
        try
        {
            anchor.Focus(NavigationMethod.Tab);
            Flush(window);
            if (!beforeMount) Advance(clock, window, 4);
            Assert.Same(anchor, window.FocusManager!.GetFocusedElement());
            Assert.True(state.Transition.TargetState);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "Tab");
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "Tab");
            Advance(clock, window, 4);
            Assert.Same(action, window.FocusManager.GetFocusedElement());
            Assert.True(state.Transition.TargetState);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Flush(window);
            Assert.Equal(1, count);
            Assert.Same(anchor, window.FocusManager.GetFocusedElement());
            Advance(clock, window, 80);
            Assert.False(box.IsPresented);
            Assert.False(state.Transition.TargetState);
            Assert.Equal(1, count);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("disable")]
    [InlineData("replace")]
    [InlineData("outside")]
    [InlineData("pending")]
    public void TooltipActionCannotRetakeFocusAfterLosingItsOwner(string change)
    {
        using var clock = new MotionTestClockScope();
        using var state = new TooltipState(mutatorMutex: new());
        using var replacement = new TooltipState(mutatorMutex: new());
        var anchor = new Button { Content = "Anchor" };
        var outside = new Button { Content = "Outside" };
        var action = new Button { Content = "Action" };
        var box = new TooltipBox
        {
            Content = anchor, HasAction = true, State = state,
            Tooltip = new RichTooltip { Content = "Hint", Action = action }
        };
        var window = DialogTests.Show(new StackPanel { Children = { box, outside } });
        try
        {
            anchor.Focus(NavigationMethod.Tab);
            if (change != "pending") Advance(clock, window, 4);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            if (change != "pending") Assert.Same(action, window.FocusManager!.GetFocusedElement());
            switch (change)
            {
                case "disable": box.HasAction = false; break;
                case "replace": box.State = replacement; break;
                default: outside.Focus(); break;
            }
            var expected = change is "outside" or "pending" ? outside : anchor;
            Flush(window);
            Assert.Same(expected, window.FocusManager!.GetFocusedElement());
            state.Dismiss();
            Advance(clock, window, 40);
            Assert.Same(expected, window.FocusManager.GetFocusedElement());
            Assert.False(replacement.IsVisible);
            Assert.False(box.IsPresented);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ActionTabOrderSkipsDisabledAndCanExitInBothDirections()
    {
        using var clock = new MotionTestClockScope();
        using var state = new TooltipState(mutatorMutex: new());
        var previous = new Button { Content = "Previous" };
        var anchor = new Button { Content = "Anchor" };
        var next = new Button { Content = "Next" };
        var first = new Button { Content = "First", TabIndex = 1 };
        var last = new Button { Content = "Last", TabIndex = 2 };
        var buttons = new StackPanel { Children = { last, new Button { IsEnabled = false }, new Button { IsTabStop = false }, first } };
        var box = new TooltipBox
        {
            Content = anchor, HasAction = true, State = state,
            Tooltip = new RichTooltip { Content = "Hint", Action = buttons }
        };
        var window = DialogTests.Show(new StackPanel { Children = { previous, box, next } });
        try
        {
            anchor.Focus(NavigationMethod.Tab);
            Advance(clock, window, 4);
            Tab(first);
            Tab(last);
            Tab(first, backwards: true);
            Tab(anchor, backwards: true);
            Tab(previous, backwards: true);
            Assert.False(state.Transition.TargetState);
            Tab(anchor);
            Advance(clock, window, 4);
            Tab(first);
            Tab(last);
            Tab(next);
            Assert.False(state.Transition.TargetState);
            anchor.Focus(NavigationMethod.Tab);
            Advance(clock, window, 4);
            Tab(first);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Flush(window);
            Assert.Same(anchor, window.FocusManager!.GetFocusedElement());
            Assert.False(state.Transition.TargetState);
        }
        finally { window.Close(); }

        void Tab(Control expected, bool backwards = false)
        {
            var modifiers = backwards ? RawInputModifiers.Shift : RawInputModifiers.None;
            window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, "Tab");
            window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, "Tab");
            Flush(window);
            Assert.Same(expected, window.FocusManager!.GetFocusedElement());
        }
    }

    [AvaloniaFact]
    public void FocusEscapeAndHasActionTab_PreserveCoreDesktopBehavior()
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(isPersistent: false, mutatorMutex: new());
        var anchor = new Button { Content = "Anchor", Width = 80, Height = 40 };
        var box = Box(new PlainTooltip { Content = "Tooltip" }, state); box.Content = anchor; box.HasAction = true;
        var window = DialogTests.Show(new Grid { Children = { box } });
        anchor.Focus(); Flush(window); Assert.True(state.Transition.TargetState);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "Tab"); Flush(window);
        Assert.Same(anchor, window.FocusManager!.GetFocusedElement());
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape"); Flush(window);
        Assert.False(state.Transition.TargetState); Assert.Same(anchor, window.FocusManager.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutsidePress_PassesThrough_AndCallbackOwnsDismissal(bool callback)
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(initialIsVisible: true, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = "Tooltip" }, state); box.EnableUserInput = false;
        int requests = 0, presses = 0;
        if (callback) box.DismissRequested += (_, _) => requests++;
        var root = new Grid { Background = Avalonia.Media.Brushes.White, Children = { box } };
        root.PointerPressed += (_, _) => presses++;
        var window = DialogTests.Show(root);
        window.MouseDown(new Point(10, 10), MouseButton.Left); Flush(window);
        Assert.Equal(1, presses); Assert.Equal(callback ? 1 : 0, requests);
        Assert.Equal(callback, state.Transition.TargetState);
        window.MouseUp(new Point(10, 10), MouseButton.Left);
    }

    [AvaloniaFact]
    public void StateReplacementAndReattach_CleanOldOperationAndKeepLogicalTooltip()
    {
        using var clock = new MotionTestClockScope();
        var old = new TooltipState(mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = "old" }, old);
        var root = new Grid { Children = { box } }; var window = DialogTests.Show(root);
        var show = old.ShowAsync(); Flush(window);
        box.State = new(initialIsVisible: true, mutatorMutex: new()); Flush(window);
        Assert.True(show.IsCompletedSuccessfully); Assert.False(old.Transition.TargetState);
        var oldTooltip = (PlainTooltip)box.Tooltip!;
        var next = new PlainTooltip { Content = "new" }; box.Tooltip = next; Flush(window);
        Assert.Null(oldTooltip.Parent); Assert.Same(box, next.Parent);
        window.Content = null; Flush(window); window.Content = root; Flush(window);
        Assert.True(box.IsPresented); Assert.Equal("new", next.Content);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData("en-US", "Show tooltip", "Tooltip")]
    [InlineData("zh-CN", "显示提示", "提示")]
    [InlineData("zh-Hant-TW", "顯示工具提示", "工具提示")]
    public void TooltipActionAndPaneUseTheUiLanguageAndHonorExplicitNames(string locale, string action, string title)
    {
        using var clock = new MotionTestClockScope();
        using var state = new TooltipState(initialIsVisible: true, mutatorMutex: new());
        var previous = CultureInfo.CurrentUICulture;
        Window? window = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
            var content = new PlainTooltip { Content = "Details" };
            var box = Box(content, state);
            window = DialogTests.Show(box);
            var presenter = Assert.Single(content.GetVisualAncestors().OfType<TooltipPresenter>());
            var anchor = ControlAutomationPeer.CreatePeerForElement(box);
            var pane = ControlAutomationPeer.CreatePeerForElement(presenter);
            Assert.Equal(action, anchor.GetName());
            Assert.Equal(title, pane.GetName());
            AutomationProperties.SetName(box, "Open details");
            AutomationProperties.SetName(presenter, "Details");
            Assert.Equal("Open details", anchor.GetName());
            Assert.Equal("Details", pane.GetName());
            box.ClearValue(AutomationProperties.NameProperty);
            presenter.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal(action, anchor.GetName());
            Assert.Equal(title, pane.GetName());
            box.EnableUserInput = false;
            Assert.Null(anchor.GetProvider<IInvokeProvider>());
            Assert.True(string.IsNullOrEmpty(anchor.GetName()));
            box.EnableUserInput = true;
            Assert.NotNull(anchor.GetProvider<IInvokeProvider>());
            Assert.Equal(action, anchor.GetName());
        }
        finally { window?.Close(); CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaFact]
    public void Automation_ExposesTooltipLiveRegionAndAnchorShowAction()
    {
        using var clock = new MotionTestClockScope();
        var box = Box(new PlainTooltip { Content = "Tooltip" }, new(mutatorMutex: new()));
        var window = DialogTests.Show(new Grid { Children = { box } });
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(box);
            ((IInvokeProvider)peer).Invoke(); Flush(window);
            Assert.True(box.State.Transition.TargetState);
            var tooltip = Assert.IsType<PlainTooltip>(box.Tooltip);
            Assert.False(box.IsPresented);
            Assert.False(tooltip.IsAttachedToVisualTree());
            Advance(clock, window, 1);
            Assert.True(box.IsPresented);
            var presenter = Assert.Single(tooltip.GetVisualAncestors().OfType<TooltipPresenter>());
            var popupPeer = ControlAutomationPeer.CreatePeerForElement(presenter);
            Assert.Equal(AutomationControlType.ToolTip, popupPeer.GetAutomationControlType());
            Assert.Equal(AutomationLiveSetting.Assertive, popupPeer.GetLiveSetting());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TooltipTemplate_UpdatesDataAndInheritsTheDeclarationResources()
    {
        using var clock = new MotionTestClockScope();
        var box = new TooltipBox { Content = new Border { Width = 24, Height = 24 }, Tooltip = "first",
            State = new(initialIsVisible: true, mutatorMutex: new()),
            TooltipTemplate = new FuncDataTemplate<string>((value, _) => new PlainTooltip { Content = value }) };
        var window = DialogTests.Show(new Grid { Children = { box } });
        var tooltip = window.GetVisualDescendants().OfType<PlainTooltip>().Single();
        Assert.Equal("first", tooltip.Content);
        box.Tooltip = "second"; Flush(window);
        tooltip = window.GetVisualDescendants().OfType<PlainTooltip>().Single();
        Assert.Equal("second", tooltip.Content);
        box.Resources[Tokens.MaterialTokens.Sys.Color.InverseOnSurface] = Colors.Yellow;
        Assert.Equal(Colors.Yellow, ((ISolidColorBrush)tooltip.Foreground!).Color);
        Assert.True(box.IsPresented);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Touch)]
    [InlineData(PointerType.Pen)]
    public async Task LongPress_ConsumesRelease_AndDismissesAfterTimeoutAndRelease(PointerType type)
    {
        using var clock = new MotionTestClockScope();
        var state = new TooltipState(isPersistent: false, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = "Tooltip" }, state);
        var window = DialogTests.Show(new Grid { Children = { box } });
        var anchor = (Control)box.Content!;
        var point = anchor.TranslatePoint(new Point(12, 12), window)!.Value;
        using var pointer = new Pointer(Pointer.GetNextFreeId(), type, true);
        var down = new PointerPressedEventArgs(anchor, pointer, window, point, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None);
        anchor.RaiseEvent(down);
        await Task.Delay(box.LongPressDuration + TimeSpan.FromMilliseconds(40), TestContext.Current.CancellationToken);
        Flush(window); Assert.True(state.Transition.TargetState);
        var up = new PointerReleasedEventArgs(anchor, pointer, window, point, 1000,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left);
        anchor.RaiseEvent(up); Assert.True(up.Handled);
        // The baseline awaits show() before observing release: a short long-press
        // remains visible until the 1500ms show timeout, even after the pointer is up.
        Assert.True(state.Transition.TargetState);
        await Task.Delay(TooltipDefaults.TooltipDuration + TimeSpan.FromMilliseconds(40), TestContext.Current.CancellationToken);
        Flush(window); Assert.False(state.Transition.TargetState);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaFact]
    public async Task ShortTouchPress_CancelsPendingLongPress()
    {
        using var clock = new MotionTestClockScope();
        var box = Box(new PlainTooltip { Content = "Tooltip" }, new(isPersistent: false, mutatorMutex: new()));
        var window = DialogTests.Show(new Grid { Children = { box } });
        var anchor = (Control)box.Content!; var point = anchor.TranslatePoint(new Point(12, 12), window)!.Value;
        using var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        anchor.RaiseEvent(new PointerPressedEventArgs(anchor, pointer, window, point, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        var up = new PointerReleasedEventArgs(anchor, pointer, window, point, 1,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left);
        anchor.RaiseEvent(up); Assert.False(up.Handled);
        await Task.Delay(box.LongPressDuration + TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
        Assert.False(box.State.IsVisible); Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Touch, "hold")]
    [InlineData(PointerType.Pen, "hold")]
    [InlineData(PointerType.Touch, "custom-duration")]
    [InlineData(PointerType.Touch, "change-duration")]
    [InlineData(PointerType.Touch, "release")]
    [InlineData(PointerType.Touch, "disable")]
    [InlineData(PointerType.Touch, "detach")]
    [InlineData(PointerType.Touch, "state")]
    [InlineData(PointerType.Touch, "capture")]
    public void LongPressUsesScopeTime_AndCancelsPendingGesture(PointerType type, string operation)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        var state = new TooltipState(isPersistent: true, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = new Border { Width = 40, Height = 8 } }, state);
        var root = new Grid { Children = { box } };
        var window = new AnimationTestWindow(frames, time) { Width = 240, Height = 160 };
        window.Styles.Add(new MaterialTheme());
        window.Content = root;
        window.AnimationRoot.DurationScale = 0; // Ordinary hold time must still elapse.
        using var pointer = new Pointer(Pointer.GetNextFreeId(), type, true);
        try
        {
            window.Show(); Flush(window);
            var anchor = (Control)box.Content!;
            var point = anchor.TranslatePoint(new Point(12, 12), window)!.Value;
            if (operation == "custom-duration") box.LongPressDuration = TimeSpan.FromMilliseconds(750);
            anchor.RaiseEvent(new PointerPressedEventArgs(anchor, pointer, window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            var delay = box.LongPressDuration;
            if (operation != "custom-duration") Assert.Equal(TimeSpan.FromMilliseconds(500), delay);
            time.AdvanceBy(delay - TimeSpan.FromMilliseconds(1)); Flush(window);
            Assert.False(state.Transition.TargetState);
            var up = new PointerReleasedEventArgs(anchor, pointer, window, point, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left);
            switch (operation)
            {
                case "change-duration": box.LongPressDuration = TimeSpan.FromSeconds(5); break;
                case "release": anchor.RaiseEvent(up); Assert.False(up.Handled); break;
                case "disable": box.EnableUserInput = false; break;
                case "detach": root.Children.Remove(box); break;
                case "state": box.State = new(isPersistent: true, mutatorMutex: new()); break;
                case "capture": pointer.Capture(anchor); pointer.Capture(null); break;
            }
            Flush(window); time.AdvanceBy(TimeSpan.FromMilliseconds(1)); Flush(window);
            Assert.Equal(operation is "hold" or "custom-duration" or "change-duration", state.Transition.TargetState);
            if (operation is "hold" or "custom-duration" or "change-duration") { anchor.RaiseEvent(up); Assert.True(up.Handled); }
            else { time.AdvanceBy(delay); Flush(window); Assert.False(box.State.Transition.TargetState); }
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); state.Dispose(); }
        Assert.Equal(0, time.ActiveTimerCount); Assert.Equal(0, frames.PendingFrameCount);
        Assert.Null(window.AnimationRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(MutatePriority.Default, false)]
    [InlineData(MutatePriority.PreventUserInput, false)]
    [InlineData(MutatePriority.UserInput, false)]
    [InlineData(MutatePriority.Default, true)]
    public async Task MountedStateTimeoutUsesScopeTime_AndPreservesPriorityCleanup(MutatePriority priority, bool persistent)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        using var state = new TooltipState(isPersistent: persistent, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = new Border { Width = 40, Height = 8 } }, state);
        var window = new AnimationTestWindow(frames, time) { Width = 240, Height = 160 };
        window.Styles.Add(new MaterialTheme());
        window.Content = box;
        window.AnimationRoot.DurationScale = 0;
        try
        {
            window.Show(); Flush(window);
            Assert.Same(box.Content, box.Presenter!.Child);
            var show = state.ShowAsync(priority, TestContext.Current.CancellationToken);
            time.AdvanceBy(TimeSpan.FromMilliseconds(1499)); Flush(window);
            Assert.False(show.IsCompleted); Assert.True(state.Transition.TargetState);
            time.AdvanceBy(TimeSpan.FromMilliseconds(1)); Flush(window);
            var timed = !persistent && priority != MutatePriority.UserInput;
            if (timed)
            {
                Assert.True(show.IsCompletedSuccessfully);
                Assert.False(await show);
                Assert.Equal(priority == MutatePriority.PreventUserInput, state.Transition.TargetState);
            }
            else
            {
                Assert.False(show.IsCompleted);
                window.Content = null; Flush(window);
                Assert.False(await show);
            }
            Assert.Equal(0, time.ActiveTimerCount);
            if (timed)
            {
                // A second request must not retain the old timer or fail to acquire the mutex.
                var next = state.ShowAsync(MutatePriority.Default, TestContext.Current.CancellationToken);
                time.AdvanceBy(TimeSpan.FromMilliseconds(500)); Flush(window);
                box.State = new(isPersistent: true, mutatorMutex: new()); Flush(window);
                Assert.False(await next);
                Assert.Equal(0, time.ActiveTimerCount);
            }
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); }
        Assert.Null(state.DelayScope);
        Assert.Equal(0, frames.PendingFrameCount); Assert.Equal(0, time.ActiveTimerCount);
        Assert.Null(window.AnimationRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongPressDismissalWaitsForBothTimeoutAndRelease(bool releaseBeforeTimeout)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        using var state = new TooltipState(isPersistent: false, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = new Border { Width = 40, Height = 8 } }, state);
        var window = new AnimationTestWindow(frames, time) { Width = 240, Height = 160 };
        window.Styles.Add(new MaterialTheme());
        window.Content = box;
        using var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        try
        {
            window.Show(); Flush(window);
            var anchor = (Control)box.Content!;
            var point = anchor.TranslatePoint(new Point(12, 12), window)!.Value;
            anchor.RaiseEvent(new PointerPressedEventArgs(anchor, pointer, window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            time.AdvanceBy(TimeSpan.FromMilliseconds(500)); Flush(window);
            Assert.True(state.Transition.TargetState);
            var up = new PointerReleasedEventArgs(anchor, pointer, window, point, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left);
            if (releaseBeforeTimeout) { anchor.RaiseEvent(up); Assert.True(up.Handled); }
            time.AdvanceBy(TimeSpan.FromMilliseconds(1499)); Flush(window);
            Assert.True(state.Transition.TargetState);
            time.AdvanceBy(TimeSpan.FromMilliseconds(1)); Flush(window);
            Assert.Equal(!releaseBeforeTimeout, state.Transition.TargetState);
            if (!releaseBeforeTimeout) { anchor.RaiseEvent(up); Flush(window); Assert.True(up.Handled); }
            Assert.False(state.Transition.TargetState);
            Assert.Equal(0, time.ActiveTimerCount);
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); }
        Assert.Equal(0, frames.PendingFrameCount); Assert.Equal(0, time.ActiveTimerCount);
        Assert.Null(window.AnimationRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisablingLongPressReleasesPriority_WithoutInventingDismissal(bool persistent)
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        using var state = new TooltipState(isPersistent: persistent, mutatorMutex: new());
        var box = Box(new PlainTooltip { Content = new Border { Width = 40, Height = 8 } }, state);
        var window = new AnimationTestWindow(frames, time) { Width = 240, Height = 160 };
        window.Styles.Add(new MaterialTheme());
        window.Content = box;
        using var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        try
        {
            window.Show(); Flush(window);
            var anchor = (Control)box.Content!;
            var point = anchor.TranslatePoint(new Point(12, 12), window)!.Value;
            anchor.RaiseEvent(new PointerPressedEventArgs(anchor, pointer, window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            time.AdvanceBy(TimeSpan.FromMilliseconds(500)); Flush(window);
            Assert.True(state.Transition.TargetState);
            box.EnableUserInput = false; Flush(window);
            Assert.True(state.Transition.TargetState); // Core cancels the collector, not visibility.
            Assert.Equal(0, time.ActiveTimerCount);
            var application = state.ShowAsync(MutatePriority.Default); Flush(window);
            Assert.False(application.IsCompleted); // Old PreventUserInput must no longer reject it.
            state.OnDispose();
            Assert.False(await application);
            Assert.False(state.Transition.TargetState);
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); }
        Assert.Equal(0, time.ActiveTimerCount); Assert.Equal(0, frames.PendingFrameCount);
        Assert.Null(window.AnimationRoot.Diagnostics.LastError);
    }

    static TooltipBox Box(PlainTooltip tooltip, TooltipState state) => new() { Content = new Border { Width = 24, Height = 24 }, Tooltip = tooltip, State = state,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    static void Advance(MotionTestClockScope clock, Window window, int frames)
    { for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
}
