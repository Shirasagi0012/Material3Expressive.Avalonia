using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class FieldDensityTokenTests
{
    [AvaloniaFact]
    public void CompactFieldsResizeEditorsAndIconsAndRestoreTheirStandardSizes()
    {
        using var clock = new MotionTestClockScope();
        var field = new TextBox { Text = "Name" };
        var state = new StateTextField { EditingState = new("Text") };
        var secure = new SecureTextField { Text = "abc" };
        var numeric = new NumericUpDown { Value = 5 };
        var spinner = new ButtonSpinner { Content = "Count" };
        var combo = new ComboBox { ItemsSource = new[] { "One", "Two" }, SelectedIndex = 0 };
        var editable = new ComboBox { IsEditable = true, Text = "One" };
        var auto = new AutoCompleteBox { Text = "Paris" };
        var search = new SearchBarInputField { PlaceholderText = "Search" };
        var arrow = new ExposedDropdownMenuTrailingIcon();
        var symbol = new MaterialSymbol();
        field.InnerRightContent = arrow;
        MaterialTextField.SetLeadingIcon(search, symbol);
        var fields = new Control[] { field, state, secure, numeric, spinner, combo, editable, auto, search };
        var scope = new StackPanel();
        foreach (var control in fields) scope.Children.Add(control);
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 700);
        try
        {
            var heights = fields.Select(c => c.Bounds.Height).ToArray();
            var step = Part<RepeatButton>(numeric, "PART_IncreaseButton");
            var stepper = Part<RepeatButton>(spinner, "PART_DecreaseButton");
            var edit = Part<TextBox>(editable, "PART_EditableTextBox");
            var dropDown = Part<Viewbox>(combo, "DropDownArrow");
            Assert.Equal(new Size(24, 24), arrow.Bounds.Size);

            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.All(fields, control => Assert.Equal(32, control.Bounds.Height));
            Assert.Equal(13, field.FontSize);
            Assert.Equal(new Thickness(10, 6), field.Padding);
            Assert.Equal(240, search.Bounds.Width);
            Assert.Same(edit, Part<TextBox>(editable, "PART_EditableTextBox"));
            Assert.Equal(18, edit.MinHeight);
            Assert.Equal(new Size(28, 28), Part<ContentPresenter>(field, "Trailing").Bounds.Size);
            Assert.Equal(new Size(18, 18), arrow.Bounds.Size);
            Assert.Equal(new Size(18, 18), symbol.Bounds.Size);
            Assert.Equal(new Size(18, 18), dropDown.Bounds.Size);
            foreach (var button in new[] { step, stepper })
            {
                Assert.Equal(new Size(28, 28), button.Bounds.Size);
                Assert.Equal(new Size(18, 18), Assert.IsType<MaterialSymbol>(button.Content).Bounds.Size);
            }

            arrow.Width = arrow.Height = 22;
            field.Resources[Comp.TextField.IconSize] = 20d;
            search.Resources[Comp.TextField.IconSize] = 20d;
            secure.MinHeight = 44;
            spinner.Padding = new Thickness(9, 0);
            Flush(window);
            Assert.Equal(new Size(22, 22), arrow.Bounds.Size);
            Assert.Equal(new Size(20, 20), symbol.Bounds.Size);
            Assert.Equal(44, secure.Bounds.Height);
            Assert.Equal(new Thickness(9, 0), spinner.Padding);

            secure.ClearValue(Control.MinHeightProperty);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(heights, fields.Select(c => c.Bounds.Height));
            Assert.Equal(new Size(48, 48), step.Bounds.Size);
            Assert.Equal(new Size(24, 24), dropDown.Bounds.Size);
            Assert.Equal(new Size(22, 22), arrow.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactFloatingLabelsAndEditorsGrowWithTextInRtl(bool outlined)
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField { EditingState = new("Name") };
        MaterialTextField.SetLabel(field, "Account");
        var combo = new ComboBox { ItemsSource = new[] { "One" }, SelectedIndex = 0 };
        MaterialComboBox.SetLabel(combo, "Option");
        var scope = new StackPanel { FlowDirection = FlowDirection.RightToLeft, Children = { field, combo } };
        var resources = new MaterialResource();
        resources.Children.Add(new CompactDensityTokenSource());
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 360);
        try
        {
            var variant = outlined ? "Outlined" : "Filled";
            field.Theme = (ControlTheme)window.FindResource($"Material{variant}TextFieldTheme")!;
            combo.Theme = (ControlTheme)window.FindResource($"Material{variant}ComboBoxTheme")!;
            Flush(window);
            var fields = new TemplatedControl[] { field, combo };
            var selection = Part<ComboBoxInputHost>(combo, "Editor").Children.OfType<ContentControl>().Single();
            Assert.Equal(13, field.FontSize);
            Assert.Equal(13, selection.FontSize);
            foreach (var control in fields)
                Assert.Equal(outlined ? 39 : 38, control.Bounds.Height);

            scope.Resources[Sys.TypeScale.FontScale] = 1.25d;
            Flush(window);
            Assert.Equal(16.25, field.FontSize);
            Assert.Equal(16.25, selection.FontSize);
            foreach (var control in fields)
            {
                var label = Part<ContentPresenter>(control, "Label");
                var editor = Part<Control>(control, "Editor");
                Assert.True(control.Bounds.Height > 40);
                Assert.True(label.Bounds.Bottom <= editor.Bounds.Top);
                Assert.True(editor.Bounds.Bottom <= control.Bounds.Height);
                Assert.True(editor.Bounds.Height >= 22.5);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OpenSearchResultsAndAppBarFollowDensityAndExplicitSizes()
    {
        using var clock = new MotionTestClockScope();
        var query = new SearchBarInputField { Text = "query" };
        var bar = new AppBarWithSearch { InputField = query, ScrollBehavior = new SearchBarScrollBehavior() };
        var input = new SearchBarInputField { Text = "item" };
        var docked = new DockedSearchBar { IsExpanded = true, InputField = input, Content = new Border { Height = 20 } };
        var scope = new StackPanel { FlowDirection = FlowDirection.RightToLeft, Children = { bar, docked } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope, height: 560);
        try
        {
            Assert.Equal(new Size(360, 296), docked.Bounds.Size);
            Assert.Equal(-64, bar.ScrollBehavior.State.ScrollOffsetLimit);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(240, 172), docked.Bounds.Size);
            Assert.Equal(new Size(240, 32), bar.CollapsedBar!.Bounds.Size);
            Assert.Equal(36, bar.Bounds.Height);
            Assert.Equal(-36, bar.ScrollBehavior.State.ScrollOffsetLimit);

            docked.Width = 300;
            docked.Resources[Comp.SearchBar.MinimumResultsHeight] = 100d;
            input.Padding = new Thickness(10, 9);
            Flush(window);
            Assert.Equal(300, docked.Bounds.Width);
            Assert.Equal(100 + input.Bounds.Height, docked.Bounds.Height);
            Assert.True(input.Bounds.Height >= 36);
            Assert.Equal("item", input.Text);
            Assert.True(docked.IsExpanded);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("TextField", false)]
    [InlineData("TextField", true)]
    [InlineData("SecureTextField", false)]
    [InlineData("SecureTextField", true)]
    [InlineData("ComboBox", false)]
    [InlineData("ComboBox", true)]
    public void SharedFieldTokens_UpdateExistingSlotsAndPreservePublicPadding(string kind, bool outlined)
    {
        using var clock = new MotionTestClockScope();
        TemplatedControl field = kind == "ComboBox"
            ? new ComboBox { IsEditable = true }
            : new TextBox { FontFamily = FontManager.Current.DefaultFontFamily };
        var icon = new Border { Width = 20, Height = 20 };
        if (field is ComboBox combo)
        {
            MaterialComboBox.SetLeadingIcon(combo, icon);
            MaterialComboBox.SetSupportingText(combo, new Border { Width = 20, Height = 12 });
        }
        else
        {
            MaterialTextField.SetLeadingIcon(field, icon);
            MaterialTextField.SetSupportingText(field, new Border { Width = 20, Height = 12 });
        }
        field.Width = 400;
        var slotSize = new MaterialTokenKey<double>("test.field.icon-slot");
        var supportingPadding = new MaterialTokenKey<Thickness>("test.field.supporting-padding");
        field.Resources[Comp.TextField.IconSlotSize] = new TokenRef(slotSize);
        field.Resources[slotSize] = 48d;
        field.Resources[Comp.TextField.SupportingPadding] = new TokenRef(supportingPadding);
        field.Resources[supportingPadding] = new Thickness(16, 4, 16, 0);
        var window = DialogTests.Show(field, height: 400);
        try
        {
            field.Theme = (ControlTheme)window.FindResource($"Material{(outlined ? "Outlined" : "Filled")}{kind}Theme")!;
            Flush(window);
            var leading = Part<ContentPresenter>(field, "Leading");
            var editor = Part<Control>(field, "Editor");
            var supporting = Part<ContentPresenter>(field, "Supporting");
            Assert.Equal(48, leading.Bounds.Width);
            var editorStart = editor.Bounds.X;

            field.Resources[slotSize] = 72d;
            field.Resources[supportingPadding] = new Thickness(23, 9, 19, 2);
            field.Resources[Comp.TextField.ContentMinHeight] = 38d;
            Flush(window);

            Assert.Same(leading, Part<ContentPresenter>(field, "Leading"));
            Assert.Equal(72, leading.Bounds.Width);
            Assert.Equal(editorStart + 24, editor.Bounds.X);
            Assert.Equal(38, editor.MinHeight);
            Assert.Equal(new Thickness(23, 9, 19, 2), supporting.Padding);
            if (field is ComboBox)
                Assert.Equal(38, Part<TextBox>(field, "PART_EditableTextBox").MinHeight);

            var paddingStyle = new Style { Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(7)) } };
            field.Styles.Add(paddingStyle);
            field.ApplyStyling();
            field.Resources[Comp.TextField.ContentPadding] = new Thickness(31, 17);
            Flush(window);
            Assert.Equal(new Thickness(7), field.Padding);
            field.Padding = new Thickness(9);
            field.Resources[Comp.TextField.ContentPadding] = new Thickness(33, 19);
            Flush(window);
            Assert.Equal(new Thickness(9), field.Padding);
            field.ClearValue(TemplatedControl.PaddingProperty);
            Flush(window);
            Assert.Equal(new Thickness(7), field.Padding);
            field.Styles.Remove(paddingStyle);
            Flush(window);
            Assert.Equal(new Thickness(33, 19), field.Padding);
            if (kind == "SecureTextField") Assert.True(MaterialSecureTextField.GetIsSecure((TextBox)field));
        }
        finally { window.Close(); }
    }

    private static T Part<T>(Control owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
