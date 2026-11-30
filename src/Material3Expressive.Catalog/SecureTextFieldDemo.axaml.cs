using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class SecureTextFieldDemo : Window
{
    public SecureTextFieldDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        SixDigitPin.InputTransformation = TextFieldInputTransformation.MaxLength(6).Then(new(buffer =>
        {
            if (!buffer.ToString().All(char.IsAsciiDigit)) buffer.RevertAllChanges();
        }));
        MaterialTextField.SetKeyboardActionHandler(OutlinedPassword, SubmitPassword);
    }

    private void SubmitPassword(object? sender, TextFieldKeyboardActionEventArgs e)
    {
        SubmitStatus.Text = "Submission received.";
        e.PerformDefaultAction();
    }

    private void RevealFilled(object? sender, RoutedEventArgs e) =>
        FilledPassword.SetCurrentValue(SecureTextField.TextObfuscationModeProperty,
            FilledPassword.TextObfuscationMode == TextObfuscationMode.Visible ? TextObfuscationMode.RevealLastTyped : TextObfuscationMode.Visible);
    private void RevealOutlined(object? sender, RoutedEventArgs e) =>
        OutlinedPassword.SetCurrentValue(SecureTextField.TextObfuscationModeProperty,
            OutlinedPassword.TextObfuscationMode == TextObfuscationMode.Visible ? TextObfuscationMode.RevealLastTyped : TextObfuscationMode.Visible);
    private void ToggleTheme(object? sender, RoutedEventArgs e) =>
        RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    private void ToggleDirection(object? sender, RoutedEventArgs e) =>
        FlowDirection = FlowDirection == FlowDirection.LeftToRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
