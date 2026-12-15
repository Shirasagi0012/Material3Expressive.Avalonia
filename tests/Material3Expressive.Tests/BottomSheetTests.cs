using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Input.Raw;
using Avalonia.Styling;
using Material3Expressive.Foundation.Rendering;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class BottomSheetTests
{
    [AvaloniaFact]
    public void StateValidatesEnabledValuesAndUnmeasuredRequests()
    {
        Assert.Throws<ArgumentException>(() => new SheetState(SheetValue.Hidden, [SheetValue.Hidden]));
        Assert.Throws<ArgumentException>(() => new SheetState(SheetValue.Hidden, [SheetValue.Expanded]));
        var state = new SheetState(SheetValue.Expanded, [SheetValue.Expanded]);
        Assert.Throws<InvalidOperationException>(() => { _ = state.HideAsync(); });
        Assert.Throws<InvalidOperationException>(() => { _ = state.PartialExpandAsync(); });
        Assert.Throws<InvalidOperationException>(() => state.RequireOffset());
        Assert.NotSame(new BottomSheet().State, new BottomSheet().State);
        var hidden = new SheetState(); hidden.ShowAsync().GetAwaiter().GetResult();
        Assert.Equal(SheetValue.Expanded, hidden.CurrentValue); Assert.True(hidden.IsVisible);
    }

    [AvaloniaFact]
    public void StandaloneGripMeasuresInnerSizeAndExposesOnlyThePaintedSemanticsBounds()
    {
        using var clock = new MotionTestClockScope();
        var handle = new BottomSheetDragHandle();
        var window = DialogTests.Show(new Canvas { Children = { handle } });
        try
        {
            var surface = Assert.Single(handle.GetVisualDescendants().OfType<MaterialSurface>());
            var peer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(handle)!;
            Assert.Equal(new Size(32, 48), handle.Bounds.Size);
            Assert.Equal(new Rect(0, 22, 32, 4), peer.GetBoundingRectangle());
            Assert.Equal(BottomSheetStrings.Get("BottomSheetDragHandleDescription"), peer.GetName());
            Assert.False(handle.Focusable);
            Assert.Empty(peer.GetChildren()!);
            handle.HandleWidth = 56;
            handle.HandleHeight = 12;
            handle.Shape = new Material3Expressive.Foundation.Rendering.CutCornerShape(4);
            handle.Background = Brushes.Red;
            window.UpdateLayout();
            Assert.Equal(new Size(56, 56), handle.Bounds.Size);
            Assert.Equal(new Rect(0, 22, 56, 12), peer.GetBoundingRectangle());
            Assert.Same(handle.Shape, surface.Shape);
            Assert.Equal(Colors.Red, Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background).Color);
            handle.Width = 76;
            handle.Height = 72;
            window.UpdateLayout();
            Assert.Equal(new Size(76, 28), surface.Bounds.Size);
            Avalonia.Automation.AutomationProperties.SetName(handle, "Grip");
            Assert.Equal("Grip", peer.GetName());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DefaultGripTemplateKeepsSheetHandleActionsAndUpdatesAnchorsFromItsNaturalHeight()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded, 100);
        var window = DialogTests.Show(sheet);
        try
        {
            var grip = Assert.Single(sheet.GetVisualDescendants().OfType<BottomSheetDragHandle>());
            var button = Assert.Single(grip.GetVisualAncestors().OfType<BottomSheetHandle>());
            Assert.True(button.IsEffectivelyEnabled);
            Assert.Equal(452, sheet.State.CurrentOffset);
            grip.HandleHeight = 12;
            window.UpdateLayout();
            Assert.Equal(444, sheet.State.CurrentOffset);
            sheet.DragHandle = null;
            window.UpdateLayout();
            Assert.Equal(500, sheet.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void HoveringAndPressingHandlePaddingHighlightOnlyTheGrip(bool dark)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded, 100);
        var window = DialogTests.Show(sheet, height: 600, width: 800);
        try
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var handle = Assert.Single(sheet.GetVisualDescendants().OfType<BottomSheetHandle>());
            var center = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
            var padding = center - new Vector(0, 12);
            var x = (int)center.X;
            var y = (int)center.Y;
            using var idle = window.CaptureRenderedFrame()!;
            window.MouseMove(padding);
            Advance(clock, window, 6);
            using var hovered = window.CaptureRenderedFrame()!;
            Assert.True(handle.IsPointerOver);
            Assert.True(Assert.Single(sheet.GetVisualDescendants().OfType<TooltipBox>()).State.Transition.TargetState);
            var background = RenderedPixels.PixelAt(idle, x, (int)padding.Y);
            Assert.Equal(background, RenderedPixels.PixelAt(hovered, x, (int)padding.Y));
            var restingColor = RenderedPixels.PixelAt(idle, x, y);
            var highlighted = RenderedPixels.PixelAt(hovered, x, y);
            Assert.True(dark ? highlighted.R > restingColor.R : highlighted.R < restingColor.R);

            window.MouseMove(center + new Vector(60, 0));
            Advance(clock, window, 6);
            using var exited = window.CaptureRenderedFrame()!;
            Assert.Equal(restingColor, RenderedPixels.PixelAt(exited, x, y));

            window.MouseMove(padding);
            window.MouseDown(padding, MouseButton.Left);
            Advance(clock, window, 24); // Hold past the ripple's expansion.
            Assert.True(handle.IsPressed);
            using var held = window.CaptureRenderedFrame()!;
            Assert.Equal(background, RenderedPixels.PixelAt(held, x, (int)padding.Y));
            Assert.Equal(background, RenderedPixels.PixelAt(held, x, y + 12));
            Assert.Equal(highlighted, RenderedPixels.PixelAt(held, x, y));
            window.MouseUp(padding, MouseButton.Left);
            Advance(clock, window, 75);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(SheetValue.Hidden, 400, 600)]
    [InlineData(SheetValue.PartiallyExpanded, 400, 300)]
    [InlineData(SheetValue.Expanded, 400, 152)]
    [InlineData(SheetValue.PartiallyExpanded, 100, 452)]
    [InlineData(SheetValue.Expanded, 100, 452)]
    public void AnchorsIncludeHandleAndMergeForShortContent(SheetValue initial, double height, double offset)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(initial, height); var window = DialogTests.Show(sheet);
        try
        {
            Assert.Equal(offset, sheet.State.RequireOffset());
            Assert.True(sheet.State.HasExpandedState); Assert.True(sheet.State.HasPartiallyExpandedState);
            var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
            Assert.Equal(height + 48, surface.Bounds.Height);
            Assert.Equal(640, surface.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(251, false, SheetValue.Expanded)]
    [InlineData(252, false, SheetValue.Expanded)]
    [InlineData(253, true, SheetValue.PartiallyExpanded)]
    public void LegacyPartialAnchorDependsOnMeasuredHeightIncludingHandle(double height, bool partial, SheetValue settled)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Hidden, height);
        sheet.State = SheetState.CreateLegacy(initialValue: SheetValue.PartiallyExpanded);
        var window = DialogTests.Show(sheet);
        try
        {
            Assert.Equal(partial, sheet.State.HasPartiallyExpandedState);
            Assert.Equal(settled, sheet.State.CurrentValue);
            Assert.Equal(partial ? 300 : 600 - height - 48, sheet.State.CurrentOffset);
            ((Control)sheet.Content!).Height = 180;
            window.UpdateLayout();
            Assert.False(sheet.State.HasPartiallyExpandedState);
            Assert.Equal(SheetValue.Expanded, sheet.State.TargetValue);
            ((Control)sheet.Content!).Height = 400;
            window.UpdateLayout();
            Assert.True(sheet.State.HasPartiallyExpandedState);
            Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LegacySkipFlagsValidateInitialValueAndProgrammaticRequests()
    {
        Assert.Throws<ArgumentException>(() => SheetState.CreateLegacy(skipHiddenState: true));
        Assert.Throws<ArgumentException>(() => SheetState.CreateLegacy(true, SheetValue.PartiallyExpanded));
        var onlyExpanded = SheetState.CreateLegacy(true, SheetValue.Expanded, skipHiddenState: true);
        Assert.Throws<InvalidOperationException>(() => { _ = onlyExpanded.HideAsync(); });
        Assert.Throws<InvalidOperationException>(() => { _ = onlyExpanded.PartialExpandAsync(); });
    }

    [AvaloniaFact]
    public void ConvergedPartialPromotesWhenContentGrows()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.PartiallyExpanded, 100); var window = DialogTests.Show(sheet);
        try
        {
            ((Control)sheet.Content!).Height = 400; window.UpdateLayout();
            Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue); Assert.Equal(152, sheet.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReverseCarriesTheSampledFloatVelocityIntoTheNextSpring()
    {
        // Fixed Core bottom-sheet.dynamic.reverse and modal.reverse, density 4.
        using var clock = new MotionTestClockScope();
        var sheet = new BottomSheet { Content = new Border { Height = 320 } };
        var window = DialogTests.Show(sheet, 480);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            clock.SendFrame(TimeSpan.Zero);
            var show = sheet.State.ShowAsync();
            Advance(clock, window, 6);
            Assert.Equal(354.8744201660156, sheet.State.CurrentOffset);
            var hide = sheet.State.HideAsync();
            Assert.Equal(354.8744201660156, sheet.State.CurrentOffset);
            Advance(clock, window, 6);
            Assert.Equal(473.60418701171875, sheet.State.CurrentOffset);
            Advance(clock, window, 8);
            Assert.Equal(479.99432373046875, sheet.State.CurrentOffset);
            Advance(clock, window, 6);
            Assert.Equal(480, sheet.State.CurrentOffset);
            Assert.True(show.IsCompletedSuccessfully);
            Assert.True(hide.IsCompletedSuccessfully);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 110.37732696533203, 369.6226806640625, 158.5, 320)]
    [InlineData(true, 108.04473876953125, 371.95526123046875, 156, 319.9999694824219)]
    public void OverflowLayersReproduceCoreCoordinatesBeforeDoubleMatrixComposition(
        bool scaffold, double offset, double sheetHeight, double top, double bodyHeight)
    {
        // Fixed Core bottom-sheet.dynamic.[scaffold.]expand at 320 ms.
        using var clock = new MotionTestClockScope();
        var content = new Border { Height = 320 };
        Control owner = scaffold
            ? new BottomSheetScaffold { SheetContent = content, SheetPeekHeight = 56 }
            : new BottomSheet { State = new(SheetValue.PartiallyExpanded), Content = content };
        var window = DialogTests.Show(owner, 480);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            clock.SendFrame(TimeSpan.Zero);
            var sheet = owner as BottomSheet ?? owner.GetVisualDescendants().OfType<BottomSheet>().Single();
            _ = sheet.State.ExpandAsync();
            Advance(clock, window, 20);
            Assert.Equal(offset, sheet.State.CurrentOffset);
            var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
            var column = Assert.IsType<MaterialWindowInsetsPadding>(surface.Child).Child!;
            var up = surface.RenderTransform!.Value.M22;
            var down = column.RenderTransform!.Value.M22;
            Assert.Equal((double)(float)up, up);
            Assert.Equal((double)(float)down, down);
            // Map actual local vertices through the actual layers. Compose
            // transforms a Float point at each layer. Keep the independent
            // parity probe on Avalonia's native double-precision TranslatePoint.
            var origin = (float)surface.Bounds.Y * 4;
            float Outer(float px) => (origin + px * (float)up) / 4;
            var first = content.TranslatePoint(default, column)!.Value;
            var last = content.TranslatePoint(new Point(0, content.Bounds.Height), column)!.Value;
            float Body(Point point) => Outer((float)point.Y * 4 * (float)down);
            Assert.Equal(sheetHeight, Outer((float)surface.Bounds.Height * 4) - surface.Bounds.Y);
            Assert.Equal(top, Body(first));
            Assert.Equal(bodyHeight, Body(last) - (double)Body(first));
            Assert.Equal(down * up, content.TransformToVisual(window)!.Value.M22);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ShowHideReversalRetainsPositionAndCancelsOldMutation()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); var window = DialogTests.Show(sheet);
        try
        {
            var show = sheet.State.ShowAsync(); Advance(clock, window, 4);
            var offset = sheet.State.CurrentOffset; Assert.InRange(offset, 300, 599);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue);
            var hide = sheet.State.HideAsync(); Assert.Equal(offset, sheet.State.CurrentOffset);
            Advance(clock, window, 100);
            Assert.True(show.IsCompletedSuccessfully); Assert.True(hide.IsCompletedSuccessfully);
            Assert.Equal(600, sheet.State.CurrentOffset); Assert.False(sheet.State.IsVisible);
            Assert.False(sheet.State.IsAnimationRunning); Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void VetoPreventsProgrammaticChangeAndSettlesDraggedOffsetBack()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.PartiallyExpanded);
        sheet.State = new SheetState(SheetValue.PartiallyExpanded, confirmValueChange: value => value != SheetValue.Hidden);
        var window = DialogTests.Show(sheet);
        try
        {
            Assert.True(sheet.State.HideAsync().IsCompletedSuccessfully); Assert.Equal(300, sheet.State.CurrentOffset);
            sheet.State.BeginDrag(); sheet.State.DragBy(240); var settle = sheet.State.EndDrag(0); Advance(clock, window, 100);
            Assert.True(settle.IsCompletedSuccessfully); Assert.Equal(300, sheet.State.CurrentOffset);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NestedScrollConsumesOnlyUserDeltasAndRespectsAnchorBounds()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.PartiallyExpanded); var window = DialogTests.Show(sheet);
        try
        {
            Assert.Equal(0, sheet.OnPreScroll(20)); Assert.Equal(0, sheet.OnPreScroll(-20, false));
            Assert.Equal(-148, sheet.OnPreScroll(-500)); Assert.Equal(152, sheet.State.CurrentOffset);
            Assert.Equal(448, sheet.OnPostScroll(800)); Assert.Equal(600, sheet.State.CurrentOffset);
            sheet.GesturesEnabled = false; Assert.Equal(0, sheet.OnPostScroll(-20));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RemovingSheetCancelsPendingAnimationAndReleasesStateForRemount()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(); var window = DialogTests.Show(sheet);
        try
        {
            var task = sheet.State.ExpandAsync(); Advance(clock, window, 3);
            window.Content = null; Dispatcher.UIThread.RunJobs(); Assert.True(task.IsCompletedSuccessfully);
            Assert.Equal(0, clock.PendingFrameCount);
            window.Content = sheet; window.UpdateLayout();
            var next = sheet.State.ShowAsync(); Advance(clock, window, 100);
            Assert.True(next.IsCompletedSuccessfully); Assert.Equal(300, sheet.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MouseDragDismissesOnceAndDisabledGesturesKeepTheHandleClickable(bool fromHandle)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.PartiallyExpanded); var window = DialogTests.Show(sheet, height: 600, width: 800); var dismissals = 0;
        sheet.DismissRequested += (_, _) => dismissals++;
        try
        {
            var handle = Assert.Single(sheet.GetVisualDescendants().OfType<BottomSheetHandle>());
            var origin = fromHandle
                ? handle.TranslatePoint(new Point(handle.Bounds.Width / 2, 12), window)!.Value
                : sheet.TranslatePoint(new Point(300, 370), window)!.Value;
            window.MouseMove(origin);
            window.MouseDown(origin, MouseButton.Left);
            Assert.Equal(fromHandle, handle.IsPressed);
            window.MouseMove(origin + new Vector(0, 220), RawInputModifiers.LeftMouseButton);
            Assert.False(handle.IsPressed);
            Assert.InRange(sheet.State.CurrentOffset, 519, 521);
            window.MouseUp(origin + new Vector(0, 220), MouseButton.Left); Advance(clock, window, 100);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue); Assert.Equal(1, dismissals);
            _ = sheet.State.ShowAsync(); Advance(clock, window, 100); sheet.GesturesEnabled = false;
            handle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Advance(clock, window, 100);
            Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void EscapeCollapsesThenDismissesAndBackSwitchDisablesIt()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); var window = DialogTests.Show(sheet); var count = 0;
        sheet.DismissRequested += (_, _) => count++;
        try
        {
            sheet.BackHandlerEnabled = false;
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Advance(clock, window, 50);
            Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);
            sheet.BackHandlerEnabled = true;
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Advance(clock, window, 50);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue); Assert.Equal(0, count);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Advance(clock, window, 50);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue); Assert.Equal(1, count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DismissCallbackMayRemoveSheetWithoutLeavingWork()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); var window = DialogTests.Show(sheet); var count = 0;
        sheet.DismissRequested += (_, _) => { count++; window.Content = null; };
        try
        {
            sheet.Dismiss(); Advance(clock, window, 50);
            Assert.Equal(1, count); Assert.Null(window.Content); Assert.Equal(0, clock.PendingFrameCount);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitCancellationPreservesOffsetAndReleasesAnimationTarget()
    {
        using var clock = new MotionTestClockScope(); using var cancellation = new CancellationTokenSource();
        var sheet = Create(); var window = DialogTests.Show(sheet);
        try
        {
            var task = sheet.State.ExpandAsync(cancellation.Token); Advance(clock, window, 4);
            var offset = sheet.State.CurrentOffset; cancellation.Cancel(); Dispatcher.UIThread.RunJobs();
            Assert.True(task.IsCompletedSuccessfully); Assert.Equal(offset, sheet.State.CurrentOffset); Assert.False(sheet.State.IsAnimationRunning);
            Advance(clock, window, 4); Assert.Equal(offset, sheet.State.CurrentOffset);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InsetsExcludeAncestorConsumptionAndPropagateRemainingPadding(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); sheet.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        sheet.WindowInsets = new Thickness(13, 7, 5, 11);
        var parent = new Border { Child = sheet, FlowDirection = sheet.FlowDirection };
        MaterialWindowInsets.SetConsumePadding(parent, new Thickness(8, 3, 2, 6));
        var window = DialogTests.Show(parent);
        try
        {
            var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
            var padding = Assert.IsType<MaterialWindowInsetsPadding>(surface.Child);
            // Core bottom-sheet.static.insets.parent-rtl: the logical 8/2
            // ancestor is physically 2/8. WindowInsets(left=13, right=5) is physical.
            var remainder = rtl ? new Thickness(11, 4, 0, 5) : new Thickness(5, 4, 3, 5);
            Assert.Equal(remainder, padding.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
            var content = (Control)sheet.Content!;
            Assert.Equal(rtl ? new Thickness(13, 7, 8, 11) : sheet.WindowInsets, content.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            double Left(Control target) => Math.Min(target.TranslatePoint(default, window)!.Value.X,
                target.TranslatePoint(new Point(target.Bounds.Width, 0), window)!.Value.X);
            Assert.Equal(remainder.Left, Left(content) - Left(surface));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParticipatingSlotRootsUseThePresentedSheetInsets(bool modal)
    {
        using var clock = new MotionTestClockScope();
        var requested = new Thickness(13, 7, 5, 11);
        MaterialWindowInsetsPadding Slot() => new() { Insets = requested, Child = new Border { Height = 48 } };
        var handle = Slot();
        var content = Slot();
        var owner = modal
            ? (ContentControl)new ModalBottomSheet { State = new(SheetValue.Expanded), IsOpen = true, WindowInsets = requested,
                DragHandle = handle, DragHandleTemplate = null }
            : new BottomSheet { State = new(SheetValue.Expanded), WindowInsets = requested, DragHandle = handle, DragHandleTemplate = null };
        owner.Content = content;
        var window = DialogTests.Show(owner, 480);
        try
        {
            void Check(Control child)
            {
                window.UpdateLayout();
                Assert.True(child.IsAttachedToVisualTree());
                Assert.Equal(default, child.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty));
                Assert.Equal(48, child.Bounds.Height);
            }
            Check(content);
            Check(handle);
            var next = Slot();
            owner.Content = next;
            Check(next);
            Assert.False(content.IsAttachedToVisualTree());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HiddenAnchorIsPresentEvenWhenProgrammaticHideIsDisabled()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded); sheet.State = new(SheetValue.Expanded, [SheetValue.Expanded]);
        var window = DialogTests.Show(sheet);
        try
        {
            Assert.False(sheet.State.HasPartiallyExpandedState);
            // BottomSheetImpl always registers Hidden, unlike the standard scaffold variant.
            sheet.State.BeginDrag(); sheet.State.DragBy(1000);
            Assert.Equal(600, sheet.State.CurrentOffset);
            var settle = sheet.State.EndDrag(0); Advance(clock, window, 50);
            Assert.True(settle.IsCompletedSuccessfully); Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ZeroHeightSheetReconcilesExpandedToHidden()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded, 0); sheet.DragHandle = null;
        var window = DialogTests.Show(sheet);
        try
        {
            Assert.False(sheet.State.HasExpandedState); Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue);
            Assert.Equal(600, sheet.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("zh-CN", "拖动手柄")]
    [InlineData("zh-TW", "拖曳控點")]
    [InlineData("id-ID", "Handel geser")]
    [InlineData("en-AU", "Drag handle")]
    public void SemanticsUseFixedUpstreamLocaleMapping(string locale, string expected)
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(locale);
            Assert.Equal(expected, BottomSheetStrings.Get("BottomSheetDragHandleDescription"));
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaFact]
    public void BackPreviewUsesSheetAndInsetContentSizesAndInterruptsItsReturn()
    {
        using var clock = new MotionTestClockScope();
        var sheet = Create(SheetValue.Expanded);
        sheet.WindowInsets = new Thickness(11, 7, 5, 3);
        Assert.False(sheet.TryUpdateBackProgress(.5f));
        var window = DialogTests.Show(sheet);
        try
        {
            var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
            var column = Assert.IsType<MaterialWindowInsetsPadding>(surface.Child).Child!;
            var offset = sheet.State.RequireOffset();
            Assert.True(sheet.TryUpdateBackProgress(1));
            window.UpdateLayout();
            var sx = 1f - 48f / (float)surface.Bounds.Width;
            var sy = 1f - 24f / (float)surface.Bounds.Height;
            Assert.Equal(sx, surface.RenderTransform!.Value.M11, 6);
            Assert.Equal(sy, surface.RenderTransform.Value.M22, 6);
            Assert.Equal((1 - sy) * (offset + surface.Bounds.Height), surface.RenderTransform.Value.M32, 4);
            var contentRatio = (1f - 48f / (float)column.Bounds.Width) / (1f - 24f / (float)column.Bounds.Height);
            Assert.Equal(contentRatio, column.RenderTransform!.Value.M22, 6);
            Assert.Equal(offset, sheet.State.CurrentOffset);

            var returning = sheet.CancelBackProgressAsync();
            Advance(clock, window, 3);
            Assert.InRange(sheet.BackProgress, 0.01f, .99f);
            Assert.True(sheet.TryUpdateBackProgress(1));
            Advance(clock, window, 3);
            Assert.True(returning.IsCompletedSuccessfully);
            Assert.Equal(1f, sheet.BackProgress);
            sheet.BackHandlerEnabled = false;
            Assert.False(sheet.TryUpdateBackProgress(.5f));
            Advance(clock, window, 75);
            Assert.Equal(0f, sheet.BackProgress);
            Assert.Equal(SheetValue.Expanded, sheet.State.CurrentValue);

            sheet.BackHandlerEnabled = true;
            Assert.True(sheet.TryUpdateBackProgress(.6f));
            var commit = sheet.CompleteBackProgressAsync();
            Advance(clock, window, 75);
            Assert.True(commit.IsCompletedSuccessfully);
            Assert.Equal(SheetValue.PartiallyExpanded, sheet.State.CurrentValue);
            Assert.Equal(0f, sheet.BackProgress);
            var dismissed = 0;
            sheet.DismissRequested += (_, _) => dismissed++;
            Assert.True(sheet.TryUpdateBackProgress(1));
            _ = sheet.CompleteBackProgressAsync();
            Advance(clock, window, 75);
            Assert.Equal(1, dismissed);
            Assert.Equal(SheetValue.Hidden, sheet.State.CurrentValue);
            Assert.False(sheet.TryUpdateBackProgress(.25f));
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    private static BottomSheet Create(SheetValue initial = SheetValue.Hidden, double height = 400) => new()
    { Width = 800, Height = 600, State = new(initial), Content = new Border { Height = height, Background = Brushes.CornflowerBlue } };
    private static void Advance(MotionTestClockScope clock, Window window, int frames)
    { for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
}
