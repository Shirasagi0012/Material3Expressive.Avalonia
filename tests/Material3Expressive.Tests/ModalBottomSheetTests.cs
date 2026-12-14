using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Xunit;

namespace Material3Expressive.Tests;

public class ModalBottomSheetTests
{
    [AvaloniaFact]
    public async Task RebuiltOwnerScopeReconnectsPresentationAndScrim()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.PartiallyExpanded); sheet.IsOpen = true;
        var window = DialogTests.Show(sheet, 600);
        try
        {
            Advance(clock, window);
            var presented = Assert.IsType<BottomSheet>(sheet.PresentedSheet);
            var removals = 0;
            var changes = 0;
            presented.DetachedFromVisualTree += (_, _) => removals++;
            sheet.PropertyChanged += (_, e) =>
            {
                if (e.Property == ModalBottomSheet.IsPresentedProperty) changes++;
            };
            await AnimationScope.Get(sheet).Diagnostics.EndAsync();
            _ = AnimationScope.Get(sheet); Advance(clock, window);
            Assert.Equal(0, changes);
            Assert.Equal(0, removals);
            Assert.Same(presented, sheet.PresentedSheet);
            Assert.True(sheet.IsPresented); Assert.Equal(1, sheet.ScrimAlpha);
            var hide = sheet.State.HideAsync(); Advance(clock, window);
            Assert.True(hide.IsCompletedSuccessfully); Assert.Equal(0, sheet.ScrimAlpha);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void ScrimReversalCancelsOldRunBeforeStartingTheNewSpring()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); var window = DialogTests.Show(sheet, 600);
        try
        {
            sheet.IsOpen = true; Advance(clock, window, 6);
            Assert.InRange(sheet.ScrimAlpha, .1f, .99f);
            _ = sheet.State.HideAsync();
            Advance(clock, window, 1);
            var atCancellation = sheet.ScrimAlpha;
            Advance(clock, window, 1);
            // AnimateAsState cancels the old job, resetting LastFrameTime and velocity.
            // The first frame of the new run therefore retains its starting value.
            Assert.Equal(atCancellation, sheet.ScrimAlpha);
            Advance(clock, window, 1);
            Assert.True(sheet.ScrimAlpha < atCancellation);
            Advance(clock, window); Assert.Equal(0, sheet.ScrimAlpha);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void OpenShowsAfterLayoutAndProgrammaticHideKeepsDeclarationPresented()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); var window = DialogTests.Show(sheet, 600);
        try
        {
            Assert.Equal(default, sheet.DesiredSize); Assert.False(sheet.IsPresented);
            sheet.IsOpen = true; Advance(clock, window);
            Assert.True(sheet.IsPresented); Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue);
            Assert.Equal(300, sheet.State.CurrentOffset); Assert.Equal(1, sheet.ScrimAlpha);
            Assert.Equal(0, sheet.PresentedSheet!.TonalElevation);
            var hide = sheet.State.HideAsync(); Advance(clock, window);
            Assert.True(hide.IsCompletedSuccessfully); Assert.True(sheet.IsOpen); Assert.True(sheet.IsPresented);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue); Assert.Equal(0, sheet.ScrimAlpha);
            sheet.IsOpen = false; Assert.False(sheet.IsPresented);
            sheet.IsOpen = true; Advance(clock, window); Assert.True(sheet.State.IsVisible);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SheetPrecedesScrimInAutomationWhileTheScrimStaysBehindForInput()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded);
        sheet.IsOpen = true;
        var window = DialogTests.Show(sheet, 600);
        try
        {
            Advance(clock, window);
            using var frame = window.CaptureRenderedFrame();
            var presenter = Assert.IsType<ModalBottomSheetPresenter>(window.FocusManager!.GetFocusedElement());
            var scrim = Assert.Single(presenter.Children.OfType<Scrim>());
            var peers = ControlAutomationPeer.CreatePeerForElement(presenter)!.GetChildren();
            Assert.Collection(peers,
                first => Assert.Same(ControlAutomationPeer.CreatePeerForElement(sheet.PresentedSheet!), first),
                second => Assert.Same(ControlAutomationPeer.CreatePeerForElement(scrim), second));
            Assert.True(peers[1].IsControlElement());
            Assert.Same(scrim, window.InputHitTest(new Point(40, 40)));
            Assert.NotSame(scrim, window.InputHitTest(new Point(260, 400)));
            sheet.ShouldDismissOnClickOutside = false;
            Assert.False(peers[1].IsControlElement());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RestoredExpandedStateIsNotCollapsedAndEscapeHasTwoStages()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); sheet.IsOpen = true;
        var window = DialogTests.Show(sheet, 600); var dismissals = 0;
        sheet.DismissRequested += (_, _) => { dismissals++; sheet.IsOpen = false; };
        try
        {
            Advance(clock, window); Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);
            Assert.IsType<ModalBottomSheetPresenter>(window.FocusManager!.GetFocusedElement());
            Assert.True(sheet.State.HasPartiallyExpandedState);
            Assert.False(sheet.PresentedSheet!.BackHandlerEnabled);
            Key(window);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.TargetValue);
            Advance(clock, window);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue); Assert.Equal(0, dismissals);
            Key(window); Advance(clock, window);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue); Assert.Equal(1, dismissals); Assert.False(sheet.IsPresented);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OutsideClickHonorsPolicyAndVeto(bool allow, bool veto)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); sheet.ShouldDismissOnClickOutside = allow;
        sheet.State = new(SheetValue.PartiallyExpanded, confirmValueChange: v => !veto || v != SheetValue.Hidden);
        var window = DialogTests.Show(sheet, 600); var dismissals = 0;
        sheet.DismissRequested += (_, _) => dismissals++;
        try
        {
            sheet.IsOpen = true; Advance(clock, window);
            window.MouseDown(new Point(10, 10), MouseButton.Left); window.MouseUp(new Point(10, 10), MouseButton.Left);
            Advance(clock, window);
            Assert.Equal(allow && !veto ? 1 : 0, dismissals);
            Assert.Equal(allow && !veto ? SheetValue.Hidden : SheetValue.PartiallyExpanded, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DisabledBackAndVetoedBackDoNotDismissVisibleSheet()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); sheet.State = new(SheetValue.PartiallyExpanded, confirmValueChange: v => v != SheetValue.Hidden);
        var window = DialogTests.Show(sheet, 600); var dismissals = 0; sheet.DismissRequested += (_, _) => dismissals++;
        try
        {
            sheet.IsOpen = true; Advance(clock, window);
            sheet.ShouldDismissOnBackPress = false; Key(window); Advance(clock, window);
            sheet.ShouldDismissOnBackPress = true; Key(window); Advance(clock, window);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue); Assert.Equal(0, dismissals);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PresentationIsolatesPageInsetsAndRefreshesItsOwnConsumptionAndKeyboard()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded);
        var page = new Border { Child = sheet };
        var content = (Control)sheet.Content!;
        MaterialWindowInsets.SetConsumeInsets(page, new(40));
        var window = DialogTests.Show(page, 600);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, new(13, 7, 5, 11));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new(0, 0, 0, 80));
            sheet.IsOpen = true;
            Advance(clock, window);
            Assert.Equal(new Thickness(0, 7, 0, 80), sheet.WindowInsets);
            Assert.Equal(new Thickness(0, 72, 0, 80), content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            MaterialWindowInsets.SetConsumePadding(sheet, new(6, 0, 10, 12));
            MaterialWindowInsets.SetConsumeInsets(page, new(120));
            Advance(clock, window, 2);
            Assert.Equal(new Thickness(6, 84, 10, 80), content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));

            sheet.IsOpen = false;
            Assert.Equal(new Thickness(126, 120, 130, 132), sheet.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, null);
            sheet.IsOpen = true;
            Advance(clock, window);
            Assert.Equal(new Thickness(0, 7, 0, 11), sheet.WindowInsets);
            Assert.Equal(new Thickness(6, 152, 10, 12), content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            sheet.WindowInsets = default;
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new(0, 0, 0, 80));
            Advance(clock, window, 2);
            Assert.Equal(new Thickness(6, 152, 10, 12), content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TopInsetsArePreconsumedAndContentRetainsItsDataContext()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); sheet.DataContext = new object(); sheet.WindowInsets = new Thickness(13, 100, 5, 11);
        var window = DialogTests.Show(sheet, 600);
        try
        {
            sheet.IsOpen = true; Advance(clock, window);
            var surface = sheet.PresentedSheet!.GetVisualDescendants().OfType<MaterialSurface>().First();
            var padding = Assert.IsType<MaterialWindowInsetsPadding>(surface.Child);
            Assert.Equal(new Thickness(13, 0, 5, 11), padding.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            Assert.Same(sheet.DataContext, ((Control)sheet.Content!).DataContext);
            Assert.True(sheet.PresentedSheet!.GetValue(MaterialWindowInsets.ConsumedPaddingProperty).Top > 100);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReplacingStateAndRemovingOwnerCancelsWorkAndRestoresFocus()
    {
        using var clock = new MotionTestClockScope();
        var before = new TextBox(); var sheet = Create();
        var root = new Grid { Children = { before, sheet } }; var window = DialogTests.Show(root, 600);
        try
        {
            before.Focus(); sheet.IsOpen = true; Advance(clock, window, 4);
            Assert.NotSame(before, window.FocusManager!.GetFocusedElement());
            var previous = sheet.State; sheet.State = new(SheetValue.Expanded); Advance(clock, window);
            Assert.False(previous.IsAnimationRunning); Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);
            var hide = sheet.State.HideAsync(); Advance(clock, window, 2);
            root.Children.Remove(sheet); Dispatcher.UIThread.RunJobs();
            Assert.True(hide.IsCompletedSuccessfully); Assert.False(sheet.IsPresented); Assert.Same(before, window.FocusManager.GetFocusedElement());
            Advance(clock, window); Assert.Equal(0, clock.PendingFrameCount); Assert.Null(window.MotionRoot.Diagnostics.LastError);
            root.Children.Add(sheet); window.UpdateLayout(); Advance(clock, window);
            Assert.True(sheet.IsPresented);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ContinuousBackTargetsOnlyTheTopModalAndReleasesMotionWhenClosed()
    {
        using var clock = new MotionTestClockScope();
        var first = Create(SheetValue.Expanded);
        var second = Create(SheetValue.Expanded);
        var window = DialogTests.Show(new Grid { Children = { first, second } }, 600);
        try
        {
            first.IsOpen = true;
            Advance(clock, window);
            Assert.True(first.TryUpdateBackProgress(.3f));
            second.IsOpen = true;
            Advance(clock, window);
            Assert.False(first.TryUpdateBackProgress(.6f));
            Assert.True(second.TryUpdateBackProgress(.6f));
            _ = first.CompleteBackProgressAsync();
            second.ShouldDismissOnBackPress = false;
            Advance(clock, window);
            Assert.Equal(0, first.PresentedSheet!.BackProgress);
            Assert.Equal(0, second.PresentedSheet!.BackProgress);
            Assert.Equal(SheetValue.Expanded, first.State.CurrentValue);
            Assert.False(second.TryUpdateBackProgress(.5f));
            second.IsOpen = false;
            Advance(clock, window);
            Assert.True(first.TryUpdateBackProgress(1));
            _ = first.CancelBackProgressAsync();
            first.IsOpen = false;
            Advance(clock, window);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    private static ModalBottomSheet Create(SheetValue value = SheetValue.Hidden) => new()
    { State = new(value), Content = new Border { Height = 400, Background = Brushes.CornflowerBlue } };
    private static void Key(Window window) => window.KeyPress(Avalonia.Input.Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
    private static void Advance(MotionTestClockScope clock, Window window, int frames = 100)
    { Dispatcher.UIThread.RunJobs(); for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
}
