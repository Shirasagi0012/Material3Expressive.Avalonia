using System.Collections;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Baseline;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeDataValidationErrorsThemeTests
{
    private const string Unavailable = "This option is unavailable.";
    private const string Full = "There are no remaining seats for this option. Choose another departure.";

    [AvaloniaFact]
    public void ComboBox_PresentsAndClearsErrorsFromASelectionBinding()
    {
        var booking = new Booking();
        var combo = new ComboBox
        {
            ItemsSource = new[] { "Morning", "Afternoon", "Evening" },
            Width = 200,
        };
        combo.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(Booking.Departure)) { Source = booking });
        var window = Show(combo);
        try
        {
            var validation = Assert.Single(combo.GetVisualDescendants().OfType<DataValidationErrors>());
            Assert.Same(combo, validation.Owner);
            Assert.True(combo.Focus());
            var peer = ControlAutomationPeer.CreatePeerForElement(combo)!;
            AssertSelection("Morning");
            var originalHeight = combo.Bounds.Height;

            Press(Key.Down, PhysicalKey.ArrowDown);
            AssertSelection("Afternoon", Unavailable);
            Assert.True(combo.Bounds.Height > originalHeight);
            Assert.Equal("Invalid input", peer.GetHelpText());

            MaterialComboBox.SetErrorMessage(combo, string.Empty);
            Press(Key.Down, PhysicalKey.ArrowDown);
            AssertSelection("Evening", Unavailable, Full);
            Assert.Equal(string.Join(Environment.NewLine, Unavailable, Full), peer.GetHelpText());
            var wrapped = Assert.Single(VisibleText(validation), text => text.Text == Full);
            Assert.Equal(TextWrapping.Wrap, wrapped.TextWrapping);
            Assert.InRange(wrapped.Bounds.Width, 1, combo.Bounds.Width);
            Assert.True(wrapped.TextLayout.TextLines.Count > 1, "Long errors should wrap within the field width.");

            Press(Key.Up, PhysicalKey.ArrowUp);
            AssertSelection("Afternoon", Unavailable);
            Press(Key.Up, PhysicalKey.ArrowUp);
            AssertSelection("Morning");
            Assert.Equal(originalHeight, combo.Bounds.Height);
            Assert.DoesNotContain(Unavailable, peer.GetHelpText() ?? "");

            Press(Key.Down, PhysicalKey.ArrowDown);
            AssertSelection("Afternoon", Unavailable);

            void Press(Key key, PhysicalKey physicalKey)
            {
                window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
                window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
                Layout(window);
            }

            void AssertSelection(string selection, params string[] errors)
            {
                Assert.Equal(selection, booking.Departure);
                Assert.Equal(selection, combo.SelectedItem);
                Assert.Contains(VisibleText(validation), text => text.Text == selection);
                Assert.Equal(errors.Length != 0, DataValidationErrors.GetHasErrors(combo));
                Assert.Equal(errors, DataValidationErrors.GetErrors(combo)?.Cast<string>() ?? []);
                Assert.Equal(errors, VisibleText(validation)
                    .Select(text => text.Text).Where(text => text is Unavailable or Full));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ImplicitTheme_TracksTheExplicitOwnerConverterAndThemeVariant()
    {
        var owner = new TextBox();
        var otherOwner = new TextBox();
        var validation = new DataValidationErrors { Owner = owner, Content = "Field content" };
        DataValidationErrors.SetErrors(owner, ["Raw error"]);
        DataValidationErrors.SetErrors(otherOwner, [Full]);
        var window = Show(validation);
        try
        {
            var colors = new ColorScheme();
            AssertAppearance("Raw error", ThemeVariant.Light);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            AssertAppearance("Raw error", ThemeVariant.Dark);

            DataValidationErrors.SetErrorConverter(owner, error => $"Converted: {error}");
            Layout(window);
            AssertAppearance("Converted: Raw error", ThemeVariant.Dark);
            Assert.Equal("Converted: Raw error", ControlAutomationPeer.CreatePeerForElement(owner)!.GetHelpText());
            AutomationProperties.SetHelpText(owner, "Application help");
            Assert.Equal("Application help", ControlAutomationPeer.CreatePeerForElement(owner)!.GetHelpText());

            DataValidationErrors.SetErrorConverter(owner, _ => null!);
            Layout(window);
            Assert.Equal("Field content", Assert.Single(VisibleText(validation)).Text);
            validation.Owner = otherOwner;
            Layout(window);
            AssertAppearance(Full, ThemeVariant.Dark);
            validation.Owner = null;
            Layout(window);
            Assert.Equal("Field content", Assert.Single(VisibleText(validation)).Text);

            void AssertAppearance(string error, ThemeVariant variant)
            {
                Assert.Contains(VisibleText(validation), text => text.Text == "Field content");
                var message = Assert.Single(VisibleText(validation), text => text.Text == error);
                Assert.True(colors.TryGetToken(MaterialTokens.Sys.Color.Error, variant, out var expected));
                Assert.Equal(Assert.IsType<Color>(expected), Assert.IsAssignableFrom<ISolidColorBrush>(message.Foreground).Color);
                var typography = Typography.GetStyle(message, TypographyRole.BodySmall);
                Assert.Equal(typography.FontSize, message.FontSize);
                Assert.Equal(typography.LineHeight, message.LineHeight);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitErrorTemplateAndTheme_OverrideTheImplicitDefaults()
    {
        var owner = new TextBox();
        var validation = new DataValidationErrors
        {
            Owner = owner,
            Content = "Field content",
            ContentTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock { Text = $"Custom content: {value}" }),
        };
        var styledTemplate = new FuncDataTemplate<IEnumerable<object>>((errors, _) =>
            new TextBlock { Text = $"Styled errors: {string.Join(", ", errors!)}" });
        validation.Styles.Add(new Style(selector => selector.OfType<DataValidationErrors>())
        {
            Setters = { new Setter(DataValidationErrors.ErrorTemplateProperty, styledTemplate) },
        });
        DataValidationErrors.SetErrors(owner, [Unavailable, Full]);
        var window = Show(validation);
        try
        {
            Assert.Contains(VisibleText(validation), text => text.Text == "Custom content: Field content");
            Assert.Contains(VisibleText(validation), text => text.Text == $"Styled errors: {Unavailable}, {Full}");

            var localTemplate = new FuncDataTemplate<IEnumerable<object>>((errors, _) =>
            {
                Assert.Same(DataValidationErrors.GetErrors(owner), errors);
                return new TextBlock { Text = "Local error template" };
            });
            validation.ErrorTemplate = localTemplate;
            Layout(window);
            Assert.Contains(VisibleText(validation), text => text.Text == "Local error template");

            var explicitTheme = new ControlTheme(typeof(DataValidationErrors));
            explicitTheme.Setters.Add(new Setter(DataValidationErrors.TemplateProperty,
                new FuncControlTemplate<DataValidationErrors>((_, _) => new TextBlock { Text = "Explicit theme" })));
            validation.Theme = explicitTheme;
            Layout(window);
            Assert.Equal("Explicit theme", Assert.Single(VisibleText(validation)).Text);

            validation.ClearValue(StyledElement.ThemeProperty);
            validation.ClearValue(DataValidationErrors.ErrorTemplateProperty);
            Layout(window);
            Assert.Contains(VisibleText(validation), text => text.Text == "Custom content: Field content");
            Assert.Contains(VisibleText(validation), text => text.Text == $"Styled errors: {Unavailable}, {Full}");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExistingFields_KeepTheirLocalErrorPresentation()
    {
        var text = new TextBox { Text = "Input" };
        var secure = new SecureTextField { Text = "Secret" };
        var number = new NumericUpDown { Value = 5 };
        var calendar = new CalendarDatePicker { SelectedDate = new DateTime(2026, 12, 1) };
        var date = new Avalonia.Controls.DatePicker();
        var time = new Avalonia.Controls.TimePicker();
        MaterialTextField.SetSupportingText(text, "Text hint");
        MaterialTextField.SetSupportingText(secure, "Secure hint");
        MaterialTextField.SetSupportingText(number, "Number hint");
        var window = Show(new StackPanel { Children = { text, secure, number, calendar, date, time } });
        try
        {
            var calendarEditor = Assert.Single(calendar.GetVisualDescendants().OfType<TextBox>());
            var numberEditor = Assert.Single(number.GetVisualDescendants().OfType<TextBox>());
            TextBox[] editors = [text, secure, numberEditor, calendarEditor];
            var normalColors = editors.Select(BorderColor).ToArray();
            Control[] fields = [text, secure, number, calendar, date, time];
            foreach (var field in fields)
                DataValidationErrors.SetErrors(field, [Unavailable]);
            Layout(window);

            Assert.Equal(new[] { Unavailable }, DataValidationErrors.GetErrors(calendarEditor));
            Assert.True(MaterialTextField.GetIsError(numberEditor));
            Assert.True(new ColorScheme().TryGetToken(MaterialTokens.Sys.Color.Error, ThemeVariant.Light, out var errorColor));
            Assert.All(editors, editor => Assert.Equal(Assert.IsType<Color>(errorColor), BorderColor(editor)));
            Assert.Contains(VisibleText(text), block => block.Text == "Text hint");
            Assert.Contains(VisibleText(secure), block => block.Text == "Secure hint");
            Assert.Contains(VisibleText(number), block => block.Text == "Number hint");
            foreach (var field in fields.Take(4))
            {
                Assert.DoesNotContain(field.GetVisualDescendants(), control => control is DataValidationErrors);
                Assert.DoesNotContain(VisibleText(field), block => block.Text == Unavailable);
            }
            Assert.Single(VisibleText(date), block => block.Text == Unavailable);
            Assert.Single(VisibleText(time), block => block.Text == Unavailable);

            foreach (var field in fields)
                DataValidationErrors.ClearErrors(field);
            Layout(window);
            Assert.False(DataValidationErrors.GetHasErrors(calendarEditor));
            Assert.Equal(normalColors, editors.Select(BorderColor));
            Assert.DoesNotContain(VisibleText(window), block => block.Text == Unavailable);

            string? invalidDate = null;
            calendar.DateValidationError += (_, args) => invalidDate = args.Text;
            Assert.True(calendarEditor.Focus());
            var validText = calendarEditor.Text;
            calendarEditor.Text = "not a date";
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Layout(window);
            Assert.Equal("not a date", invalidDate);
            Assert.Equal(validText, calendarEditor.Text);
            Assert.Equal(new DateTime(2026, 12, 1), calendar.SelectedDate);

            static Color BorderColor(TextBox editor) => Assert.IsAssignableFrom<ISolidColorBrush>(editor.BorderBrush).Color;
        }
        finally { window.Close(); }
    }

    private static IEnumerable<TextBlock> VisibleText(Control control) =>
        control.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible);

    private static Window Show(Control content)
    {
        content.HorizontalAlignment = HorizontalAlignment.Left;
        content.VerticalAlignment = VerticalAlignment.Top;
        var window = new Window { Width = 400, Height = 480, RequestedThemeVariant = ThemeVariant.Light };
        AnimationScope.Initialize(window);
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private sealed class Booking : INotifyDataErrorInfo
    {
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
        private string _departure = "Morning";

        public string Departure
        {
            get => _departure;
            set
            {
                _departure = value;
                ErrorsChanged?.Invoke(this, new(nameof(Departure)));
            }
        }

        public bool HasErrors => Departure != "Morning";

        public IEnumerable GetErrors(string? propertyName) =>
            propertyName == nameof(Departure)
                ? Departure switch
                {
                    "Afternoon" => new[] { Unavailable },
                    "Evening" => new[] { Unavailable, Full },
                    _ => Array.Empty<string>(),
                }
                : Array.Empty<string>();
    }
}
