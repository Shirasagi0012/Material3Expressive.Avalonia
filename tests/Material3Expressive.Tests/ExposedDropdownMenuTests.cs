using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Overlays;
using static Material3Expressive.Tokens.MaterialTokens;
using Xunit;

namespace Material3Expressive.Tests;

public class ExposedDropdownMenuTests
{
    [AvaloniaTheory]
    [InlineData(true, DismissReason.Escape, true)]
    [InlineData(true, DismissReason.Escape, false)]
    [InlineData(true, DismissReason.Back, true)]
    [InlineData(true, DismissReason.Back, false)]
    [InlineData(false, DismissReason.Escape, true)]
    [InlineData(false, DismissReason.Escape, false)]
    [InlineData(false, DismissReason.Back, true)]
    [InlineData(false, DismissReason.Back, false)]
    public void OpenMenuInAnAlertDialogHandlesTheFirstDismissal(bool editable, DismissReason input, bool allowDialogDismissal)
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(editable);
        box.Margin = default;
        field.Text = "Original";
        var dialog = new AlertDialog
        {
            Title = "Choose", Content = box, ConfirmButton = new Button { Content = "Save" },
            DismissOnEscape = input == DismissReason.Escape ? allowDialogDismissal : !allowDialogDismissal,
            DismissOnBack = input == DismissReason.Back ? allowDialogDismissal : !allowDialogDismissal
        };
        var launcher = new Button { Content = "Edit" };
        var window = DialogTests.Show(new Grid { Children = { launcher, dialog } }, height: 480);
        var menuRequests = new List<bool>();
        var dialogRequests = new List<DismissReason>();
        box.ExpandedChangeRequested += (_, e) => { menuRequests.Add(e.Expanded); box.IsExpanded = e.Expanded; };
        dialog.DismissRequested += (_, e) => { dialogRequests.Add(e.Reason); dialog.IsOpen = false; };
        try
        {
            launcher.Focus();
            dialog.IsOpen = true;
            Advance(clock, window);
            field.Focus();
            field.SelectionStart = field.SelectionEnd = field.Text!.Length;
            window.KeyTextInput(" draft");
            var expectedText = editable ? "Original draft" : "Original";
            Assert.Equal(expectedText, field.Text);

            var point = field.TranslatePoint(new Point(60, 24), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Advance(clock, window);
            Assert.Equal([true], menuRequests);
            Assert.True(menu.IsPresented);
            Assert.Equal(!editable, menu.IsPopupFocusable);
            Assert.Same(editable ? field : menu.Popup.Child, window.FocusManager!.GetFocusedElement());
            if (editable)
            {
                field.SelectionStart = 1;
                field.SelectionEnd = 8;
                Assert.Equal("riginal", field.SelectedText);
            }

            SendDismissal(point);
            Assert.Equal([true, false], menuRequests);
            Assert.Empty(dialogRequests);
            Assert.False(menu.IsPresented);
            Assert.True(dialog.IsPresented);
            Assert.True(field.IsFocused);
            Assert.Equal(expectedText, field.Text);
            if (editable) Assert.Equal((1, 8), (field.SelectionStart, field.SelectionEnd));

            SendDismissal(point);
            Assert.Equal([true, false], menuRequests);
            Assert.Equal(!allowDialogDismissal, dialog.IsPresented);
            if (allowDialogDismissal)
            {
                Assert.Equal([input], dialogRequests);
                Assert.True(launcher.IsFocused);
            }
            else
            {
                Assert.Empty(dialogRequests);
                Assert.True(field.IsFocused);
            }
        }
        finally
        {
            CloseMenuAndDialog(clock, window, box, dialog);
        }

        void SendDismissal(Point point)
        {
            if (input == DismissReason.Back)
            {
                // A press outside an open popup can also dismiss it. Keep this gesture
                // inside the menu so only the platform BackRequested path can close it.
                var backPoint = menu.IsPresented ? menu.Presentation!.TranslatePoint(new Point(4, 4), window)!.Value : point;
                window.MouseDown(backPoint, MouseButton.XButton1);
                window.MouseUp(backPoint, MouseButton.XButton1);
            }
            else
            {
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            }
            Advance(clock, window);
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PreviewOnExposedMenuKeepsItsAnchorAndCommitsOnlyOneChange(bool editable)
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(editable);
        field.Text = "draft";
        var dialog = new AlertDialog { Content = box, IsOpen = true, ConfirmButton = new Button { Content = "Save" } };
        var window = DialogTests.Show(new Grid { Children = { dialog } }, height: 480);
        var changes = new List<bool>();
        box.ExpandedChangeRequested += (_, e) => { changes.Add(e.Expanded); box.IsExpanded = e.Expanded; };
        try
        {
            Advance(clock, window);
            box.IsExpanded = true;
            Advance(clock, window);
            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            Assert.True(gesture.Update(1));
            Assert.Equal(.8, menu.Presentation!.RenderTransform!.Value.M11, 5);
            Assert.Equal(1, dialog.AppearanceProgress);
            Assert.Equal(editable, field.IsFocused);
            Assert.True(gesture.Commit());
            Assert.False(gesture.Commit());
            Assert.Equal([false], changes);
            Advance(clock, window);
            Assert.True(field.IsFocused);
            Assert.True(dialog.IsOpen);
            Assert.Equal("draft", field.Text);
        }
        finally { CloseMenuAndDialog(clock, window, box, dialog); }
    }

    [AvaloniaFact]
    public void SystemBackTargetsTheActiveDialogAboveAnOpenBackgroundMenu()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true);
        var confirm = new Button { Content = "Confirm" };
        var dialog = new AlertDialog { Title = "Confirmation", ConfirmButton = confirm };
        var window = DialogTests.Show(new Grid { Children = { box, dialog } }, height: 480);
        var menuRequests = new List<bool>();
        var dialogRequests = new List<DismissReason>();
        box.ExpandedChangeRequested += (_, e) => menuRequests.Add(e.Expanded);
        dialog.DismissRequested += (_, e) => dialogRequests.Add(e.Reason);
        try
        {
            box.IsExpanded = true;
            Advance(clock, window);
            Assert.True(menu.IsPresented);
            Assert.False(menu.IsPopupFocusable);
            Assert.Same(field, window.FocusManager!.GetFocusedElement());

            dialog.IsOpen = true;
            Advance(clock, window);
            confirm.Focus();
            Assert.Same(confirm, window.FocusManager!.GetFocusedElement());
            var point = confirm.TranslatePoint(new Point(confirm.Bounds.Width / 2, confirm.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.XButton1);
            window.MouseUp(point, MouseButton.XButton1);
            Advance(clock, window);

            Assert.Equal([DismissReason.Back], dialogRequests);
            Assert.Empty(menuRequests);
            Assert.True(menu.IsPresented);
            Assert.True(dialog.IsPresented);
            Assert.Same(confirm, window.FocusManager!.GetFocusedElement());
        }
        finally
        {
            dialog.IsOpen = false;
            Advance(clock, window);
            box.IsExpanded = false;
            Advance(clock, window);
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false, true, DismissReason.Escape)]
    [InlineData(false, true, DismissReason.Back)]
    [InlineData(false, false, DismissReason.Escape)]
    [InlineData(false, false, DismissReason.Back)]
    [InlineData(true, true, DismissReason.Escape)]
    [InlineData(true, true, DismissReason.Back)]
    [InlineData(true, false, DismissReason.Escape)]
    [InlineData(true, false, DismissReason.Back)]
    public void ExpandedMenuHandlesDismissalBeforeItsFirstPresentationFrame(bool insideDialog, bool editable, DismissReason input)
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(editable);
        var dialog = insideDialog ? new AlertDialog { Title = "Edit", Content = box } : null;
        var window = DialogTests.Show(dialog is null ? box : new Grid { Children = { dialog } }, height: 480);
        var requests = new List<(bool Expanded, bool Presented)>();
        var dialogRequests = new List<DismissReason>();
        box.ExpandedChangeRequested += (_, e) =>
        {
            requests.Add((e.Expanded, menu.IsPresented));
            box.IsExpanded = e.Expanded;
        };
        if (dialog is not null) dialog.DismissRequested += (_, e) => dialogRequests.Add(e.Reason);
        try
        {
            if (dialog is not null) dialog.IsOpen = true;
            Advance(clock, window);
            field.Focus();
            var point = field.TranslatePoint(new Point(60, 24), window)!.Value;
            // The owner has accepted expansion. Keep the manual composition clock
            // stopped while delivering real input through the headless window.
            box.IsExpanded = true;
            Assert.True(menu.IsOpen);
            Assert.False(menu.IsPresented);
            Assert.Equal(!editable, menu.IsPopupFocusable);
            Assert.Same(field, window.FocusManager!.GetFocusedElement());
            if (input == DismissReason.Back)
            {
                window.MouseDown(point, MouseButton.XButton1);
                window.MouseUp(point, MouseButton.XButton1);
            }
            else
            {
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            }
            Assert.Equal([(false, false)], requests);
            Assert.Empty(dialogRequests);
            Assert.False(box.IsExpanded);
            Advance(clock, window);
            Assert.False(menu.IsPresented);
            Assert.Same(field, window.FocusManager!.GetFocusedElement());
            if (dialog is not null) Assert.True(dialog.IsPresented);
        }
        finally
        {
            CloseMenuAndDialog(clock, window, box, dialog);
        }
    }

    [AvaloniaFact]
    public void EscapeHandledByTheEditableAnchorLeavesItsMenuAndDialogOpen()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true);
        var dialog = new AlertDialog { Title = "Edit", Content = box, IsOpen = true };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        var menuRequests = new List<bool>();
        var dialogRequests = new List<DismissReason>();
        box.ExpandedChangeRequested += (_, e) => menuRequests.Add(e.Expanded);
        dialog.DismissRequested += (_, e) => dialogRequests.Add(e.Reason);
        try
        {
            box.IsExpanded = true;
            Advance(clock, window);
            Assert.True(field.IsFocused);
            Assert.True(menu.IsPresented);
            var consumed = 0;
            field.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Escape) return;
                consumed++;
                e.Handled = true;
            };
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Advance(clock, window);
            Assert.Equal(1, consumed);
            Assert.Empty(menuRequests);
            Assert.Empty(dialogRequests);
            Assert.True(menu.IsPresented);
            Assert.True(dialog.IsPresented);
            Assert.True(field.IsFocused);
        }
        finally
        {
            CloseMenuAndDialog(clock, window, box, dialog);
        }
    }

    [AvaloniaFact]
    public void NestedBoxDoesNotPublishRequestsForTheInnerAnchor()
    {
        using var clock = new MotionTestClockScope();
        var (inner, field, menu) = Create(true);
        var outer = new ExposedDropdownMenuBox { Content = inner, Menu = new ExposedDropdownMenu() };
        var outerRequests = 0; var innerRequests = 0;
        outer.ExpandedChangeRequested += (_, _) => outerRequests++;
        inner.ExpandedChangeRequested += (_, e) => { innerRequests++; inner.IsExpanded = e.Expanded; };
        var window = DialogTests.Show(outer);
        var point = field.TranslatePoint(new Point(60, 24), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Advance(clock, window);
        Assert.Equal(0, outerRequests); Assert.Equal(1, innerRequests);
        Assert.False(outer.IsExpanded); Assert.True(menu.IsPresented);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null); Advance(clock, window);
        Assert.Equal(0, outerRequests); Assert.Equal(2, innerRequests); Assert.False(menu.IsPresented);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultFieldPaletteKeepsDisabledAffixesOnSurface_AndFilledLabelOpaque(bool outlined)
    {
        using var clock = new MotionTestClockScope();
        var field = new TextBox { IsEnabled = false, Height = 96 };
        MaterialTextField.SetLabel(field, "Label"); MaterialTextField.SetPrefix(field, "Prefix"); MaterialTextField.SetSuffix(field, "Suffix");
        MaterialTextField.SetAlwaysMinimizeLabel(field, true);
        var window = DialogTests.Show(field);
        field.Theme = (ControlTheme)window.FindResource(outlined ? "MaterialOutlinedExposedDropdownTextFieldTheme" : "MaterialFilledExposedDropdownTextFieldTheme")!;
        window.Resources[Sys.Color.OnSurface] = Colors.Red; Flush(window); Advance(clock, window);
        var layout = field.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        Assert.Equal(Color.FromArgb(outlined ? (byte)97 : (byte)255, 255, 0, 0), ((ISolidColorBrush)layout.LabelBrush!).Color);
        foreach (var name in new[] { "Prefix", "Suffix" })
            Assert.Equal(Color.FromArgb(97, 255, 0, 0), ((ISolidColorBrush)field.GetVisualDescendants().OfType<ContentPresenter>().Single(c => c.Name == name).Foreground!).Color);
        window.Resources[Sys.Color.OnSurface] = Colors.Blue; Flush(window); Advance(clock, window);
        Assert.Equal(Color.FromArgb(outlined ? (byte)97 : (byte)255, 0, 0, 255), ((ISolidColorBrush)layout.LabelBrush!).Color);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ProgrammaticExpansionCommitsOnlyTheLiveAnchorInteraction(bool editable, bool detach)
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(editable);
        var other = new Button { Content = "Other" };
        var source = new MaterialInteractionSource();
        var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        MaterialTextField.SetInteractionSource(field, source);
        var window = DialogTests.Show(new Grid { Children = { other, box } });
        try
        {
            other.Focus();
            clock.SendFrame(TimeSpan.Zero);
            Flush(window);
            events.Clear();
            box.IsExpanded = true;
            Assert.True(field.IsFocused);
            Assert.False(menu.IsPresented);
            Assert.Empty(events.OfType<MaterialInteractionEvent.Focus>());
            if (detach) window.Content = null;
            clock.SendFrame(TimeSpan.FromMilliseconds(1));
            Flush(window);
            if (detach)
            {
                Assert.Empty(events.OfType<MaterialInteractionEvent.Focus>());
                Assert.Empty(events.OfType<MaterialInteractionEvent.Unfocus>());
                return;
            }
            var focus = Assert.Single(events.OfType<MaterialInteractionEvent.Focus>());
            Assert.True(TextFieldThemeDefaults.GetIsFocused(field));
            box.IsExpanded = false;
            Advance(clock, window);
            other.Focus();
            Assert.Same(focus, Assert.Single(events.OfType<MaterialInteractionEvent.Unfocus>()).Start);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TrailingIconInsideTextFieldActsAsSecondaryAnchorWithoutBecomingFocusable()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true);
        var icon = new ExposedDropdownMenuTrailingIcon();
        ExposedDropdownMenuBox.SetAnchorType(icon, ExposedDropdownMenuAnchorType.SecondaryEditable);
        field.InnerRightContent = icon;
        box.ExpandedChangeRequested += (_, e) => { box.IsExpanded = e.Expanded; icon.IsExpanded = e.Expanded; };
        var window = DialogTests.Show(box); Advance(clock, window);
        var point = icon.TranslatePoint(new Point(12, 12), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Advance(clock, window);
        Assert.True(icon.IsExpanded); Assert.True(box.IsExpanded); Assert.False(icon.Focusable);
        Assert.Equal(new Size(24, 24), icon.Bounds.Size); Assert.True(field.IsFocused); Assert.False(menu.IsPopupFocusable);
    }

    [AvaloniaFact]
    public void SecondaryGestureCancelsAfterLeavingBounds_AndUnmountEndsRetainedFocus()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(false);
        var icon = new ExposedDropdownMenuTrailingIcon();
        ExposedDropdownMenuBox.SetAnchorType(icon, ExposedDropdownMenuAnchorType.SecondaryEditable); field.InnerRightContent = icon;
        var root = new Grid { Children = { box } }; var window = DialogTests.Show(root); var requests = 0;
        box.ExpandedChangeRequested += (_, _) => requests++;
        var point = icon.TranslatePoint(new Point(12, 12), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseMove(new Point(400, 250)); window.MouseMove(point); window.MouseUp(point, MouseButton.Left);
        Assert.Equal(0, requests);
        field.Focus(); box.IsExpanded = true; Advance(clock, window);
        Assert.True(field.GetValue(TextFieldThemeDefaults.RetainPopupFocusProperty));
        root.Children.Clear(); Flush(window); Advance(clock, window);
        Assert.False(field.GetValue(TextFieldThemeDefaults.RetainPopupFocusProperty)); Assert.False(menu.IsPresented);
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PopupFocusHandoffRetainsTheSameFieldInteraction_AndReleasesOnRealBlur(bool editable)
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(editable);
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add; MaterialTextField.SetInteractionSource(field, source);
        var target = new Button { Content = "Other", Width = 80, Height = 32, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom };
        var window = DialogTests.Show(new Grid { Children = { box, target } });
        field.Focus(); Advance(clock, window); var start = Assert.Single(events.OfType<MaterialInteractionEvent.Focus>());
        box.IsExpanded = true; Advance(clock, window);
        if (editable) { window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null); Advance(clock, window); }
        Assert.True(menu.IsPopupFocusable); Assert.False(field.IsFocused);
        Assert.True(TextFieldThemeDefaults.GetIsFocused(field)); Assert.Empty(events.OfType<MaterialInteractionEvent.Unfocus>());
        box.IsExpanded = false; Advance(clock, window);
        Assert.True(field.IsFocused); Assert.Empty(events.OfType<MaterialInteractionEvent.Unfocus>());
        Assert.Single(events.OfType<MaterialInteractionEvent.Focus>());
        target.Focus(); Advance(clock, window);
        Assert.Same(start, Assert.Single(events.OfType<MaterialInteractionEvent.Unfocus>()).Start);
        Assert.False(TextFieldThemeDefaults.GetIsFocused(field));
    }

    [Theory]
    [InlineData(false, 100)]
    [InlineData(true, 20)]
    public void PositionUsesAnchorEdgesBeforeWindowMargins(bool rtl, int x)
    {
        var provider = new ExposedDropdownMenuPositionProvider();
        Assert.Equal(new PixelPoint(x, 40), provider.CalculatePosition(new(100, 8, 40, 32), new(320, 240), rtl, new(120, 60)));
        Assert.Equal(0, provider.TransformOrigin.Point.Y);
        Assert.Equal(new PixelPoint(200, 132), provider.CalculatePosition(new(280, 192, 40, 32), new(320, 240), false, new(120, 60)));
    }

    [AvaloniaFact]
    public void EditableAnchorRetainsInputFocus_ThenKeyboardNavigationEntersMenu()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true);
        var window = DialogTests.Show(box);
        var requests = new List<bool>(); box.ExpandedChangeRequested += (_, e) => { requests.Add(e.Expanded); box.IsExpanded = e.Expanded; };
        var point = field.TranslatePoint(new Point(60, 24), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Advance(clock, window);
        Assert.Equal([true], requests); Assert.True(menu.IsPresented); Assert.False(menu.IsPopupFocusable); Assert.True(field.IsFocused);
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, null); window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Single(requests);
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null); Advance(clock, window);
        Assert.True(menu.IsPopupFocusable); Assert.False(field.IsFocused);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null); Advance(clock, window);
        Assert.False(box.IsExpanded); Assert.False(menu.IsPresented); Assert.True(field.IsFocused);
    }

    [AvaloniaFact]
    public void RequestsAreControlled_AndDisablingAnchorKeepsTextEditable()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true); var window = DialogTests.Show(box);
        var requests = 0; box.ExpandedChangeRequested += (_, _) => requests++;
        field.Focus(); window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null); Advance(clock, window);
        Assert.Equal(1, requests); Assert.False(box.IsExpanded); Assert.False(menu.IsPresented);
        ExposedDropdownMenuBox.SetIsAnchorEnabled(field, false);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null); window.KeyTextInput("query");
        Assert.Equal(1, requests); Assert.Contains("query", field.Text);
        var peer = Assert.IsAssignableFrom<IExpandCollapseProvider>(ControlAutomationPeer.CreatePeerForElement(box));
        peer.Expand(); Assert.Equal(1, requests);
    }

    [AvaloniaFact]
    public void WidthAndHeightFollowAnchorWindowAndMatchOption_WithoutLosingExitAnimation()
    {
        using var clock = new MotionTestClockScope();
        var (box, _, menu) = Create(false);
        box.Width = 240; box.Height = 56;
        box.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left; box.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        box.Margin = new Thickness(40, 80, 0, 0);
        for (var i = 0; i < 8; i++) menu.Items.Add(new DropdownMenuItem { Content = new Border { Width = 40, Height = 16 } });
        var window = DialogTests.Show(box); box.IsExpanded = true; Advance(clock, window);
        Assert.Equal(240, menu.Presentation!.Bounds.Width);
        Assert.Equal(116, menu.Presentation.Bounds.Height); // 300 - 48 - (80 + 56)
        box.Width = 180; window.UpdateLayout(); Advance(clock, window);
        Assert.Equal(180, menu.Presentation.Bounds.Width);
        menu.MatchAnchorWidth = false; window.UpdateLayout(); Advance(clock, window);
        Assert.Equal(112, menu.Presentation.Bounds.Width);
        box.IsExpanded = false; Flush(window);
        Assert.True(menu.IsPresented); Advance(clock, window); Assert.False(menu.IsPresented);
        window.Close(); clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SecondaryAnchorConsumesInput_AndUsesEditableFocusPolicy()
    {
        using var clock = new MotionTestClockScope();
        var (box, field, menu) = Create(true);
        var secondary = new Button { Content = "Open", Width = 40, Height = 40 };
        ExposedDropdownMenuBox.SetAnchorType(secondary, ExposedDropdownMenuAnchorType.SecondaryEditable);
        box.Content = null;
        box.Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { field, secondary } };
        var window = DialogTests.Show(box); var clicks = 0; secondary.Click += (_, _) => clicks++;
        box.ExpandedChangeRequested += (_, e) => box.IsExpanded = e.Expanded;
        var point = secondary.TranslatePoint(new Point(20, 20), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Advance(clock, window);
        Assert.True(box.IsExpanded); Assert.False(menu.IsPopupFocusable); Assert.True(field.IsFocused);
        Assert.Equal(ExposedDropdownMenuAnchorType.SecondaryEditable, box.ActiveAnchorType); Assert.Equal(0, clicks);
    }

    private static void CloseMenuAndDialog(MotionTestClockScope clock, Window window, ExposedDropdownMenuBox box, AlertDialog? dialog)
    {
        box.IsExpanded = false;
        Advance(clock, window);
        if (dialog is not null)
        {
            dialog.IsOpen = false;
            Advance(clock, window);
        }
        window.Close();
    }

    private static (ExposedDropdownMenuBox Box, TextBox Field, ExposedDropdownMenu Menu) Create(bool editable)
    {
        var field = new TextBox { Width = 200, Height = 56, IsReadOnly = !editable };
        ExposedDropdownMenuBox.SetAnchorType(field, editable ? ExposedDropdownMenuAnchorType.PrimaryEditable : ExposedDropdownMenuAnchorType.PrimaryNotEditable);
        var menu = new ExposedDropdownMenu { Items = { new DropdownMenuItem { Content = new Border { Width = 40, Height = 16, Background = Brushes.Red } } } };
        return (new ExposedDropdownMenuBox { Content = field, Menu = menu, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Margin = new Thickness(40, 60, 0, 0) }, field, menu);
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    private static void Advance(MotionTestClockScope clock, Window window)
    { for (var i = 0; i < 80; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
}
