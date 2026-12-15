using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldLimitSemanticsTests
{
    [Fact]
    public void OrderedSemanticsDoNotChangeTheFilterOrder()
    {
        var first = TextFieldInputTransformation.MaxLength(2);
        var none = new TextFieldInputTransformation(_ => { });
        Assert.Null(none.MaxTextLength);
        Assert.Equal(2, first.Then(none).MaxTextLength);
        Assert.Equal(0, first.Then(TextFieldInputTransformation.MaxLength(0)).MaxTextLength);
        var chain = first.Then(new(_ => { }) { MaxTextLength = 6 }).Then(none);
        Assert.Equal(6, chain.MaxTextLength);
        var buffer = new TextFieldBuffer("ok", new(2, 2));
        buffer.Insert(2, "x");
        chain.TransformInput(buffer);
        Assert.Equal("ok", buffer.ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextFieldInputTransformation(_ => { }) { MaxTextLength = -1 });
    }

    [AvaloniaTheory]
    [InlineData("state", "en-US", "Maximum length ")]
    [InlineData("secure", "zh-CN", "长度上限为 ")]
    [InlineData("search", "zh-TW", "長度上限為 ")]
    public void HelpTracksLimitsErrorsOverridesAndRemovalWithoutExposingTheValue(string kind, string culture, string limit)
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        Window? window = null;
        try
        {
            TextBox field = kind switch
            {
                "secure" => new SecureTextField { TextObfuscationMode = TextObfuscationMode.Visible },
                "search" => new SearchBarInputField(),
                _ => new StateTextField()
            };
            field.Text = "demo";
            MaterialTextField.SetSupportingText(field, "Help.");
            SetLimit(6);
            window = DialogTests.Show(field);
            var peer = ControlAutomationPeer.CreatePeerForElement(field)!;
            Assert.Equal(6, TextFieldThemeDefaults.GetMaxTextLength(field));
            Assert.Equal($"Help. {limit}6", peer.GetHelpText());
            var changes = new List<AutomationPropertyChangedEventArgs>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property == AutomationElementIdentifiers.HelpTextProperty) changes.Add(e);
            };
            SetLimit(0);
            Assert.Equal($"Help. {limit}0", peer.GetHelpText());
            var changed = Assert.Single(changes);
            Assert.Equal($"Help. {limit}6", changed.OldValue);
            Assert.Equal(peer.GetHelpText(), changed.NewValue);
            MaterialTextField.SetErrorMessage(field, "Required.");
            MaterialTextField.SetIsError(field, true);
            Assert.Equal($"Required. {limit}0", peer.GetHelpText());
            AutomationProperties.SetHelpText(field, "Local");
            changes.Clear();
            SetLimit(8);
            field.MaxLength = 3;
            Assert.Equal("Local", peer.GetHelpText());
            Assert.Empty(changes);
            field.ClearValue(AutomationProperties.HelpTextProperty);
            Assert.Equal($"Required. {limit}3", peer.GetHelpText());
            Assert.Equal(8, TextFieldThemeDefaults.GetMaxTextLength(field));
            SetLimit(null);
            Assert.Null(TextFieldThemeDefaults.GetMaxTextLength(field));
            Assert.Equal("Required.", peer.GetHelpText());
            if (kind == "secure") Assert.Empty(peer.GetProvider<IValueProvider>()!.Value!);

            void SetLimit(int? length) => field.SetValue(StateTextField.InputTransformationProperty,
                length is { } value ? TextFieldInputTransformation.MaxLength(value) : null);
        }
        finally
        {
            window?.Close();
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
