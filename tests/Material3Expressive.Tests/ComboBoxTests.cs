using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Xunit;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Styles;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class ComboBoxTests
{
    [AvaloniaTheory]
    [InlineData(ComboBoxMenuVariant.Baseline)]
    [InlineData(ComboBoxMenuVariant.Expressive)]
    public void OptionSourcePairsNativeHoverAndPressWithoutSelectingFromExternalFeedback(ComboBoxMenuVariant variant)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            MaterialComboBox.SetMenuVariant(box, variant);
            var row = new ComboBoxItem { Content = "Station" };
            var source = new MaterialInteractionSource();
            var events = new List<MaterialInteractionEvent>();
            source.Interaction += events.Add;
            MenuAppearance.SetInteractionSource(row, source);
            box.Items.Add("Airport");
            box.Items.Add(row);
            box.SelectedIndex = 0;
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var controller = MaterialInteraction.GetOrCreate(row);
            var external = new MaterialInteractionEvent.Press(new Point(10, 10));
            source.Emit(external);
            Assert.True(controller.Interaction.HasFlag(InteractionState.Pressed));
            source.Emit(new MaterialInteractionEvent.CancelPress(external));
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(box.IsDropDownOpen);
            var center = row.TranslatePoint(new Rect(row.Bounds.Size).Center, window)!.Value;
            window.MouseMove(center);
            var hover = Assert.Single(events.OfType<MaterialInteractionEvent.HoverEnter>());
            var replacement = new MaterialInteractionSource();
            MenuAppearance.SetInteractionSource(row, replacement);
            Assert.Same(hover, Assert.Single(events.OfType<MaterialInteractionEvent.HoverExit>()).Start);
            events.Clear();
            replacement.Interaction += events.Add;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Settle(clock, window);
            var press = Assert.Single(events.OfType<MaterialInteractionEvent.Press>());
            Assert.Same(press, Assert.Single(events.OfType<MaterialInteractionEvent.Release>()).Start);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(box.IsDropDownOpen);
            replacement.Emit(external);
            Assert.False(controller.Interaction.HasFlag(InteractionState.Pressed));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BaselineOptionKeepsIconsAtTheRowEdgesAndReleasesAbsentSlots(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            MaterialComboBox.SetMenuVariant(box, ComboBoxMenuVariant.Baseline);
            var row = new ComboBoxItem { Content = "Station" };
            var leading = new Border { Width = 10, Height = 18 };
            MenuAppearance.SetLeadingIcon(row, leading);
            MenuAppearance.SetTrailingContentTemplate(row,
                new FuncDataTemplate<object?>((_, _) => new Border { Width = 8, Height = 8 }));
            box.Items.Add(row);
            box.SelectedIndex = 0;
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var layout = row.GetVisualDescendants().OfType<DropdownMenuItemLayout>().Single();
            var slots = layout.Children.ToArray();
            Assert.Equal(24, slots[0].Bounds.Width);
            Assert.Equal(10, leading.Bounds.Width);
            Assert.Equal(24, slots[2].Bounds.Width);
            Assert.Equal(36, slots[1].Bounds.X);
            Assert.Equal(layout.Bounds.Width - 24, slots[2].Bounds.X);
            MenuAppearance.SetLeadingIcon(row, null);
            MenuAppearance.SetTrailingContentTemplate(row, null);
            window.UpdateLayout();
            Assert.False(slots[0].IsVisible);
            Assert.False(slots[2].IsVisible);
            Assert.Equal(0, slots[1].Bounds.X);
            Assert.Equal(layout.Bounds.Width, slots[1].Bounds.Width);
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(box.IsDropDownOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OptionSwapsRegularAndSelectedTemplatesAndCanOmitTheCheck()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            var row = new ComboBoxItem { Content = "Station" };
            box.Items.Add(row);
            box.Items.Add("Airport");
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var slot = row.GetVisualDescendants().OfType<DropdownMenuLeadingIcon>().Single();
            MenuAppearance.SetShowDefaultSelectionIndicator(row, false);
            window.UpdateLayout();
            Assert.False(slot.IsVisible);
            var regular = new Border { Width = 26, Height = 20 };
            MenuAppearance.SetLeadingIcon(row, regular);
            MenuAppearance.SetSelectedLeadingIconTemplate(row,
                new FuncDataTemplate<object?>((_, _) => new Border { Width = 32, Height = 20 }));
            window.UpdateLayout();
            Assert.True(slot.IsVisible);
            Assert.Equal(26, slot.Bounds.Width);
            Assert.Contains(regular, slot.GetVisualDescendants());
            box.SelectedIndex = 0;
            window.UpdateLayout();
            Assert.Equal(32, slot.Bounds.Width);
            Assert.Equal(1, slot.Opacity);
            Assert.DoesNotContain(regular, slot.GetVisualDescendants());
            MenuAppearance.SetSelectedLeadingIconTemplate(row, null);
            window.UpdateLayout();
            Assert.Contains(regular, slot.GetVisualDescendants());
            MenuAppearance.SetLeadingIcon(row, null);
            window.UpdateLayout();
            Assert.False(slot.IsVisible);
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(box.IsDropDownOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupportingAndTrailingSlotsBelongToOpenOptionAndRespondToTemplateOnlyContent(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var row = new ComboBoxItem { Content = "Station" };
            box.Items.Add(row);
            box.Items.Add("Airport");
            box.SelectedIndex = 0;
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var chrome = row.GetVisualDescendants().OfType<MenuItemChrome>().Single();
            var originalHeight = row.Bounds.Height;
            var support = new Border { Width = 92, Height = 32 };
            MenuAppearance.SetSupportingText(row, support);
            MenuAppearance.SetTrailingContentTemplate(row,
                new FuncDataTemplate<object?>((_, _) => new Border { Width = 8, Height = 8 }));
            window.UpdateLayout();
            var tail = row.GetVisualDescendants().OfType<DropdownMenuSlotPresenter>().Single(p => p.Name == "PART_TrailingContentPresenter");
            Assert.True(tail.IsVisible);
            Assert.Equal(20, tail.Bounds.Width);
            Assert.Equal(8, tail.Child!.Bounds.Width);
            Assert.Equal(new Thickness(4, 2), chrome.Margin);
            Assert.Contains(row, support.GetVisualAncestors());
            var column = support.GetVisualAncestors().OfType<StackPanel>().First();
            Assert.Equal(column.DesiredSize, column.Bounds.Size);
            Assert.True(row.Bounds.Height > originalHeight);
            Assert.Equal(0, box.SelectedIndex);
            MenuAppearance.SetSupportingText(row, null);
            MenuAppearance.SetTrailingContentTemplate(row, null);
            window.UpdateLayout();
            Assert.Equal(new Thickness(4, 0), chrome.Margin);
            Assert.False(tail.IsVisible);
            Assert.Equal(originalHeight, row.Bounds.Height);
            Assert.True(box.IsDropDownOpen);
            Assert.Equal("Station", row.Content);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuOptionFollowsSelectedShapeMutationAndReopening(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var item = new ComboBoxItem { Content = "First" };
            var selectedShape = new CutCornerShape(14);
            MenuAppearance.SetShape(item, new RoundedCornerShape(3));
            MenuAppearance.SetSelectedShape(item, selectedShape);
            box.Items.Add(item);
            box.Items.Add("Second");
            box.IsDropDownOpen = true;
            Settle(clock, window);
            MaterialSurface Surface() => item.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new CornerRadius(3), Surface().EffectiveCornerRadius);
            box.SelectedIndex = 0;
            Settle(clock, window);
            Assert.IsType<CutCornerShape>(Surface().Shape);
            Assert.False(Surface().ContainerGeometry!.FillContains(new Point(1, 1)));
            selectedShape.TopStart = new(0, RelativeUnit.Absolute);
            selectedShape.TopEnd = new(0, RelativeUnit.Absolute);
            Settle(clock, window);
            Assert.True(Surface().ContainerGeometry!.FillContains(new Point(1, 1)));
            box.IsDropDownOpen = false;
            Settle(clock, window);
            MenuAppearance.SetSelectedShape(item, null);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.True(item.IsSelected);
            Assert.Null(Surface().Shape);
            Assert.NotEqual(new CornerRadius(3), Surface().EffectiveCornerRadius);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomLabelReadsLiveSpatialProgressAndOtherSlotsKeepTheirOwnScope(bool editable)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.IsEditable = editable;
            MaterialComboBox.SetLabel(box, "Label");
            Border? nested = null;
            MaterialComboBox.SetLabelTemplate(box, new FuncDataTemplate<string>((_, _) =>
                new Border { Child = nested = new Border { Width = 24, Height = 12 } }));
            var supporting = new Border();
            MaterialComboBox.SetSupportingText(box, supporting);
            var other = new Button();
            ((StackPanel)window.Content!).Children.Add(other);
            window.UpdateLayout();
            other.Focus();
            Settle(clock, window);
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            Assert.NotNull(nested);
            Assert.Equal(0, MaterialTextField.GetLabelMinimizedProgress(nested));
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(supporting));
            box.Focus();
            clock.SendFrame(clock.Now);
            for (var i = 0; i < 3; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.InRange(field.LabelProgress, .001f, .999f);
            Assert.Equal(field.LabelProgress, MaterialTextField.GetLabelMinimizedProgress(nested));
            box.IsEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, MaterialTextField.GetLabelMinimizedProgress(nested));
            box.IsEnabled = true;
            other.Focus();
            Settle(clock, window);
            Assert.Equal(0, MaterialTextField.GetLabelMinimizedProgress(nested));
            MaterialComboBox.SetAlwaysMinimizeLabel(box, true);
            Settle(clock, window);
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(nested));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrailingContentReplacesTheRotatingArrowAndKeepsNativeMenuInput(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            box.Items.Add("First");
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var slot = field.Children.OfType<Panel>().Single(p => p.Name == "Trailing");
            var arrow = slot.Children.OfType<Viewbox>().Single();
            var editor = field.Children.OfType<ComboBoxInputHost>().Single();
            Assert.Equal(48, slot.Bounds.Width);
            var defaultWidth = editor.Bounds.Width;
            MaterialComboBox.SetShowDropDownArrow(box, false);
            window.UpdateLayout();
            Assert.False(slot.IsVisible);
            Assert.Equal(defaultWidth + 48, editor.Bounds.Width);
            var icon = new Border { Width = 72, Height = 18, Background = Brushes.Black };
            MaterialComboBox.SetTrailingIcon(box, icon);
            window.UpdateLayout();
            Assert.True(slot.IsVisible);
            Assert.False(arrow.IsVisible);
            Assert.Equal(72, slot.Bounds.Width);
            Assert.Equal(defaultWidth - 24, editor.Bounds.Width);
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame();
            var center = icon.TranslatePoint(new Point(36, 9), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Settle(clock, window);
            Assert.True(box.IsDropDownOpen);
            Assert.Null(icon.RenderTransform);
            box.IsDropDownOpen = false;
            Settle(clock, window);
            MaterialComboBox.SetTrailingIcon(box, null);
            MaterialComboBox.SetTrailingIconTemplate(box, new FuncDataTemplate<object?>((_, _) => new Border { Width = 12 }));
            window.UpdateLayout();
            Assert.True(slot.IsVisible);
            Assert.False(arrow.IsVisible);
            Assert.Equal(48, slot.Bounds.Width);
            MaterialComboBox.SetTrailingIconTemplate(box, null);
            MaterialComboBox.SetShowDropDownArrow(box, true);
            window.UpdateLayout();
            Assert.True(arrow.IsVisible);
            Assert.Equal(defaultWidth, editor.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void FieldShapeFollowsSizeDirectionAndMutationWithoutClippingTheEditor(bool outlined, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.IsEditable = true;
            box.Theme = (ControlTheme)window.FindResource(outlined ? "MaterialOutlinedComboBoxTheme" : "MaterialFilledComboBoxTheme")!;
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            box.Items.Add("First");
            MaterialComboBox.SetLabel(box, "Title");
            MaterialComboBox.SetAlwaysMinimizeLabel(box, true);
            window.UpdateLayout();
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var editor = field.Children.OfType<ComboBoxInputHost>().Single();
            var decoration = field.Children.OfType<TextFieldDecoration>().Single();
            var outline = decoration.GetVisualChildren().OfType<SurfaceOutline>().Single();
            var before = editor.Bounds;
            var shape = new CutCornerShape { TopStart = new(.5, RelativeUnit.Relative) };
            MaterialComboBox.SetShape(box, shape);
            window.UpdateLayout();
            Assert.Equal(before, editor.Bounds);
            Assert.Null(editor.Clip);
            Assert.Equal(outlined, outline.IsVisible);
            Assert.False(outline.ShapePath!.FillContains(new Point(1, 1)));
            Assert.True(outline.ShapePath.FillContains(new Point(field.Bounds.Width - 1, 1)));
            var path = outline.ShapePath;
            box.Height = 90;
            window.UpdateLayout();
            Assert.NotSame(path, outline.ShapePath);
            shape.TopStart = new(0, RelativeUnit.Absolute);
            Assert.Null(outline.ShapePath);
            var next = new CutCornerShape(12);
            MaterialComboBox.SetShape(box, next);
            Assert.NotNull(outline.ShapePath);
            box.SelectedIndex = 0;
            Assert.Equal("First", box.Text);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.NotNull(box.ContainerFromIndex(0));
            box.IsDropDownOpen = false;
            MaterialComboBox.SetShape(box, null);
            Assert.Null(outline.ShapePath);
            Assert.Equal(box.CornerRadius, outline.CornerRadius);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AffixesFollowSelectionOrEditableTextAndReleaseTheirWidth(bool editable, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.IsEditable = editable;
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            box.Items.Add("1");
            MaterialComboBox.SetLabel(box, "Amount");
            MaterialTextField.SetPrefix(box, new Border { Width = 20, Height = 12 });
            MaterialTextField.SetSuffix(box, new Border { Width = 30, Height = 14 });
            var other = new Button();
            ((StackPanel)window.Content!).Children.Add(other);
            window.UpdateLayout();
            other.Focus();
            Settle(clock, window);
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var prefix = field.Children.OfType<ContentPresenter>().Single(p => p.Name == "Prefix");
            var suffix = field.Children.OfType<ContentPresenter>().Single(p => p.Name == "Suffix");
            var editor = field.Children.OfType<ComboBoxInputHost>().Single();
            Assert.False(prefix.IsVisible);
            Assert.False(suffix.IsVisible);
            var available = editor.Bounds.Width;
            if (editable) box.Text = "17"; else box.SelectedIndex = 0;
            Settle(clock, window);
            Assert.Equal(1, prefix.Opacity);
            Assert.True(prefix.IsVisible && suffix.IsVisible);
            Assert.Equal(available - prefix.Bounds.Width - suffix.Bounds.Width, editor.Bounds.Width);
            Assert.Equal(0, editor.Padding.Left);
            Assert.Equal(0, editor.Padding.Right);
            Assert.Equal(2, prefix.Padding.Right);
            Assert.Equal(2, suffix.Padding.Left);
            var a = prefix.TranslatePoint(default, window)!.Value.X;
            var b = suffix.TranslatePoint(default, window)!.Value.X;
            Assert.True(rtl ? a > b : a < b);
            MaterialTextField.SetPrefix(box, null);
            window.UpdateLayout();
            Assert.False(prefix.IsVisible);
            Assert.True(suffix.IsVisible);
            Assert.True(editor.Padding.Left > 0);
            MaterialTextField.SetSuffix(box, null);
            window.UpdateLayout();
            Assert.Equal(available, editor.Bounds.Width);
            Assert.True(editor.Padding.Right >= 0);
            Assert.Equal(editable ? "17" : "1", editable ? box.Text : box.SelectedItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AffixesReverseInFlightAndNewTemplatesUseTheCurrentPhase()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            MaterialComboBox.SetLabel(box, "Amount");
            MaterialTextField.SetSuffix(box, "kg");
            var other = new Button();
            ((StackPanel)window.Content!).Children.Add(other);
            window.UpdateLayout();
            other.Focus();
            Settle(clock, window);
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var suffix = field.Children.OfType<ContentPresenter>().Single(p => p.Name == "Suffix");
            box.Focus();
            clock.SendFrame(clock.Now);
            for (var i = 0; i < 3; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.InRange(suffix.Opacity, .001, .999);
            other.Focus();
            Settle(clock, window);
            Assert.False(suffix.IsVisible);
            box.Focus();
            clock.SendFrame(clock.Now);
            for (var i = 0; i < 3; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(suffix.IsVisible);
            box.IsEnabled = false;
            window.UpdateLayout();
            Assert.False(suffix.IsVisible);
            box.IsEnabled = true;
            MaterialTextField.SetSuffix(box, null);
            box.Focus();
            Settle(clock, window);
            MaterialTextField.SetPrefixTemplate(box, new FuncDataTemplate<object?>((_, _) => new Border { Width = 13 }));
            window.UpdateLayout();
            var prefix = field.Children.OfType<ContentPresenter>().Single(p => p.Name == "Prefix");
            Assert.True(prefix.IsVisible);
            Assert.Equal(1, prefix.Opacity);
            Assert.IsType<Border>(prefix.Child);
            MaterialTextField.SetPrefixTemplate(box, null);
            window.UpdateLayout();
            Assert.False(prefix.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("MaterialFilledComboBoxTheme", false)]
    [InlineData("MaterialOutlinedComboBoxTheme", false)]
    [InlineData("MaterialFilledComboBoxTheme", true)]
    [InlineData("MaterialOutlinedComboBoxTheme", true)]
    public void LabelEndpointsRespondToFocusAlignmentAndAlwaysMinimized(string theme, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.Theme = (ControlTheme)window.FindResource(theme)!;
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var marker = new Border { Width = 32, Height = 12 };
            MaterialComboBox.SetLabel(box, marker);
            MaterialComboBox.SetLeadingIcon(box, new Border { Width = 24, Height = 24 });
            MaterialComboBox.SetExpandedLabelAlignment(box, TextFieldLabelAlignment.Center);
            MaterialComboBox.SetMinimizedLabelAlignment(box, TextFieldLabelAlignment.End);
            box.PlaceholderText = "Choose";
            var other = new Button { Content = "Other" };
            ((StackPanel)window.Content!).Children.Add(other);
            window.UpdateLayout();
            other.Focus();
            Settle(clock, window);
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var placeholder = field.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "Placeholder");
            double X() => marker.TranslatePoint(new Point(marker.Bounds.Width / 2, marker.Bounds.Height / 2), window)!.Value.X;
            var expanded = X();
            Assert.Equal(0, field.LabelProgress);
            Assert.False(placeholder.IsVisible);
            box.Focus();
            Settle(clock, window);
            var minimized = X();
            Assert.Equal(1, field.LabelProgress);
            Assert.True(rtl ? minimized < expanded : minimized > expanded);
            other.Focus();
            Settle(clock, window);
            Assert.Equal(expanded, X());
            MaterialComboBox.SetAlwaysMinimizeLabel(box, true);
            Settle(clock, window);
            Assert.Equal(minimized, X());
            Assert.True(placeholder.IsVisible);
            MaterialComboBox.SetMinimizedLabelAlignment(box, TextFieldLabelAlignment.Start);
            window.UpdateLayout();
            Assert.True(rtl ? X() > expanded : X() < expanded);
            MaterialComboBox.SetLabelPosition(box, TextFieldLabelPosition.Above);
            MaterialComboBox.SetAlwaysMinimizeLabel(box, false);
            Settle(clock, window);
            Assert.Equal(1, field.LabelProgress);
            Assert.True(placeholder.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("MaterialFilledComboBoxTheme")]
    [InlineData("MaterialOutlinedComboBoxTheme")]
    public void OpenMenuKeepsFocusedColorsAndErrorDisabledPrecedence(string theme)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.Theme = (ControlTheme)window.FindResource(theme)!;
            MaterialComboBox.SetLabel(box, "Choice");
            box.Items.Add("First");
            var other = new Button { Content = "Other" };
            ((StackPanel)window.Content!).Children.Add(other);
            window.UpdateLayout(); other.Focus(); Settle(clock, window);
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            var unfocused = Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color;
            box.Focus(); Settle(clock, window);
            var focused = Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color;
            Assert.NotEqual(unfocused, focused);
            box.IsDropDownOpen = true; Settle(clock, window);
            Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0)).Focus(); Settle(clock, window);
            Assert.False(box.IsFocused);
            Assert.Equal(focused, Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color);
            MaterialComboBox.SetIsError(box, true); Settle(clock, window);
            Assert.Equal((Color)window.FindResource(Material3Expressive.Tokens.MaterialTokens.Sys.Color.Error)!,
                Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color);
            box.IsEnabled = false; Settle(clock, window);
            Assert.Equal(97, Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color.A);
            box.IsDropDownOpen = false; box.IsEnabled = true; MaterialComboBox.SetIsError(box, false);
            other.Focus(); Settle(clock, window);
            Assert.Equal(unfocused, Assert.IsAssignableFrom<ISolidColorBrush>(field.LabelBrush).Color);
            var arrow = box.GetVisualDescendants().OfType<Viewbox>().Single(control => control.Name == "DropDownArrow");
            Assert.Equal(0, Assert.IsType<RotateTransform>(arrow.RenderTransform).Angle);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionIcon_ReversesAndRestoresOpacityContributionOnDetach(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            box.Items.Add("First"); box.Items.Add("Second");
            box.IsDropDownOpen = true; window.UpdateLayout();
            var item = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0));
            var icon = item.GetVisualDescendants().OfType<DropdownMenuLeadingIcon>().Single();
            icon.Opacity = .37; // Keep a caller's value under the animation contribution.
            Assert.Equal(0, icon.Opacity);
            Assert.IsType<DropdownMenuSlotPresenter>(icon.Child);
            Assert.Empty(icon.GetVisualDescendants().OfType<MaterialSymbol>());
            box.SelectedIndex = 0; Advance(64);
            Assert.True(box.IsDropDownOpen); Assert.True(item.IsSelected);
            Assert.InRange(icon.Bounds.Width, .01, 19.99); Assert.InRange(icon.Opacity, .01, .99);
            box.SelectedIndex = 1; Advance(32);
            box.SelectedIndex = 0; Advance(800);
            Assert.Equal(20, icon.Bounds.Width); Assert.Equal(1, icon.Opacity);
            Assert.Contains(icon.GetVisualDescendants(), child => child is Viewbox { Name: "PART_Check" });
            box.IsDropDownOpen = false;
            Assert.Equal(1, icon.Opacity); // The item remains attached throughout the menu exit.
            Advance(800);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(.37, icon.Opacity);
            box.IsDropDownOpen = true; window.UpdateLayout();
            // Virtualization can recycle a different container when the popup reopens.
            item = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0));
            icon = item.GetVisualDescendants().OfType<DropdownMenuLeadingIcon>().Single();
            icon.Opacity = .37;
            Assert.Equal(1, icon.Opacity); Assert.Equal(20, icon.Bounds.Width);
            box.SelectedIndex = 1; Advance(800);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(item.IsSelected);
            Assert.Equal(0, icon.Opacity); Assert.Equal(0, icon.Bounds.Width);
            var chrome = item.GetVisualDescendants().OfType<MenuItemChrome>().Single();
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(item.Background).Color,
                Assert.IsAssignableFrom<ISolidColorBrush>(chrome.PaintedBrush).Color);
            window.Close(); Advance(16);
            Assert.Equal(.37, icon.Opacity);
            Assert.Equal(0, window.MotionRoot.Diagnostics.ActiveChildCount);
            Assert.Equal(0, window.MotionRoot.Diagnostics.ActiveTaskCount);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        void Advance(int ms)
        {
            for (var t = 0; t < ms; t += 16) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
        }
    }

    [AvaloniaFact]
    public void ImplicitThemeIsFilledAndOutlinedThemeCutsTheLabel()
    {
        var window = Show(out var filled);
        try
        {
            var filledTheme = (ControlTheme)window.FindResource("MaterialFilledComboBoxTheme")!;
            var implicitTheme = (ControlTheme)window.FindResource(typeof(ComboBox))!;
            Assert.Same(filledTheme, implicitTheme.BasedOn);
            Assert.False(MaterialComboBox.GetOutlined(filled));
            Assert.Equal(TextFieldLabelPosition.Inside, MaterialComboBox.GetLabelPosition(filled));

            var outlined = new ComboBox { Theme = (ControlTheme)window.FindResource("MaterialOutlinedComboBoxTheme")! };
            ((StackPanel)window.Content!).Children.Add(outlined);
            window.UpdateLayout();
            Assert.True(MaterialComboBox.GetOutlined(outlined));
            Assert.Equal(TextFieldLabelPosition.Cutout, MaterialComboBox.GetLabelPosition(outlined));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(40, 120)]
    [InlineData(400, 288)]
    public void MenuCanSwitchBetweenAnchorAndIntrinsicWidthWhileOpen(int itemWidth, int expectedIntrinsicWidth)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.Width = 200;
            box.Items.Add(new Border { Width = itemWidth, Height = 12 });
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var popup = box.GetVisualDescendants().OfType<Popup>().Single();
            Assert.Equal(200, popup.Child!.Bounds.Width);
            MaterialComboBox.SetMatchAnchorWidth(box, false);
            Settle(clock, window);
            Assert.Equal(expectedIntrinsicWidth, popup.Child.Bounds.Width);
            box.Width = 360;
            MaterialComboBox.SetMatchAnchorWidth(box, true);
            Settle(clock, window);
            Assert.Equal(360, popup.Child.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuTracksWindowInsetsWhileKeepingLiveWidthAndHeightBindings(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            box.Width = 360;
            box.MaxDropDownHeight = 100;
            MaterialComboBox.SetSupportingText(box, "Details");
            for (var i = 0; i < 6; i++) box.Items.Add($"Item {i}");
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(70, 4, 50, 8));
            box.Focus();
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var menu = box.GetVisualDescendants().OfType<Popup>().Single().Child!;
            Assert.Equal(new Size(300, 100), menu.Bounds.Size);
            Assert.Equal(70, menu.PhysicalOriginIn(window)!.Value.X);
            Assert.Equal(box.PhysicalOriginIn(window)!.Value.Y + box.Bounds.Height, menu.PhysicalOriginIn(window)!.Value.Y);
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(80, 4, 40, 8));
            Settle(clock, window);
            Assert.Equal(80, menu.PhysicalOriginIn(window)!.Value.X);
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(80, 10, 40, 190));
            Settle(clock, window);
            Assert.Equal(new Size(300, 80), menu.Bounds.Size);
            Assert.Equal(10, menu.PhysicalOriginIn(window)!.Value.Y);
            MaterialComboBox.SetUsePlatformInsets(box, false);
            Settle(clock, window);
            Assert.Equal(new Size(360, 100), menu.Bounds.Size);
            box.Width = 240;
            box.MaxDropDownHeight = 88;
            Settle(clock, window);
            Assert.Equal(new Size(240, 88), menu.Bounds.Size);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            Settle(clock, window);
            Assert.False(box.IsDropDownOpen);
            MaterialComboBox.SetUsePlatformInsets(box, true);
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(120, 0, 100, 0));
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.Equal(new Size(200, 88), menu.Bounds.Size);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LongMenuTracksAnchorAndWindowAndRespectsExplicitHeightLimit()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            window.Height = 520;
            box.Height = 64;
            for (var i = 0; i < 18; i++) box.Items.Add($"Item {i}");
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var menu = box.GetVisualDescendants().OfType<Popup>().Single().Child!;
            Assert.Equal(384, menu.Bounds.Height);
            var panel = (StackPanel)window.Content!;
            panel.Margin = new Thickness(24, 210, 24, 0);
            Settle(clock, window);
            Assert.Equal(198, menu.Bounds.Height);
            box.MaxDropDownHeight = 120;
            Settle(clock, window);
            Assert.Equal(120, menu.Bounds.Height);
            var scroll = menu.GetVisualDescendants().OfType<ScrollViewer>().Single();
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
            scroll.ScrollToEnd();
            Settle(clock, window);
            Assert.True(scroll.Offset.Y > 0);
            Assert.NotNull(box.ContainerFromIndex(box.ItemCount - 1));
            Assert.Equal(new CornerRadius(4, 4, 12, 12), ShapeAt(box, box.ItemCount - 1));

            box.IsDropDownOpen = false;
            window.Height = 400;
            box.ClearValue(ComboBox.MaxDropDownHeightProperty);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.Equal(162, menu.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionRequestsAnAnimatedCloseAndReopenRetainsThePopup(bool editable)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.IsEditable = editable;
            box.Items.Add("First");
            box.Items.Add("Second");
            var closed = 0;
            box.DropDownClosed += (_, _) => closed++;
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var popup = box.GetVisualDescendants().OfType<Popup>().Single();
            var layer = popup.Child!;
            var parent = layer.GetVisualParent()!;
            Assert.True(RenderOptions.GetRequiresFullOpacityHandling(parent));
            var item = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(1));
            var point = item.TranslatePoint(new Point(30, item.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(box.IsDropDownOpen);
            Assert.True(popup.IsOpen);
            Assert.Equal(0, closed);
            for (var i = 0; i < 4; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.InRange(layer.Opacity, .001, .999);
            Assert.InRange(Assert.IsType<ScaleTransform>(layer.RenderTransform).ScaleX, .8, .999);
            var other = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0));
            var exiting = other.TranslatePoint(new Rect(other.Bounds.Size).Center, window)!.Value;
            window.MouseDown(exiting, MouseButton.Left);
            window.MouseUp(exiting, MouseButton.Left);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(box.IsDropDownOpen);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.True(popup.IsOpen);
            Assert.True(popup.IsHitTestVisible);
            Assert.Equal(1, layer.Opacity);
            Assert.Equal(0, closed);
            box.IsDropDownOpen = false;
            Settle(clock, window);
            Dispatcher.UIThread.RunJobs();
            Assert.False(popup.IsOpen);
            Assert.Equal(1, closed);
            Assert.Null(RenderOptions.GetRequiresFullOpacityHandling(parent));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("escape")]
    [InlineData("outside")]
    [InlineData("popup-property")]
    public void DismissalUsesOneExitAndRemovingAnchorDuringExitReleasesTheHost(string action)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.Items.Add("First");
            box.Focus();
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var popup = box.GetVisualDescendants().OfType<Popup>().Single();
            var closed = 0;
            box.DropDownClosed += (_, _) => closed++;
            switch (action)
            {
                case "escape":
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
                    window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
                    break;
                case "outside":
                    window.MouseDown(new Point(2, 2), MouseButton.Left);
                    window.MouseUp(new Point(2, 2), MouseButton.Left);
                    break;
                default: popup.IsOpen = false; break;
            }
            Assert.False(box.IsDropDownOpen);
            Assert.True(popup.IsOpen);
            Assert.Equal(0, closed);
            window.Content = null;
            Settle(clock, window);
            Dispatcher.UIThread.RunJobs();
            Assert.False(popup.IsOpen);
            Assert.False(popup.Child!.IsAttachedToVisualTree());
            Assert.Equal(1, closed);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenMenuTracksItsOwnSurfaceAndRestoresThemeDefaults(bool outlined)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.Theme = (ControlTheme)window.FindResource(outlined ? "MaterialOutlinedComboBoxTheme" : "MaterialFilledComboBoxTheme")!;
            box.Items.Add("One");
            box.IsDropDownOpen = true;
            Settle(clock, window);
            var popup = box.GetVisualDescendants().OfType<Popup>().Single();
            MaterialSurface Surface() => popup.Child!.GetVisualDescendants().OfType<MaterialSurface>().Single(s => s.Name == "PART_MenuSurface");
            var surface = Surface();
            var defaultBrush = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background).Color;
            var defaultShadow = surface.ShadowElevation;
            var size = surface.Bounds.Size;
            var shape = new CutCornerShape(12);
            MaterialComboBox.SetMenuShape(box, shape);
            MaterialComboBox.SetMenuBackground(box, Brushes.Coral);
            MaterialComboBox.SetMenuBorderBrush(box, Brushes.Blue);
            MaterialComboBox.SetMenuBorderThickness(box, new Thickness(2));
            MaterialComboBox.SetMenuTonalElevation(box, 4);
            MaterialComboBox.SetMenuShadowElevation(box, 9);
            window.UpdateLayout();
            Assert.Same(shape, surface.Shape);
            Assert.Same(Brushes.Coral, surface.Background);
            Assert.Same(Brushes.Blue, surface.BorderBrush);
            Assert.Equal(new Thickness(2), surface.BorderThickness);
            Assert.Equal(4, surface.TonalElevation);
            Assert.Equal(9, surface.ShadowElevation);
            Assert.Equal(size, surface.Bounds.Size);
            Assert.Null(MaterialComboBox.GetShape(box));

            box.IsDropDownOpen = false;
            Settle(clock, window);
            box.ClearValue(MaterialComboBox.MenuShapeProperty);
            box.ClearValue(MaterialComboBox.MenuBackgroundProperty);
            box.ClearValue(MaterialComboBox.MenuShadowElevationProperty);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.Null(Surface().Shape);
            Assert.Equal(defaultBrush, Assert.IsAssignableFrom<ISolidColorBrush>(Surface().Background).Color);
            Assert.Equal(defaultShadow, Surface().ShadowElevation);
            Assert.Equal(4, Surface().TonalElevation);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BaselineMenuSwitchesRealizedRowsAndKeepsNativeSelection(bool editable, bool explicitItems)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.IsEditable = editable;
            foreach (var title in new[] { "First", "Second" })
                box.Items.Add(explicitItems ? new ComboBoxItem { Content = title } : title);
            box.SelectedIndex = 0;
            box.IsDropDownOpen = true;
            Settle(clock, window);
            ComboBoxItem Row(int index) => Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(index));
            Assert.Contains(Row(0).GetVisualDescendants(), c => c is DropdownMenuLeadingIcon);
            MaterialComboBox.SetMenuVariant(box, ComboBoxMenuVariant.Baseline);
            Settle(clock, window);
            Assert.True(box.IsDropDownOpen);
            Assert.Equal(0, box.SelectedIndex);
            Assert.DoesNotContain(Row(0).GetVisualDescendants(), c => c is DropdownMenuLeadingIcon);
            Assert.Equal(48, Row(0).Bounds.Height);
            var point = Row(1).TranslatePoint(new Rect(Row(1).Bounds.Size).Center, window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Settle(clock, window);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(box.IsDropDownOpen);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            Settle(clock, window);
            Assert.False(box.IsDropDownOpen);
            box.ClearValue(MaterialComboBox.MenuVariantProperty);
            box.IsDropDownOpen = true;
            Settle(clock, window);
            Assert.Contains(Row(1).GetVisualDescendants(), c => c is DropdownMenuLeadingIcon);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenExpressiveMenuTracksInheritedPaletteSpacingAndExplicitOverrides(bool explicitItems)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            if (explicitItems) { box.Items.Add(new ComboBoxItem { Content = "One" }); box.Items.Add(new ComboBoxItem { Content = "Two" }); }
            else box.ItemsSource = new[] { "One", "Two" };
            box.SelectedIndex = 0; box.IsDropDownOpen = true;
            Settle(clock, window);
            var selected = (ComboBoxItem)box.ContainerFromIndex(0)!;
            var other = (ComboBoxItem)box.ContainerFromIndex(1)!;
            var popup = box.GetVisualDescendants().OfType<Popup>().Single();
            var surface = popup.Child!.GetVisualDescendants().OfType<MaterialSurface>().Single(x => x.Name == "PART_MenuSurface");
            var layout = selected.GetVisualDescendants().OfType<NativeMenuRow>().Single();
            Color Expected(MaterialTokenKey key)
            {
                Assert.True(TokenResolver.TryResolve(window, key, window.ActualThemeVariant, out var value));
                return Assert.IsType<Color>(value);
            }
            Color Brush(IBrush? value) => Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
            Assert.Equal(8, layout.Spacing);
            MenuAppearance.SetColorStyle(box, MenuColorStyle.Vibrant);
            box.Resources[Comp.ComboBox.ItemLeadingSpacing] = 12d;
            Settle(clock, window);
            Assert.Equal(12, layout.Spacing);
            Assert.Equal(Expected(Comp.Menu.VibrantContainer), Brush(surface.Background));
            Assert.Equal(Expected(Comp.Menu.VibrantSelectedContainer), Brush(selected.Background));
            Assert.Equal(Expected(Comp.Menu.VibrantText), Brush(other.Foreground));
            other.IsEnabled = false;
            Assert.Equal(Expected(Comp.Menu.VibrantDisabledContent), Brush(other.Foreground));
            MenuAppearance.SetColorStyle(other, MenuColorStyle.Standard);
            Assert.Equal(Expected(Comp.Menu.DisabledText), Brush(other.Foreground));
            MaterialComboBox.SetMenuBackground(box, Brushes.Coral);
            MenuAppearance.SetColorStyle(box, MenuColorStyle.Standard);
            Settle(clock, window);
            Assert.Equal(Colors.Coral, Brush(surface.Background));
            Assert.Equal(Expected(Comp.Menu.StandardSelectedContainer), Brush(selected.Background));
            MaterialComboBox.SetMenuVariant(box, ComboBoxMenuVariant.Baseline);
            MenuAppearance.SetColorStyle(box, MenuColorStyle.Vibrant);
            box.ClearValue(MaterialComboBox.MenuBackgroundProperty);
            Settle(clock, window);
            Assert.Equal(Expected(Comp.Menu.BaselineContainer), Brush(surface.Background));
            Assert.DoesNotContain(selected.GetVisualDescendants(), c => c is DropdownMenuLeadingIcon);
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(box.IsDropDownOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitRowArrangementChangesInPlaceAndClearsToMenuSpacing(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var row = new ComboBoxItem { Content = "Item" };
            box.Width = 240; box.Items.Add(row); box.SelectedIndex = 0;
            box.IsDropDownOpen = true; Settle(clock, window);
            var layout = row.GetVisualDescendants().OfType<NativeMenuRow>().Single();
            var icon = layout.Children[0]; var label = layout.Children[1];
            var plainX = label.Bounds.X;
            MenuAppearance.SetHorizontalArrangement(row, MaterialHorizontalArrangement.SpaceBetween);
            window.UpdateLayout();
            Assert.Equal(0, icon.Bounds.X, 2);
            Assert.Equal(layout.Bounds.Width, label.Bounds.Right, 2);
            Assert.True(label.Bounds.X > plainX);
            MenuAppearance.SetHorizontalArrangement(row, MaterialHorizontalArrangement.SpacedBy(-4, Avalonia.Layout.HorizontalAlignment.Center));
            window.UpdateLayout();
            Assert.Equal(icon.Bounds.Right - 4, label.Bounds.X, 2);
            row.ClearValue(MenuAppearance.HorizontalArrangementProperty);
            window.UpdateLayout();
            Assert.Equal(plainX, label.Bounds.X, 2);
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(box.IsDropDownOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OpenMenuUsesOverlayAndAssignsSingleGroupShapes()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        box.Items.Add("One");
        window.UpdateLayout();
        try
        {
            var popup = box.GetVisualDescendants().OfType<Popup>().Single(p => p.Name == "PART_Popup");
            Assert.True(popup.ShouldUseOverlayLayer);
            Assert.False(popup.WindowManagerAddShadowHint);
            box.IsDropDownOpen = true;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Contains(popup.Styles.OfType<Style>(), style =>
                style.Setters.OfType<Setter>().Any(setter => setter.Property == Visual.ClipToBoundsProperty && Equals(setter.Value, false)));
            var only = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0));
            Assert.Null(MaterialComboBox.GetItemShapes(only)!.Shape);

            box.Items.Add("Two");
            box.Items.Add("Three");
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Equal(new CornerRadius(12, 12, 4, 4), ShapeAt(box, 0));
            Assert.Null(ShapeAt(box, 1));
            Assert.Equal(new CornerRadius(4, 4, 12, 12), ShapeAt(box, 2));
            var arrow = box.GetVisualDescendants().OfType<Viewbox>().Single(symbol => symbol.Name == "DropDownArrow");
            Assert.Equal(180, Assert.IsType<RotateTransform>(arrow.RenderTransform).Angle);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MenuTracksGroupEndsAcrossInsertionRemovalAndDetachedReopen()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        try
        {
            // Keep the complete group within view even after inserting a fourth row.
            window.Height = 520;
            box.Items.Add("One");
            box.Items.Add("Two");
            box.Items.Add("Three");
            box.IsDropDownOpen = true;
            VerifyShapes();
            box.Items.Insert(0, "Head");
            VerifyShapes();
            box.Items.RemoveAt(box.ItemCount - 1);
            VerifyShapes();
            box.Items.RemoveAt(0);
            VerifyShapes();
            box.IsDropDownOpen = false;
            Settle(clock, window);
            box.Items.RemoveAt(0);
            box.IsDropDownOpen = true;
            VerifyShapes();
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }

        void VerifyShapes()
        {
            Settle(clock, window);
            Assert.True(box.IsDropDownOpen);
            for (var i = 0; i < box.ItemCount; i++)
                Assert.Equal(MenuDefaults.ItemShape(i, box.ItemCount).Shape, ShapeAt(box, i));
        }
    }

    [AvaloniaFact]
    public void EmptySelectionDoesNotMaterializeTheItemTemplate()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        box.ItemTemplate = new FuncDataTemplate<string>((_, _) => new Border { Width = 48, Height = 16 });
        box.Items.Add("One");
        box.Items.Add("Two");
        window.UpdateLayout();
        try
        {
            Assert.Empty(SelectionMarkers(window));
            box.IsDropDownOpen = true;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Empty(SelectionMarkers(window));
            Assert.Equal(2, MenuMarkers(window).Count());
            box.SelectedIndex = 0;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Single(SelectionMarkers(window));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SelectingWhileOpenDoesNotDropTheLabelToTheCenter()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        MaterialComboBox.SetLabel(box, "Required");
        box.Items.Add("One");
        box.Items.Add("Two");
        window.UpdateLayout();
        try
        {
            var field = box.GetVisualDescendants().OfType<ComboBoxField>().Single();
            Settle(clock, window);
            Assert.Equal(0, field.LabelProgress, precision: 2);

            box.Focus();
            Settle(clock, window);
            Assert.Equal(1, field.LabelProgress, precision: 2);

            box.IsDropDownOpen = true;
            Settle(clock, window);
            var item = Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(0));
            item.Focus();
            Settle(clock, window);
            Assert.False(box.IsFocused);
            Assert.Equal(1, field.LabelProgress, precision: 2);

            box.SelectedIndex = 0;
            box.IsDropDownOpen = false;
            Settle(clock, window);
            Assert.Equal(1, field.LabelProgress, precision: 2);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void EditableTextBoxDoesNotNestTextFieldChrome()
    {
        var window = Show(out var box);
        box.IsEditable = true;
        window.UpdateLayout();
        try
        {
            var editor = box.GetVisualDescendants().OfType<TextBox>().Single(text => text.Name == "PART_EditableTextBox");
            Assert.Same(window.FindResource("MaterialComboBoxInputTheme"), editor.Theme);
            Assert.DoesNotContain(editor.GetVisualDescendants(), visual => visual is TextFieldLayout);
            var presenter = editor.GetVisualDescendants().OfType<TextPresenter>().Single(text => text.Name == "PART_TextPresenter");
            Assert.Equal(16, presenter.FontSize);
            Assert.Equal(FontWeight.Regular, presenter.FontWeight);
            Assert.Equal(0.5, presenter.LetterSpacing);
            Assert.Equal(24, presenter.LineHeight);
        }
        finally { window.Close(); }
    }

    private static void Settle(MotionTestClockScope clock, Window window)
    {
        clock.SendFrame(clock.Now);
        for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        window.UpdateLayout();
    }

    private static IEnumerable<Border> SelectionMarkers(Window window) =>
        window.GetVisualDescendants().OfType<Border>().Where(border => border.Width == 48 && !border.GetVisualAncestors().OfType<ComboBoxItem>().Any());

    private static IEnumerable<Border> MenuMarkers(Window window) =>
        window.GetVisualDescendants().OfType<Border>().Where(border => border.Width == 48 && border.GetVisualAncestors().OfType<ComboBoxItem>().Any());

    private static CornerRadius? ShapeAt(ComboBox box, int index) =>
        MaterialComboBox.GetItemShapes(Assert.IsType<ComboBoxItem>(box.ContainerFromIndex(index)))!.Shape;

    private static MotionTestWindow Show(out ComboBox box)
    {
        var window = new MotionTestWindow { Width = 420, Height = 280 };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new MaterialTheme());
        box = new ComboBox { Width = 280 };
        window.Content = new StackPanel { Margin = new Thickness(24), Children = { box } };
        window.Show();
        window.UpdateLayout();
        return window;
    }
}
